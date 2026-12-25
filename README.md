# Pac-Man with Arduino Mega

A hardware-hosted retro arcade virtual machine and real-time hardware debugger running on a bare **Arduino Mega 2560** with **zero external components**—just the board and a USB cable.

The ATmega2560 executes game logic inside its **8 KB SRAM** and **256 KB Flash**, while streaming live video frames, CPU registers, disassembled opcodes, and a **4 KB SRAM memory access heatmap** over high-speed USB serial to a **.NET 11 Windows Forms** desktop console.

---

## Features

* **Zero Extra Hardware**: Runs on a stock Arduino Mega 2560 over its built-in USB-to-serial connection.
* **Hardware-Hosted Virtual Machine**: Executes Pac-Man game code directly on the AVR microcontroller with full register (`PC`, `I`, `SP`, `V0–VF`) and stack tracking.
* **Split-Screen Desktop Console (.NET 11 WinForms)**:
  * **Left Panel**: Real-time Pac-Man arcade display driven by framebuffers streamed from the Mega.
  * **Right Panel**: Live CPU register inspector, 4 KB SRAM read/write heatmap, real-time opcode disassembler log, and interactive execution controls (`RUN`, `STEP`, `PAUSE`, `RESET`).
* **Cycle-Stepping Debugger**: Pause gameplay at any moment and single-step individual instructions on physical silicon.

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

    Input -->|"Input & Run/Step/Reset (4 B)"| Serial
    Serial --> VM
    VM <-->|"Read / Write"| RAM
    VM -->|"Framebuffer + Registers + Heatmap"| Serial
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
    WinForms->>Serial: Send 4-Byte Control & Input Packet
    Serial->>Mega: RX Interrupt / Packet Parse

    loop Every Frame (60 FPS) or Single Opcode (STEP)
        Mega->>Mega: Fetch, Decode & Execute Opcode
        Mega->>Mega: Update Registers (PC, I, SP, V0-VF) & SRAM Heatmap
    end

    Mega->>Serial: Stream Binary State Packet (Framebuffer + Registers + Heatmap)
    Serial->>WinForms: Receive & Validate Frame Packet
    WinForms->>User: Render Pac-Man Maze, Registers & Memory Grid
```

## Repository Structure

```text
|-- docs/                                    # Architecture notes and serial protocol specification
|   +-- serial_protocol.md                   # Binary packet layout (PC -> Mega input, Mega -> PC state)
|-- firmware/                                # Arduino Mega 2560 C++ virtual machine & game engine
|   +-- MegaPacMan/

|       |-- MegaPacMan.ino                   # Main loop, 500,000 bps serial bridge, and step/run state machine
|       |-- chip8_vm.h                       # 4 KB SRAM virtual machine, register file, and opcode declarations
|       |-- chip8_vm.cpp                     # Fetch/decode/execute loop, sprite collision, and memory heatmap tracker
|       +-- pacman_rom.h                     # Built-in Pac-Man ROM bytecode stored in ATmega2560 PROGMEM Flash
|-- tools/                                   # Host PC companion application (.NET 11 Windows Forms)
|   +-- PacManConsole/

|       |-- PacManConsole.csproj             # .NET 11 Windows Forms project configuration
|       |-- Program.cs                       # Application entry point
|       |-- MainForm.cs                      # Split-screen Pac-Man canvas, register view, SRAM heatmap, and controls
|       +-- SerialClient.cs                  # High-speed COM port framing, keyboard forwarding, and packet parser
|-- Images/                                  # Screenshots and animated GIFs for README.md
|-- .gitignore                               # Ignores Visual Studio, .NET build outputs, and Arduino build artifacts
|-- LICENSE                                  # MIT License
+-- README.md                                # Project overview, architecture diagram, and quick-start guide
```

---

## Quick Start

### Prerequisites
* **Hardware**: Arduino Mega 2560 + USB Type-B cable
* **Firmware Toolchain**: Arduino IDE 2.x (or `arduino-cli`)
* **Desktop Console**: Windows 10/11 with **.NET 11 SDK** (or Visual Studio 2022/2026)

### 1. Clone the Repository
```bash
git clone https://github.com/cnaustin/PacMan-Arduino-Mega.git && cd PacMan-Arduino-Mega
```

### 2. Flash the Arduino Mega Firmware
1. Open `firmware/MegaPacMan/MegaPacMan.ino` in the Arduino IDE.
2. Select **Tools > Board > Arduino AVR Boards > Arduino Mega or Mega 2560**.
3. Select your Mega's **COM Port** and click **Upload**.

### 3. Build & Run the Desktop Console
```bash
dotnet run --project tools/PacManConsole
```

---

## Roadmap

* [x] **v0.1**: Repository architecture, serial protocol spec, and documentation
* [ ] **v0.2**: Arduino Mega 4 KB SRAM virtual machine core and USB serial telemetry streamer
* [ ] **v0.3**: .NET 11 Windows Forms split-screen console with live register view and SRAM heatmap
* [ ] **v1.0**: Full playable Pac-Man gameplay, cycle-stepping debugger, and hardware screenshots

---

## Author & Credits

* **Author**: Christina Austin ([@cnaustin](https://github.com/cnaustin))
* **Created**: 12/25/2026
* **Hardware & Architecture**: Built for the **Arduino Mega 2560 (ATmega2560)** and **.NET 11 Windows Forms**
* **Acknowledgments**:
  * Inspired by classic **CHIP-8 / Super-CHIP** virtual machine specifications and retro arcade hardware architecture
  * Original *Pac-Man* concept created by Toru Iwatani and Namco (1980); this project is a non-commercial educational and hardware-debugging showcase

---

## License

This project is licensed under the MIT License — see the [LICENSE](LICENSE) file for details.

