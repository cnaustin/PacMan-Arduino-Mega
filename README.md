# Pac-Man with Arduino Mega 2560 (`PacMan-Arduino-Mega`)

[![PacMan-Arduino-Mega](https://img.shields.io/badge/PacMan--Arduino--Mega-ATmega2560-00979D?style=for-the-badge&logo=arduino&logoColor=white)](https://github.com/cnaustin/PacMan-Arduino-Mega)
[![Download Latest Release](https://img.shields.io/github/v/release/cnaustin/PacMan-Arduino-Mega?label=Download&style=for-the-badge&logo=windows)](https://github.com/cnaustin/PacMan-Arduino-Mega/releases/latest)
[![License: MIT](https://img.shields.io/github/license/cnaustin/PacMan-Arduino-Mega?style=for-the-badge)](LICENSE)
[![GitHub Issues](https://img.shields.io/github/issues/cnaustin/PacMan-Arduino-Mega?style=for-the-badge)](https://github.com/cnaustin/PacMan-Arduino-Mega/issues)


A hardware-backed 1980 arcade Pac-Man implementation and live virtual machine debugger powered by an **Arduino Mega 2560** and a **.NET 11 Windows Forms** split-screen console (`PacManConsole`).

The Arduino Mega executes the Pac-Man arcade logic inside a custom CHIP-8-inspired virtual machine (`MegaVM`) with 4 KB of virtual SRAM, streaming **1,060-byte telemetry frames at 500,000 bps** over USB serial while accepting **5-byte real-time control packets** from the Windows desktop console.

<details>
<summary><strong>Table of Contents</strong></summary>

- [Quick Start (Windows `.exe` Release)](#quick-start-windows-exe-release)
- [Screenshots](#screenshots)
- [Features](#features)
- [Repository Structure](#repository-structure)
- [Hardware & Software Requirements](#hardware--software-requirements-building-from-source)
- [Build & Run from Source](#build--run-from-source)
- [Controls & Usage](#controls--usage)
- [Serial Protocol Overview](#serial-protocol-overview-500000-bps-8-n-1)

</details>

---

## Quick Start (Windows `.exe` Release)

No Visual Studio or .NET SDK is required to run the prebuilt Windows release:

1. Download **`PacManConsole-win-x64.zip`** from the [Latest Release](https://github.com/cnaustin/PacMan-Arduino-Mega/releases/latest) page and extract it to a folder.
2. Connect your flashed **Arduino Mega 2560** via USB (defaults to **`COM3`**) and close any other serial monitor (such as Arduino IDE Serial Monitor or Tera Term).
3. Double-click **`PacManConsole.exe`** *(if Windows Defender SmartScreen prompts on first launch, click **More info** → **Run anyway**)*.
4. Confirm **`COM3`** is selected in the top-right toolbar and click **CONNECT**.

---

## Screenshots

### Gameplay & Ready State
![Pac-Man Ready Screen and Live Telemetry](images/ready.png)

### Game Over & Hardware Debugger View
![Pac-Man Game Over Screen and SRAM Heatmap](images/game_over.png)

### Hardware Debugger & Serial Panels

| COM Port & Audio Bar | CPU Registers | Execution Controls & Serial Log |
| :---: | :---: | :---: |
| ![COM Port and Mute Controls](images/com_port.png) | ![CPU Registers](images/cpu_registers.png) | ![Debugger Controls and Instruction Log](images/serial_com_log.png) |

---

## Features

### Arcade Gameplay & Audio (`PacManConsole`)
* **64×24 4-Bit Color GDI+ Renderer**: Unpacks 768-byte framebuffers into crisp maze walls, Pac-Dots, Power Pellets, animated directional Pac-Man sprites, Blinky, Pinky, Inky, Clyde, frightened blue ghosts, and bonus fruit.
* **On-Screen Arcade Banners**: Displays `READY!` during the opening jingle and `GAME OVER - PRESS ENTER` when all lives are lost.
* **1980 Arcade Audio Synthesizer (`PacManSoundEngine.cs`)**: Streams 16-bit, 22.05 kHz PCM audio on a dedicated background thread via Windows `winmm.dll` (`waveOut`)—including the opening jingle, background siren, alternating waka-waka dot chirps, power-pellet chime, and life-lost melody, complete with a **MUTE / UNMUTE** toggle.
* **Low-Latency Controls**: Intercepts **Arrow Keys** and **WASD** before WinForms focus navigation for instant tile turning, plus **Enter / Space** to start or reset after Game Over.

### Live Hardware & Virtual Machine Debugger
* **Custom Borderless Dark-Mode UI**: Features a custom Pac-Man & four-ghost title bar, resizable split-screen layout, and double-buffered rendering (`DoubleBufferedPanel`).
* **Live CPU Registers**: Displays real-time values for `PC`, `I`, `SP`, and all 16 general-purpose registers (`V0`–`VF`).
* **4 KB SRAM Memory Heatmap (`0x0000`–`0x0FFF`)**: Visualizes read/write activity across 256 16-byte memory blocks on a 16×16 color-coded grid.
* **Execution Controls**: Hardware **RUN**, **STEP**, **PAUSE**, and **RESET** commands transmitted directly to the Arduino Mega.
* **Serial Instruction Log**: Live scrolling disassembler decoding 16-bit `MegaVM` opcodes (`CLS`, `RET`, `JP`, `CALL`, `SE`, `SNE`, `LD`, `ADD`, `RND`, `DRW`, and timer instructions).

---

## Repository Structure

```text
PacMan-Arduino-Mega/
├── docs/                           # Architecture & serial protocol documentation
├── firmware/
│   └── MegaPacMan/                 # Arduino Mega 2560 C++ firmware & MegaVM engine
│       ├── MegaPacMan.ino          # Main sketch, serial framing & 35 FPS frame loop
│       ├── megavm.h                # Packet structs & MegaPacManVM class definition
│       ├── megavm.cpp              # Virtual machine memory & opcode execution
│       ├── megavm_arcade.cpp       # Pac-Man game rules, ghost behavior & collision logic
│       └── pacman_rom.h            # PROGMEM maze template & virtual ROM bytecode
├── images/                         # UI and hardware debugger screenshots
│   ├── ready.png
│   ├── game_over.png
│   ├── com_port.png
│   ├── cpu_registers.png
│   └── serial_com_log.png
├── tools/
│   └── PacManConsole/              # .NET 11 Windows Forms desktop console & debugger
│       ├── Program.cs              # High-DPI WinForms application entry point
│       ├── MainForm.cs             # Core form, serial telemetry coalescing & input handling
│       ├── MainForm.Layout.cs      # Custom title bar, split-screen layout & debugger controls
│       ├── MainForm.Rendering.cs   # GDI+ playfield & 16x16 SRAM heatmap renderers
│       ├── PacManSoundEngine.cs    # Low-latency Win32 waveOut PCM sound synthesizer
│       └── SerialClient.cs         # 500,000 bps serial protocol, XOR framing & disassembler
├── CHANGELOG.md
├── LICENSE
└── README.md
```

---

## Hardware & Software Requirements (Building from Source)

* **Hardware**: Arduino Mega 2560 (ATmega2560 @ 16 MHz) connected via USB (`COM3` default).
* **Firmware Toolchain**: Arduino IDE 2.x or `arduino-cli` (`arduino:avr:mega` core).
* **Desktop Runtime**: Windows 10/11 with the **.NET 11 SDK** (`net11.0-windows`).

---

## Build & Run from Source

### 1. Clone the Repository
```powershell
git clone https://github.com/cnaustin/PacMan-Arduino-Mega.git && cd PacMan-Arduino-Mega
```

### 2. Compile & Upload Firmware (Arduino Mega 2560)
*Skip this step if your Arduino Mega is already flashed.*
```powershell
arduino-cli compile --fqbn arduino:avr:mega firmware\MegaPacMan && arduino-cli upload -p COM3 --fqbn arduino:avr:mega firmware\MegaPacMan
```

### 3. Build & Launch `PacManConsole` (Windows)
Close any open serial monitor (such as Arduino IDE Serial Monitor or Tera Term) so `COM3` is available, then run:
```powershell
cd tools\PacManConsole && dotnet run -c Release
```

---

## Controls & Usage

1. Select your Arduino Mega COM port (defaults to **`COM3`**) in the top-right toolbar and click **CONNECT**.
2. Wait for the `READY!` banner and opening jingle to finish.
3. Play and inspect the virtual machine using the keyboard or toolbar:

| Input / Button | Action |
| :--- | :--- |
| **Arrow Keys** or **W / A / S / D** | Steer Pac-Man (Up, Down, Left, Right) |
| **Enter** or **Space** | Start / Restart game on `GAME OVER` |
| **MUTE / UNMUTE** | Toggle synthesized 1980 arcade sound effects |
| **RUN / STEP / PAUSE / RESET** | Control `MegaVM` execution on the Arduino Mega |

---

## Serial Protocol Overview (`500,000 bps`, `8-N-1`)

### Mega → Host: `TelemetryPacket` (`1,060 bytes`)

| Offset | Size | Field | Description |
| :--- | :--- | :--- | :--- |
| `0` | 2 B | Magic Header | ASCII `"MV"` (`0x4D`, `0x56`) |
| `2` | 1 B | `VmState` | `0x01` Running, `0x02` Paused, `0x03` Game Over |
| `3` | 1 B | `Flags` | Bit `0x01`: Sound active, Bit `0x02`: Dirty, Bit `0x04`: `READY!` hold |
| `4` | 6 B | Core Registers | `PC` (uint16), `I` (uint16), `SP` (uint8), `DelayTimer` (uint8) |
| `10` | 2 B | Timers / Pad | `SoundTimer` (uint8) + 1 reserved byte |
| `12` | 16 B | `V0`–`VF` | 16 general-purpose 8-bit virtual registers |
| `28` | 4 B | Trace Info | `LastOpcode` (uint16) and `LastAddr` (uint16) |
| `32` | 768 B | `Framebuffer` | 64×24 playfield packed at 2 pixels per byte (4-bit color index) |
| `800` | 256 B | `SramHeatmap` | 16×16 memory access intensity map covering 4 KB SRAM |
| `1056` | 3 B | Game State | `Score` (uint16) and `Lives` (uint8) |
| `1059` | 1 B | Checksum | Bitwise XOR of bytes `0` through `1058` |

### Host → Mega: `ControlPacket` (`5 bytes`)

| Offset | Size | Field | Description |
| :--- | :--- | :--- | :--- |
| `0` | 2 B | Magic Header | ASCII `"PM"` (`0x50`, `0x4D`) |
| `2` | 1 B | `Command` | `0x00` NOP, `0x01` RUN, `0x02` PAUSE, `0x03` STEP, `0x04` RESET |
| `3` | 1 B | `KeyMask` | `0x01` Up, `0x02` Down, `0x04` Left, `0x08` Right, `0x10` Start |
| `4` | 1 B | Checksum | Bitwise XOR of bytes `0` through `3` |

---

## Author

**Christina Austin** ([@cnaustin](https://github.com/cnaustin))






