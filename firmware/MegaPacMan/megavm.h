/*
 * File: megavm.h
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Initial MegaVM definitions and packed serial telemetry structs
 *   - 12/25/2026: Split implementation into megavm.cpp and megavm_arcade.cpp
 *   - 12/25/2026: Added comprehensive inline comments across all enums, structs, and class members
 * Description:
 *   Declares the MegaPacManVM class, 4 KB virtual SRAM constants, arcade color palette,
 *   and packed binary serial packets (5-byte RX control, 1,060-byte TX telemetry).
 *
 *   4K ADDRESS SPACE LAYOUT:
 *   • 0x0000 – 0x01FF (Bytes 0 – 511): Reserved system/font/scratchpad space (512 bytes).
 *   • 0x0200 – 0x02FF (Bytes 512 – 767): Program ROM (256 bytes) —this is where the ROM bytecode loads so it has plenty of room to run.
 *   • 0x0300 – 0x0BFF (2,304 bytes): Data & Work RAM—where indexReg (I) points so the VM can read/write sprites, state variables, and tables without colliding with the instructions sitting in 0x0200–0x02FF.
 *   • 0x0C00 – 0x0EFF (Bytes 3,072 – 3,839): Video RAM (VRAM) (768 bytes) storing the 64 × 24 packed 4-bit playfield pixels.
 *   • 0x0F00 – 0x0FFF (Bytes 3,840 – 4,095): Upper system/stack/scratchpad space (256 bytes), ending at the very last byte (0x0FFF).
 */
#ifndef MEGAVM_H
#define MEGAVM_H

#include <Arduino.h>
#include <stdint.h>

// Virtual machine memory layout and display geometry constants
constexpr uint16_t VM_SRAM_SIZE     = 4096;     // 4 KB virtual address space (0x0000 - 0x0FFF) inside Mega's 8 KB SRAM
constexpr uint16_t VM_PROGRAM_START = 0x0200;   // Standard entry address where ROM bytecode is loaded
constexpr uint8_t  VM_STACK_DEPTH   = 16;       // Maximum nested subroutine call depth (16 levels)
constexpr uint8_t  FB_WIDTH         = 64;       // Horizontal playfield resolution in tiles/pixels
constexpr uint8_t  FB_HEIGHT        = 24;       // Vertical playfield resolution in tiles/pixels
constexpr uint16_t FB_PACKED_BYTES  = 768;      // 64 * 24 / 2 bytes (2 x 4-bit color pixels packed per byte)
constexpr uint16_t HEATMAP_CELLS    = 256;      // 256 cells summarizing 4 KB SRAM (16 consecutive bytes per cell)

// Execution states reported in TelemetryPacket.vmState (matches docs/serial_protocol.md)
enum VmExecState : uint8_t {
    VM_STATE_RUNNING  = 0x01, // VM is actively executing frames at 60 FPS
    VM_STATE_PAUSED   = 0x02, // VM is halted; registers and SRAM are frozen for inspection
    VM_STATE_GAMEOVER = 0x03  // Game over state reached
};

// Control commands sent from .NET 11 PacManConsole to Arduino Mega (ControlPacket.command)
enum HostCommand : uint8_t {
    CMD_NOP   = 0x00, // Input key update only; keep current RUN/PAUSE state
    CMD_RUN   = 0x01, // Resume continuous 60 FPS execution
    CMD_PAUSE = 0x02, // Pause execution immediately and transmit current state
    CMD_STEP  = 0x03, // Execute a single virtual opcode, transmit state, and remain paused
    CMD_RESET = 0x04  // Reload ROM from PROGMEM, clear registers/heatmap, and reset PC to 0x0200
};

// Bitmask flags representing active directional and action keys (ControlPacket.keyMask)
enum InputKeyMask : uint8_t {
    KEY_UP    = 0x01, // Bit 0: Up Arrow / W
    KEY_DOWN  = 0x02, // Bit 1: Down Arrow / S
    KEY_LEFT  = 0x04, // Bit 2: Left Arrow / A
    KEY_RIGHT = 0x08, // Bit 3: Right Arrow / D
    KEY_START = 0x10  // Bit 4: Enter / Space
};

// 4-bit color indices used in the 64x24 framebuffer (matches Section 3 in docs/serial_protocol.md)
enum ArcadeColor : uint8_t {
    COL_BG         = 0x0, // #05070E: Dark navy/black maze corridor background
    COL_WALL       = 0x1, // #1E40AF: Classic arcade blue maze wall
    COL_PACMAN     = 0x2, // #FACC15: Bright yellow Pac-Man sprite
    COL_DOT        = 0x3, // #FDE68A: Warm cream collectible Pac-Dot
    COL_POWER      = 0x4, // #FFFFFF: High-contrast white Power Pellet
    COL_BLINKY     = 0x5, // #EF4444: Red ghost (Blinky)
    COL_PINKY      = 0x6, // #F472B6: Pink ghost (Pinky)
    COL_INKY       = 0x7, // #38BDF8: Cyan ghost (Inky)
    COL_CLYDE      = 0x8, // #FB923C: Orange ghost (Clyde)
    COL_FRIGHTENED = 0x9, // #2563EB: Vulnerable blue ghost after eating a Power Pellet
    COL_FRUIT      = 0xA  // #10B981: Emerald green bonus fruit
};

