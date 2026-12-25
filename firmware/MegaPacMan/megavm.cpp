/*
 * File: megavm.cpp
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Split core CPU opcode execution and SRAM heatmap tracking into megavm.cpp
 *   - 12/25/2026: Added detailed inline comments for memory helpers and opcode decoding
 * Description:
 *   Implements MegaPacManVM reset, 4 KB virtual SRAM read/write heatmap tracking,
 *   and the 16-bit virtual CPU fetch/decode/execute instruction cycle.
 */

#include "megavm.h"
#include "pacman_rom.h"
#include <string.h>

// Constructor: resets virtual hardware to a known clean state on boot
MegaPacManVM::MegaPacManVM() {
    reset();
}

// Resets all virtual CPU registers, 4 KB SRAM, timers, and arcade entities
void MegaPacManVM::reset() {
    // Zero out virtual SRAM, call stack, V0..VF registers, and heatmap cells
    memset(sram, 0, sizeof(sram));
    memset(stack, 0, sizeof(stack));
    memset(v, 0, sizeof(v));
    memset(heatmap, 0, sizeof(heatmap));

    // Set initial CPU register values (programs always start at 0x0200)
    pc         = VM_PROGRAM_START;
    indexReg   = 0x0300;
    sp         = 0;
    delayTimer = 0;
    soundTimer = 0;
    lastOpcode = 0x0000;
    lastAddr   = VM_PROGRAM_START;

    // Copy ROM bytecode from ATmega2560 Flash (PROGMEM) into virtual SRAM at 0x0200
    for (uint16_t i = 0; i < PACMAN_ROM_SIZE; i++) {
        writeMem(VM_PROGRAM_START + i, pgm_read_byte(&PACMAN_ROM[i]));
    }

    // Reset arcade score, lives, timers, and maze layout
    score           = 0;
    lives           = 3;
    frightenedTimer = 0;
    frameCounter    = 0;
    frameDirty      = true;

    initMaze();
    renderPlayfield();
}

// Reads a byte from virtual SRAM (wrapped to 4 KB) and logs a read hit on the heatmap
uint8_t MegaPacManVM::readMem(uint16_t addr) {
    uint16_t masked = addr & (VM_SRAM_SIZE - 1); // Wrap address safely within 0x0000..0x0FFF
    recordHeat(masked, 45);                      // Moderate heat boost for memory reads
    return sram[masked];
}

// Writes a byte to virtual SRAM (wrapped to 4 KB) and logs a write hit on the heatmap
void MegaPacManVM::writeMem(uint16_t addr, uint8_t value) {
    uint16_t masked = addr & (VM_SRAM_SIZE - 1); // Wrap address safely within 0x0000..0x0FFF
    sram[masked] = value;
    recordHeat(masked, 90);                      // Stronger heat boost for memory writes
}

// Increases the heat value for the 16-byte SRAM region containing addr, saturating at 255
void MegaPacManVM::recordHeat(uint16_t addr, uint8_t boost) {
    uint8_t cell = (uint8_t)(addr >> 4);         // Divide address by 16 to map 4096 B -> 256 cells
    uint16_t nextVal = (uint16_t)heatmap[cell] + boost;
    heatmap[cell] = (nextVal > 255) ? 255 : (uint8_t)nextVal;
}

// Cools down every heatmap cell slightly per frame so inactive RAM fades back to dark blue
void MegaPacManVM::decayHeatmap() {
    for (uint16_t i = 0; i < HEATMAP_CELLS; i++) {
        heatmap[i] = (heatmap[i] > 6) ? (heatmap[i] - 6) : 0;
    }
}

