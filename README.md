# Pac-Man with Arduino Mega

A hardware-hosted retro arcade virtual machine and real-time hardware debugger running on a bare **Arduino Mega 2560** with **zero external components**—just the board and a USB cable.

The ATmega2560 executes game logic inside its **8 KB SRAM** and **256 KB Flash**, while streaming live video frames, CPU registers, disassembled opcodes, and a **4 KB SRAM memory access heatmap** over high-speed USB serial to a **.NET 11 Windows Forms** desktop console.

![Live Pac-Man Gameplay and Hardware Telemetry Console](images/pac-man.png)

---

## Features

* **Zero Extra Hardware**: Runs on a stock Arduino Mega 2560 over its built-in USB-to-serial connection.
* **Hardware-Hosted Virtual Machine (`MegaVM`)**: Executes Pac-Man game logic and 16-bit virtual opcodes directly on the ATmega2560 microcontroller with full register (`PC`, `I`, `SP`, `V0–VF`) and stack tracking.
* **Split-Screen Desktop Console (.NET 11 WinForms)**:
  * **Left Panel**: Real-time 64×24 color Pac-Man arcade display with queued cornering (`Arrows` / `WASD`) and automatic multi-level progression.
  * **Right Panel**: Live CPU register inspector, 256-cell 4 KB SRAM read/write heatmap, real-time opcode disassembler log, and interactive execution controls (`RUN`, `STEP`, `PAUSE`, `RESET`).
* **Cycle-Stepping Debugger**: Pause gameplay at any moment and single-step individual instructions on physical silicon.

---

## Console Walkthrough

| Initial Console Startup (`init.png`) | Arduino Mega COM Port Connected (`connect_com_port.png`) |
| :---: | :---: |
| ![Initial Startup](images/init.png) | ![COM Port Connected](images/connect_com_port.png) |

---

## System Architecture

### Component & Data-Flow Overview

```mermaid
%%{init: {'theme': 'base', 'themeVariables': { 'primaryColor': '#0F172A', 'primaryTextColor': '#F8FAFC', 'primaryBorderColor': '#38BDF8', 'lineColor': '#FACC15', 'secondaryColor': '#064E3B', 'tertiaryColor': '#1E293B', 'fontFamily': 'Segoe UI, sans-serif' }}}%%
flowchart LR
    subgraph PC["Windows Host (.NET 11 WinForms Console)"]
        direction TB
        UI["Split-Screen UI<br/>Pac-Man Display + Telemetry"]
        Input["Keyboard Input &<br/>Debug Controls"]
    end

    subgraph Mega["Arduino Mega 2560 (ATmega2560)"]
        direction TB
        Serial["USB Serial Bridge<br/>500,000 bps"]
        VM["MegaVM Engine<br/>Fetch / Decode / Execute"]
        RAM["4 KB Virtual SRAM<br/>+ Heatmap Tracker"]
    end

    Input -->|"Input & Run/Step/Reset (5 B)"| Serial
    Serial --> VM
    VM <-->|"Read / Write"| RAM
    VM -->|"Framebuffer + Registers + Heatmap (1,060 B)"| Serial
    Serial --> UI

    classDef pcBox fill:#1E3A8A,stroke:#60A5FA,stroke-width:2px,color:#EFF6FF
    classDef pcNode fill:#1D4ED8,stroke:#93C5FD,stroke-width:2px,color:#FFFFFF,font-weight:bold
    classDef megaBox fill:#064E3B,stroke:#34D399,stroke-width:2px,color:#ECFDF5
    classDef megaNode fill:#047857,stroke:#6EE7B7,stroke-width:2px,color:#FFFFFF,font-weight:bold
    classDef ramNode fill:#78350F,stroke:#FBBF24,stroke-width:2px,color:#FEF3C7,font-weight:bold

    class PC pcBox
    class UI,Input pcNode
    class Mega megaBox
    class Serial,VM megaNode
    class RAM ramNode
```

### Real-Time Frame & Cycle-Step Sequence

