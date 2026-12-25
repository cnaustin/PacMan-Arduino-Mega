<!--
  File: docs/serial_protocol.md
  Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
  Author: Christina Austin (@cnaustin)
  Created: 12/25/2026
  Revision History:
    - 12/25/2026: Initial binary packet layout and palette specification
    - 12/25/2026: Added maintainer comments, C++/C# struct alignment notes, and table comments
  Note: HTML comments like this block are invisible when rendered on GitHub,
        while inline notes and code comments remain visible to readers.
-->

# USB Serial Binary Protocol Specification

* **Author**: Christina Austin ([@cnaustin](https://github.com/cnaustin))
* **Created**: 12/25/2026
* **Transport**: USB CDC Virtual COM Port (`500,000 bps`, `8-N-1`, no flow control)
* **Endianness**: Little-Endian for multi-byte integers (`uint16_t` — matches both AVR ATmega2560 and x86/x64 Windows natively)

<!-- ===================================================================== -->
<!-- SECTION 1: HOST-TO-DEVICE CONTROL & KEYBOARD INPUT PACKET (5 BYTES)   -->
<!-- ===================================================================== -->

## 1. Host PC → Arduino Mega (Control & Input Packet)

Sent from `.NET 11 PacManConsole` whenever a key state changes, a debugger button (`RUN`, `STEP`, `PAUSE`, `RESET`) is clicked, or at a 60 Hz heartbeat.

**Fixed Length**: `5 bytes`

| Offset | Size (Bytes) | Field Name | Description & Implementation Comments |
| :--- | :--- | :--- | :--- |
| `0` | `2` | `Magic` | Start-of-frame marker: `0x50, 0x4D` (`"PM"`). Used by the Mega's RX state machine to resynchronize if bytes are dropped. |
| `2` | `1` | `Command` | Execution control command (`0x00`–`0x04`). Triggers state transitions (`RUN`, `PAUSE`, `STEP`, `RESET`) inside `MegaPacMan.ino`. |
| `3` | `1` | `KeyMask` | Bitmask of active directional & action keys (`1` = pressed, `0` = released). Allows simultaneous diagonal/action inputs in 1 byte. |
| `4` | `1` | `Checksum` | XOR of bytes `0..3` (`Magic[0] ^ Magic[1] ^ Command ^ KeyMask`). Mega discards the packet if this does not match. |

### `Command` Values
* `0x00`: **No-Op / Input Update** — Updates `KeyMask` without altering the VM's current `RUN` or `PAUSE` state.
* `0x01`: **RUN** — Resumes continuous instruction execution at the target frame rate (`60 FPS`).
* `0x02`: **PAUSE** — Halts instruction execution immediately and freezes all registers (`PC`, `I`, `SP`, `V0–VF`).
* `0x03`: **STEP** — Executes **exactly one** virtual opcode on the ATmega2560, streams a state packet, and returns to `PAUSE`.
* `0x04`: **RESET** — Reloads the Pac-Man ROM from `PROGMEM` into 4 KB virtual SRAM, clears registers/heatmap, and sets `PC = 0x0200`.

### `KeyMask` Bit Layout
* **Bit 0 (`0x01`)**: Up (`W` / `Up Arrow`)
* **Bit 1 (`0x02`)**: Down (`S` / `Down Arrow`)
* **Bit 2 (`0x04`)**: Left (`A` / `Left Arrow`)
* **Bit 3 (`0x08`)**: Right (`D` / `Right Arrow`)
* **Bit 4 (`0x10`)**: Start / Coin (`Enter` / `Space`)
* **Bits 5–7**: Reserved (`0` — ignored by firmware)

<!-- ===================================================================== -->
<!-- SECTION 2: DEVICE-TO-HOST TELEMETRY & VIDEO FRAME PACKET (1,060 B)    -->
<!-- ===================================================================== -->

## 2. Arduino Mega → Host PC (Telemetry & Frame State Packet)

Streamed from the ATmega2560 after every completed frame (`60 FPS` in `RUN` mode) or immediately after a single instruction completes in `STEP` / `RESET` mode.

**Fixed Length**: `1,060 bytes` (~21.2 ms at `500,000 bps`, ~47+ FPS sustained)

| Offset | Size (Bytes) | Field Name | Description & Implementation Comments |
| :--- | :--- | :--- | :--- |
| `0` | `2` | `Magic` | Start-of-frame marker: `0x4D, 0x56` (`"MV"`). C# `SerialClient` scans for these two bytes to lock onto frame boundaries. |
| `2` | `1` | `VmState` | Current VM execution state: `0x01` = Running, `0x02` = Paused, `0x03` = Halted/GameOver. |
| `3` | `1` | `Flags` | Status bitfield — **Bit 0**: Sound buzzer active; **Bit 1**: Framebuffer modified since last packet. |
| `4` | `2` | `PC` | Program Counter (`uint16_t`, little-endian, e.g., `0x0200`). Points to the next 16-bit opcode in virtual SRAM. |
| `6` | `2` | `I` | Index Register (`uint16_t`, little-endian, e.g., `0x03A0`). Holds memory pointers for sprite/tile drawing. |
| `8` | `1` | `SP` | Stack Pointer (`0x00`–`0x0F`). Tracks call-stack depth for subroutine `CALL` and `RET` opcodes. |
| `9` | `1` | `DelayTimer` | 60 Hz Delay Timer (`0x00`–`0xFF`). Decrements automatically at 60 Hz when non-zero. |
| `10` | `1` | `SoundTimer` | 60 Hz Sound Timer (`0x00`–`0xFF`). Triggers audio tone indicator in the C# UI while non-zero. |
| `11` | `1` | `Reserved` | Alignment padding byte (`0x00`). Keeps the `V[0..15]` array aligned on a 4-byte boundary (`offset 12`). |
| `12` | `16` | `V[0..15]` | General-purpose 8-bit registers `V0` through `VF` (`VF` doubles as the collision/carry flag). |
| `28` | `2` | `LastOpcode` | Most recently executed 16-bit opcode (`uint16_t`). Decoded by C# `MainForm` into human-readable assembly text. |
| `30` | `2` | `LastAddr` | Virtual SRAM address (`uint16_t`) where `LastOpcode` was fetched (displayed in the instruction log). |
| `32` | `768` | `Framebuffer` | `64 x 24` 4-bit color tile/pixel buffer (`2 pixels/byte` = `1,536` total pixels across 16 arcade colors). |
| `800` | `256` | `SramHeatmap` | 256-cell summary of the 4 KB virtual SRAM (`16 bytes/cell`). Each byte (`0x00`–`0xFF`) tracks recent read/write heat. |
| `1,056` | `2` | `Score` | Current Pac-Man score (`uint16_t`, little-endian, `0`–`65535`). |
| `1,058` | `1` | `Lives` | Remaining Pac-Man lives (`0`–`3`). |
| `1,059` | `1` | `Checksum` | XOR of all preceding bytes (`0..1058`). C# drops the frame if the computed XOR does not match this byte. |

<!-- ===================================================================== -->
<!-- SECTION 3: 4-BIT COLOR PALETTE FOR 64x24 ARCADE FRAMEBUFFER           -->
<!-- ===================================================================== -->

## 3. Color Palette Indices (`Framebuffer` 4-Bit Nibbles)

Each byte in `Framebuffer` packs two horizontal pixels: the **high nibble** (`(b >> 4) & 0x0F`) is the left pixel, and the **low nibble** (`b & 0x0F`) is the right pixel.

| Index | Hex Color | Arcade Element | Visual Role in `.NET 11 PacManConsole` |
| :--- | :--- | :--- | :--- |
| `0x0` | `#05070E` | Maze Background | Deep arcade navy-black playfield background |
| `0x1` | `#1E40AF` | Maze Wall | Classic royal-blue Pac-Man maze corridors |
| `0x2` | `#FACC15` | Pac-Man | Bright arcade yellow player sprite |
| `0x3` | `#FDE68A` | Pac-Dot / Pellet | Warm cream collectible maze dots |
| `0x4` | `#FFFFFF` | Power Pellet | High-contrast white energizer pellets |
| `0x5` | `#EF4444` | Blinky | Red ghost (chaser) |
| `0x6` | `#F472B6` | Pinky | Pink ghost (ambusher) |
| `0x7` | `#38BDF8` | Inky | Cyan ghost (flanker) |
| `0x8` | `#FB923C` | Clyde | Orange ghost (randomizer) |
| `0x9` | `#2563EB` | Frightened Ghost | Vulnerable blue ghost state after eating a Power Pellet |
| `0xA` | `#10B981` | Bonus Fruit / Stem | Emerald accent for cherry stems and bonus items |