// 5-byte binary packet received from the Windows .NET 11 desktop console
struct __attribute__((packed)) ControlPacket {
    uint8_t magic[2]; // Start-of-frame header bytes: 'P' (0x50), 'M' (0x4D)
    uint8_t command;  // Execution control command (HostCommand enum)
    uint8_t keyMask;  // Active keyboard bitmask (InputKeyMask enum)
    uint8_t checksum; // XOR checksum of bytes 0..3 for error detection
};

// 1,060-byte binary telemetry and video snapshot streamed from Arduino Mega to Windows
struct __attribute__((packed)) TelemetryPacket {
    uint8_t  magic[2];                   // Offset 0..1: Start-of-frame header 'M' (0x4D), 'V' (0x56)
    uint8_t  vmState;                    // Offset 2: Current execution state (VmExecState)
    uint8_t  flags;                      // Offset 3: Bit 0 = buzzer active, Bit 1 = framebuffer dirty
    uint16_t pc;                         // Offset 4..5: Program Counter (next opcode address)
    uint16_t indexReg;                   // Offset 6..7: 16-bit Index Register (I)
    uint8_t  sp;                         // Offset 8: Call stack pointer (0..15)
    uint8_t  delayTimer;                 // Offset 9: 60 Hz countdown delay timer
    uint8_t  soundTimer;                 // Offset 10: 60 Hz countdown sound timer
    uint8_t  reserved;                   // Offset 11: Alignment padding byte (always 0x00)
    uint8_t  v[16];                      // Offset 12..27: General-purpose registers V0 through VF
    uint16_t lastOpcode;                 // Offset 28..29: Most recently executed 16-bit opcode
    uint16_t lastAddr;                   // Offset 30..31: Virtual SRAM address where lastOpcode was fetched
    uint8_t  framebuffer[FB_PACKED_BYTES]; // Offset 32..799: 64x24 packed 4-bit color pixels
    uint8_t  sramHeatmap[HEATMAP_CELLS]; // Offset 800..1055: 256-cell SRAM read/write activity intensity
    uint16_t score;                      // Offset 1056..1057: Current Pac-Man score
    uint8_t  lives;                      // Offset 1058: Remaining Pac-Man lives (0..3)
    uint8_t  checksum;                   // Offset 1059: XOR checksum of all preceding bytes (0..1058)
};

class MegaPacManVM {
public:
    // Constructor: automatically initializes and resets the VM on power-up
    MegaPacManVM();

    // Clears virtual SRAM, reloads ROM from PROGMEM, resets registers, and rebuilds the maze
    void reset();

    // Fetches, decodes, and executes a single 16-bit virtual machine instruction
    void stepInstruction();

    // Advances Pac-Man movement, ghost AI, collisions, and 60 Hz timers by one video frame
    void updateFrame(uint8_t keyMask);

    // Gradually cools down all 256 SRAM heatmap cells so recent memory activity fades smoothly
    void decayHeatmap();

    // Renders the playfield, packs pixels, and computes the XOR checksum for TelemetryPacket
    void buildTelemetryPacket(TelemetryPacket& packet, uint8_t execState);

private:
    uint8_t  sram[VM_SRAM_SIZE];              // 4 KB virtual SRAM buffer inside ATmega2560 SRAM
    uint16_t pc;                              // Virtual Program Counter (starts at 0x0200)
    uint16_t indexReg;                        // Virtual Index Register (I) for memory pointers
    uint8_t  sp;                              // Virtual Stack Pointer
    uint16_t stack[VM_STACK_DEPTH];           // Subroutine return address stack
    uint8_t  v[16];                           // 16 general-purpose 8-bit registers (V0..VF)
    uint8_t  delayTimer;                      // General-purpose 60 Hz timer
    uint8_t  soundTimer;                      // Audio buzzer 60 Hz timer
    uint16_t lastOpcode;                      // Opcode executed during the most recent step
    uint16_t lastAddr;                        // Address of the most recent opcode

    uint8_t  playfield[FB_HEIGHT][FB_WIDTH];  // Persistent maze walls, dots, and power pellets
    uint8_t  heatmap[HEATMAP_CELLS];          // 256-byte read/write heat intensity array

    uint8_t  pacX, pacY, pacDir;              // Pac-Man grid coordinates and active travel direction
    uint8_t  ghostX[4], ghostY[4], ghostDir[4]; // Coordinates and directions for Blinky, Pinky, Inky, Clyde
    uint16_t score;                           // Player's current score
    uint8_t  lives;                           // Player's remaining lives
    uint8_t  frightenedTimer;                 // Countdown ticks remaining while ghosts are vulnerable blue
    uint16_t frameCounter;                    // Total elapsed frames since last reset
    bool     frameDirty;                      // True when display pixels have changed

    // Reads one byte from virtual SRAM and boosts the corresponding heatmap cell
    uint8_t readMem(uint16_t addr);

    // Writes one byte to virtual SRAM and boosts the corresponding heatmap cell
    void writeMem(uint16_t addr, uint8_t value);

    // Adds heat intensity (clamped to 255) to the 16-byte block containing addr
    void recordHeat(uint16_t addr, uint8_t boost);

    // Populates playfield[][] from MAZE_TEMPLATE in PROGMEM and places Pac-Man and ghosts
    void initMaze();

    // Composites walls, dots, fruit, Pac-Man, and ghosts into packed 4-bit VRAM (0x0C00..0x0EFF)
    void renderPlayfield();

    // Returns true if (x, y) is out of bounds or contains a maze wall tile
    bool isWall(uint8_t x, uint8_t y) const;
};

#endif // MEGAVM_H