// Fetches, decodes, and executes one 16-bit virtual CPU instruction
void MegaPacManVM::stepInstruction() {
    // Record the fetch address and read the 2-byte big-endian instruction from SRAM
    lastAddr = pc;
    uint16_t opcode = ((uint16_t)readMem(pc) << 8) | readMem(pc + 1);
    lastOpcode = opcode;
    pc += 2; // Advance Program Counter to the next 2-byte instruction

    // Extract standard opcode bitfields
    uint16_t nnn = opcode & 0x0FFF;        // Lowest 12 bits: 12-bit memory address
    uint8_t  nn  = opcode & 0x00FF;        // Lowest 8 bits: 8-bit immediate constant
    uint8_t  n   = opcode & 0x000F;        // Lowest 4 bits: 4-bit nibble / sprite height
    uint8_t  x   = (opcode >> 8) & 0x0F;   // Second nibble: register index Vx (0..15)
    uint8_t  y   = (opcode >> 4) & 0x0F;   // Third nibble: register index Vy (0..15)

    // Decode based on the top 4 bits (most significant nibble)
    switch (opcode & 0xF000) {
        case 0x0000:
            if (opcode == 0x00E0) {
                // 00E0 (CLS): Clear virtual VRAM region in SRAM
                for (uint16_t addr = 0x0F00; addr < 0x0FFF; addr++) {
                    writeMem(addr, 0x00);
                }
            } else if (opcode == 0x00EE && sp > 0) {
                // 00EE (RET): Pop return address from call stack into PC
                pc = stack[--sp];
            }
            break;

        case 0x1000:
            // 1NNN (JP addr): Unconditional jump to address NNN
            pc = nnn;
            break;

        case 0x2000:
            // 2NNN (CALL addr): Push current PC onto stack and jump to subroutine at NNN
            if (sp < VM_STACK_DEPTH) {
                stack[sp++] = pc;
                pc = nnn;
            }
            break;

        case 0x3000:
            // 3XNN (SE Vx, byte): Skip next instruction if Vx equals NN
            if (v[x] == nn) {
                pc += 2;
            }
            break;

        case 0x4000:
            // 4XNN (SNE Vx, byte): Skip next instruction if Vx does not equal NN
            if (v[x] != nn) {
                pc += 2;
            }
            break;

        case 0x6000:
            // 6XNN (LD Vx, byte): Load immediate byte NN into register Vx
            v[x] = nn;
            break;

        case 0x7000:
            // 7XNN (ADD Vx, byte): Add immediate byte NN to register Vx (no carry flag)
            v[x] = (uint8_t)(v[x] + nn);
            break;

        case 0x8000:
            if (n == 0x0) {
                // 8XY0 (LD Vx, Vy): Copy value of register Vy into Vx
                v[x] = v[y];
            } else if (n == 0x4) {
                // 8XY4 (ADD Vx, Vy): Add Vy to Vx and set VF = 1 on 8-bit overflow
                uint16_t sum = (uint16_t)v[x] + v[y];
                v[0xF] = (sum > 0xFF) ? 1 : 0;
                v[x] = (uint8_t)sum;
            }
            break;

        case 0xA000:
            // ANNN (LD I, addr): Set 16-bit Index register I to address NNN
            indexReg = nnn;
            break;

        case 0xC000:
            // CXNN (RND Vx, byte): Generate random byte, bitwise-AND with NN, store in Vx
            v[x] = (uint8_t)(random(0, 256) & nn);
            break;

        case 0xD000:
            // DXYN (DRW Vx, Vy, nibble): Read n sprite bytes starting at I and write to virtual VRAM
            v[0xF] = 0;
            for (uint8_t row = 0; row < n; row++) {
                uint8_t spriteByte = readMem(indexReg + row);
                uint16_t vramAddr = 0x0F00 + (((v[y] + row) * 8 + (v[x] >> 3)) & 0x00FF);
                writeMem(vramAddr, spriteByte);
            }
            frameDirty = true;
            break;

        case 0xF000:
            if (nn == 0x15) {
                // FX15 (LD DT, Vx): Load Delay Timer from Vx
                delayTimer = v[x];
            } else if (nn == 0x18) {
                // FX18 (LD ST, Vx): Load Sound Timer from Vx
                soundTimer = v[x];
            } else if (nn == 0x1E) {
                // FX1E (ADD I, Vx): Add Vx to Index register I
                indexReg = (indexReg + v[x]) & 0x0FFF;
            }
            break;

        default:
            // Ignore unimplemented opcodes safely
            break;
    }

    // Mirror live arcade coordinates, score, and lives into registers V8..VE
    // so the desktop Register Inspector displays real-time game telemetry
    v[0x8] = pacX;
    v[0x9] = pacY;
    v[0xA] = ghostX[0];
    v[0xB] = ghostY[0];
    v[0xC] = (uint8_t)(score & 0xFF);
    v[0xD] = (uint8_t)((score >> 8) & 0xFF);
    v[0xE] = lives;
}