```mermaid
%%{init: {'theme': 'base', 'themeVariables': { 'actorBkg': '#1D4ED8', 'actorBorder': '#93C5FD', 'actorTextColor': '#FFFFFF', 'signalColor': '#FACC15', 'signalTextColor': '#E2E8F0', 'labelBoxBkgColor': '#0F172A', 'labelBoxBorderColor': '#38BDF8', 'labelTextColor': '#F8FAFC', 'loopTextColor': '#FACC15', 'noteBkgColor': '#064E3B', 'noteBorderColor': '#34D399', 'noteTextColor': '#ECFDF5' }}}%%
sequenceDiagram
    autonumber
    participant User as Player / Debugger
    participant WinForms as .NET 11 PacManConsole
    participant Serial as USB Serial (500 kbps)
    participant Mega as Arduino Mega 2560 VM

    User->>WinForms: Press Arrow Key or Click RUN / STEP
    WinForms->>Serial: Send 5-Byte Control & Input Packet
    Serial->>Mega: RX Interrupt / Packet Parse

    loop Every Frame or Single Opcode (STEP)
        Mega->>Mega: Fetch, Decode & Execute Opcode
        Mega->>Mega: Update Registers (PC, I, SP, V0-VF) & SRAM Heatmap
    end

    Mega->>Serial: Stream 1,060-Byte Telemetry Packet (64-Byte Chunks)
    Serial->>WinForms: Receive & Validate XOR Checksum
    WinForms->>User: Render Pac-Man Maze, Registers & Memory Grid
```

---

## Repository Structure

```text
|-- docs/                                    # Architecture notes and binary protocol specification
|   +-- serial_protocol.md                   # 5-byte RX / 1,060-byte TX packet layout and color palette
|-- firmware/                                # Arduino Mega 2560 C++ virtual machine & game engine
|   +-- MegaPacMan/

|       |-- MegaPacMan.ino                   # Main loop, 500,000 bps chunked serial bridge, and RX parser
|       |-- megavm.h                         # 4 KB SRAM virtual machine, register file, and packet structs
|       |-- megavm.cpp                       # Fetch/decode/execute loop and 256-cell SRAM heatmap tracker
|       |-- megavm_arcade.cpp                # Pac-Man queued cornering, ghost AI, and multi-level engine
|       +-- pacman_rom.h                     # Built-in Pac-Man ROM bytecode & 64x24 maze in PROGMEM Flash
|-- tools/                                   # Host PC companion application (.NET 11 Windows Forms)
|   +-- PacManConsole/

|       |-- PacManConsole.csproj             # .NET 11 Windows Forms project configuration
|       |-- Program.cs                       # Application entry point
|       |-- MainForm.cs                      # Core form logic, serial state sync, and keyboard forwarding
|       |-- MainForm.Layout.cs               # Split-screen dark-mode WinForms layout and debugger buttons
|       |-- MainForm.Rendering.cs            # GDI+ 64x24 color Pac-Man renderer and 16x16 SRAM heatmap
|       +-- SerialClient.cs                  # High-speed COM port framing, XOR verification, and disassembler
|-- images/                                  # Live hardware bring-up and gameplay screenshots

|   |-- init.png                             # Initial desktop console startup screen
|   |-- connect_com_port.png                 # Serial connection established with Arduino Mega 2560
|   +-- pac-man.png                          # Live Pac-Man gameplay, registers, SRAM heatmap, and opcodes
|-- .gitignore                               # Ignores Visual Studio, .NET build outputs, and Arduino artifacts
|-- LICENSE                                  # MIT License
+-- README.md                                # Project overview, diagrams, screenshots, and quick-start guide
```

---

## Quick Start

### Prerequisites
* **Hardware**: Arduino Mega 2560 + standard USB-A to USB-B cable (the square printer-style USB connector)
* **Firmware Toolchain**: Arduino IDE 2.x (or `arduino-cli`)
* **Desktop Console**: Windows 10/11 with **.NET 11 SDK** and **Visual Studio 2026** (*.NET desktop development* workload)

