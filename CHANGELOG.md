# Changelog

All notable changes to **Pac-Man with Arduino Mega 2560 (`PacMan-Arduino-Mega`)** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com), and this project adheres to [Semantic Versioning](https://semver.org).

---

## - 12/25/2026

### Added
* **Arduino Mega 2560 Firmware (`firmware/MegaPacMan`)**:
  * Custom CHIP-8-inspired virtual machine (`MegaVM`) with 4 KB virtual SRAM (`0x0000`–`0x0FFF`), 16 general-purpose registers (`V0`–`VF`), call stack, delay/sound timers, and PROGMEM maze/ROM storage.
  * Complete 1980 Pac-Man arcade rules (`megavm_arcade.cpp`) with swept tile-swap collision detection, ghost behavior (Blinky, Pinky, Inky, Clyde, and frightened mode), life-loss tracking, Game Over state (`0x03`), and `READY!` intro hold flag (`0x04`).
  * Non-blocking `28,500 µs` (~35.09 FPS) frame loop transmitting **1,060-byte `TelemetryPacket`** frames at **500,000 bps** with XOR checksum verification and receiving **5-byte `ControlPacket`** commands.
* **.NET 11 Windows Forms Console & Debugger (`tools/PacManConsole`)**:
  * Split-screen dark-mode UI (`MainForm.cs`, `MainForm.Layout.cs`) with a custom borderless title bar featuring the yellow Pac-Man emblem and all four full-color ghosts.
  * 64×24 4-bit color GDI+ playfield renderer (`MainForm.Rendering.cs`) with directional animated Pac-Man mouth chomping, scalloped-skirt ghosts, frightened ghost expressions, and `READY!` / `GAME OVER - PRESS ENTER` banners.
  * 1980 arcade PCM sound synthesizer (`PacManSoundEngine.cs`) streaming 16-bit, 22.05 kHz audio via `winmm.dll` (`waveOut`) for the opening jingle, siren, alternating waka-waka dot chirps, power-pellet chime, and life-lost melody, plus a **MUTE / UNMUTE** toggle.
  * Live hardware debugger displaying `PC`, `I`, `SP`, `V0`–`VF`, a 16×16 4 KB SRAM memory access heatmap, **RUN / STEP / PAUSE / RESET** buttons, and a real-time 16-bit opcode disassembler log.
  * Low-latency **Arrow Key** and **WASD** steering via `ProcessCmdKey` and **Enter / Space** restart on Game Over.
* **Documentation & Release Packaging**:
  * Comprehensive `README.md` with screenshots, serial protocol specification, source build instructions, and self-contained `win-x64` release quick-start guide (`PacManConsole-win-x64.zip`).
