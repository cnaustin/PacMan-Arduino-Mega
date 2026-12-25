# USB Serial Binary Protocol Specification

* **Author**: Christina Austin ([@cnaustin](https://github.com))
* **Created**: 12/25/2026
* **Transport**: USB CDC Virtual COM Port (`500,000 bps`, `8-N-1`, no flow control)
* **Endianness**: Little-Endian for multi-byte integers (`uint16_t`)

---

## 1. Host PC → Arduino Mega (Control & Input Packet)

Sent from `.NET 11 PacManConsole` whenever a key state changes, a debugger button (`RUN`, `STEP`, `PAUSE`, `RESET`) is clicked, or at a 60 Hz heartbeat.

**Fixed Length**: `5 bytes`

| Offset | Size (Bytes) | Field Name | Description |
| :--- | :--- | :--- | :--- |
| `0` | `2` | `Magic` | Start-of-frame marker: `0x50, 0x4D` (`"PM"`) |
| `2` | `1` | `Command` | Execution control command (`0x00`–`0x04`, see table below) |
| `3` | `1` | `KeyMask` | Bitmask of active directional & action keys |
| `4` | `1` | `Checksum` | XOR of bytes `0..3` (`Magic[0] ^ Magic[1] ^ Command ^ KeyMask`) |

### `Command` Values
* `0x00`: **No-Op / Input Update** (maintain current execution mode)
* `0x01`: **RUN** (execute continuously at target frame rate)
* `0x02`: **PAUSE** (halt execution and hold current registers)
* `0x03`: **STEP** (execute exactly one VM instruction and return to `PAUSE`)
* `0x04`: **RESET** (reload ROM into 4 KB virtual SRAM, zero registers, and reset PC to `0x0200`)

### `KeyMask` Bit Layout
* **Bit 0 (`0x01`)**: Up (`W` / `Up Arrow`)
* **Bit 1 (`0x02`)**: Down (`S` / `Down Arrow`)
* **Bit 2 (`0x04`)**: Left (`A` / `Left Arrow`)
* **Bit 3 (`0x08`)**: Right (`D` / `Right Arrow`)
* **Bit 4 (`0x10`)**: Start / Coin (`Enter` / `Space`)
* **Bits 5–7**: Reserved (`0`)

---

## 2. Arduino Mega → Host PC (Telemetry & Frame State Packet)

Streamed from the ATmega2560 after every completed frame (`60 FPS` in `RUN` mode) or immediately after a single instruction completes in `STEP` / `RESET` mode.

**Fixed Length**: `1,060 bytes` (~21.2 ms at `500,000 bps`, ~47+ FPS sustained)

| Offset | Size (Bytes) | Field Name | Description |
| :--- | :--- | :--- | :--- |
| `0` | `2` | `Magic` | Start-of-frame marker: `0x4D, 0x56` (`"MV"`) |
| `2` | `1` | `VmState` | `0x01` = Running, `0x02` = Paused, `0x03` = Halted/GameOver |
| `3` | `1` | `Flags` | Bit 0: Sound buzzer active; Bit 1: Frame dirty |
| `4` | `2` | `PC` | Program Counter (`uint16_t`, e.g., `0x0200`) |
| `6` | `2` | `I` | Index Register (`uint16_t`, e.g., `0x03A0`) |
| `8` | `1` | `SP` | Stack Pointer (`0x00`–`0x0F`) |
| `9` | `1` | `DelayTimer` | 60 Hz Delay Timer (`0x00`–`0xFF`) |
| `10` | `1` | `SoundTimer` | 60 Hz Sound Timer (`0x00`–`0xFF`) |
| `11` | `1` | `Reserved` | Alignment padding (`0x00`) |
| `12` | `16` | `V[0..15]` | General-purpose 8-bit registers `V0` through `VF` |
| `28` | `2` | `LastOpcode` | Most recently executed 16-bit opcode (for live disassembly) |
| `30` | `2` | `LastAddr` | Memory address where `LastOpcode` was fetched |
| `32` | `768` | `Framebuffer` | `64 x 24` 4-bit color tile/pixel buffer (`2 pixels/byte`, 16 arcade colors) |
| `800` | `256` | `SramHeatmap` | 256-cell summary of the 4 KB virtual SRAM (`16 bytes/cell`, intensity `0x00`–`0xFF`) |
| `1,056` | `2` | `Score` | Current Pac-Man score (`uint16_t`) |
| `1,058` | `1` | `Lives` | Remaining Pac-Man lives (`0`–`3`) |
| `1,059` | `1` | `Checksum` | XOR of all preceding bytes (`0..1058`) |

---

## 3. Color Palette Indices (`Framebuffer` 4-Bit Nibbles)

Each byte in `Framebuffer` packs two horizontal pixels: high nibble (`(b >> 4) & 0x0F`) is the left pixel, low nibble (`b & 0x0F`) is the right pixel.

| Index | Hex Color | Arcade Element |
| :--- | :--- | :--- |
| `0x0` | `#05070E` | Maze Background (Dark Navy/Black) |
| `0x1` | `#1E40AF` | Maze Wall (Arcade Blue) |
| `0x2` | `#FACC15` | Pac-Man (Classic Yellow) |
| `0x3` | `#FDE68A` | Pac-Dot / Pellet |
| `0x4` | `#FFFFFF` | Power Pellet (Flashing) |
| `0x5` | `#EF4444` | Blinky (Red Ghost) |
| `0x6` | `#F472B6` | Pinky (Pink Ghost) |
| `0x7` | `#38BDF8` | Inky (Cyan Ghost) |
| `0x8` | `#FB923C` | Clyde (Orange Ghost) |
| `0x9` | `#2563EB` | Frightened Ghost (Blue) |
| `0xA` | `#10B981` | Bonus Fruit / Cherry Stem |