### 1. Clone the Repository
```bash
git clone https://github.com/cnaustin/PacMan-Arduino-Mega.git && cd PacMan-Arduino-Mega
```

### 2. Flash the Arduino Mega Firmware
1. **Connect Hardware**: Plug your **Arduino Mega 2560** into your PC using a standard USB-A to USB-B cable (the square printer-style USB connector) (no breadboard wiring or external parts required).
2. **Open the Multi-File Sketch**: Launch the **Arduino IDE** and open `firmware/MegaPacMan/MegaPacMan.ino` (**File > Open**). All companion files (`megavm.h`, `megavm.cpp`, `megavm_arcade.cpp`, and `pacman_rom.h`) will automatically load as tabs in the editor.
3. **Select Board & Processor**:
   * Go to **Tools > Board > Arduino AVR Boards** and select **Arduino Mega or Mega 2560**. (if a **Tools > Processor** submenu appears, leave it on **ATmega2560 (Mega 2560)**).
4. **Select COM Port**: Go to **Tools > Port** and select the serial port labeled with your Arduino Mega (e.g., `COM3` or `COM4`).
5. **Verify & Upload**:
   * Click **Verify (`✓`)** to confirm clean compilation, then click **Upload (`→`)** to flash the firmware.
   * Wait for **`Done uploading`** in the output console—the onboard **`L`** and **`TX`** LEDs on the Mega will begin flickering as telemetry frames stream over USB.
6. **Free the Serial Port**: Ensure the Arduino **Serial Monitor** and **Serial Plotter** are closed so the COM port is available for `PacManConsole`.

### 3. Build & Run the .NET 11 Desktop Console

#### Option A: Download & Run Prebuilt Executable (Easiest — No Build Required)
1. Download **`PacManConsole-win-x64.zip`** from the [Releases](https://github.com/cnaustin/PacMan-Arduino-Mega/releases/latest) page.
2. Extract the `.zip` archive to any folder on your Windows PC.
3. Double-click **`PacManConsole.exe`** to launch the desktop console immediately (self-contained—no .NET SDK or Visual Studio installation required).

#### Option B: Visual Studio
1. Open **Visual Studio 2026** > **Open a project or solution** and select `tools/PacManConsole/PacManConsole.csproj`.
2. Press **`Ctrl + Shift + B`** to compile, then press **`F5`** (or click **Start**) to run `PacManConsole`.

#### Option C: Command Line (`dotnet` CLI)
```bash
dotnet build tools/PacManConsole -c Release
dotnet run --project tools/PacManConsole -c Release
```

### 4. Connect & Play
1. Select your Mega's **COM Port** in the top-right dropdown and click **CONNECT**.
2. Use **Arrow Keys** or **`W A S D`** to move Pac-Man, and **`RUN`**, **`STEP`**, **`PAUSE`**, and **`RESET`** to debug.

---

## Roadmap

* [x] **v0.1**: Repository architecture, binary serial protocol spec, and documentation
* [x] **v0.2**: Arduino Mega 4 KB SRAM virtual machine core (`MegaVM`) and 500 kbps serial telemetry streamer
* [x] **v0.3**: .NET 11 Windows Forms split-screen console with live register view, SRAM heatmap, and disassembler
* [x] **v1.0**: Playable multi-level Pac-Man gameplay, cycle-stepping debugger, and live hardware screenshots

---

## Author & Credits

* **Author**: Christina Austin ([@cnaustin](https://github.com))
* **Created**: 12/25/2026
* **Hardware & Architecture**: Built for the **Arduino Mega 2560 (ATmega2560)** and **.NET 11 Windows Forms**
* **Acknowledgments**:
  * Inspired by classic **CHIP-8 / Super-CHIP** virtual machine specifications and retro arcade hardware architecture
  * Original *Pac-Man* concept created by Toru Iwatani and Namco (1980); this project is a non-commercial educational and hardware-debugging showcase

---

## License

This project is licensed under the MIT License — see the [LICENSE](LICENSE) file for details.






