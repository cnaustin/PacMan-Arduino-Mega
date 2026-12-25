/*
 * File: megavm_arcade.cpp
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Split Pac-Man maze engine, ghost AI, and TelemetryPacket serializer
 *   - 12/25/2026: Added queued cornering (nextDir) so arrow keys turn smoothly at intersections
 * Description:
 *   Implements maze initialization, Pac-Man movement with queued cornering, dot/power-pellet
 *   scoring, ghost pathfinding, 4-bit color pixel packing, and XOR packet checksums.
 */

#include "megavm.h"
#include "pacman_rom.h"
#include <string.h>

// Copies the 64x24 ASCII maze blueprint from Flash into playfield[][] and spawns entities
void MegaPacManVM::initMaze() {
    for (uint8_t y = 0; y < FB_HEIGHT; y++) {
        for (uint8_t x = 0; x < FB_WIDTH; x++) {
            char tile = (char)pgm_read_byte(&MAZE_TEMPLATE[y][x]);
            if (tile == '#') {
                playfield[y][x] = COL_WALL;
            } else if (tile == '.') {
                playfield[y][x] = COL_DOT;
            } else if (tile == 'o') {
                playfield[y][x] = COL_POWER;
            } else {
                playfield[y][x] = COL_BG;
            }
        }
    }

    // Spawn Pac-Man in the lower-center corridor facing left
    pacX   = 31;
    pacY   = 17;
    pacDir = KEY_LEFT;

    // Spawn the 4 ghosts (Blinky, Pinky, Inky, Clyde) in their starting positions
    ghostX[0] = 29; ghostY[0] = 9;  ghostDir[0] = KEY_LEFT;
    ghostX[1] = 31; ghostY[1] = 11; ghostDir[1] = KEY_UP;
    ghostX[2] = 33; ghostY[2] = 11; ghostDir[2] = KEY_RIGHT;
    ghostX[3] = 35; ghostY[3] = 9;  ghostDir[3] = KEY_RIGHT;
}

// Checks whether a playfield coordinate is out of bounds or blocked by a blue wall
bool MegaPacManVM::isWall(uint8_t x, uint8_t y) const {
    return (x >= FB_WIDTH || y >= FB_HEIGHT) ? true : (playfield[y][x] == COL_WALL);
}

// Advances one full 30 Hz frame of VM execution, Pac-Man input, ghost AI, and collisions
void MegaPacManVM::updateFrame(uint8_t keyMask) {
    frameCounter++;
    decayHeatmap(); // Cool down SRAM heatmap cells slightly each frame

    // Run 8 virtual CPU instructions per video frame so registers and SRAM heatmap stay live
    for (uint8_t i = 0; i < 8; i++) {
        stepInstruction();
    }

    // Decrement timers when active
    if (delayTimer > 0)      delayTimer--;
    if (soundTimer > 0)      soundTimer--;
    if (frightenedTimer > 0) frightenedTimer--;

    // Record requested direction from Windows keyboard without canceling current corridor travel
    uint8_t nextDir = pacDir;
    if (keyMask & KEY_UP)    nextDir = KEY_UP;
    if (keyMask & KEY_DOWN)  nextDir = KEY_DOWN;
    if (keyMask & KEY_LEFT)  nextDir = KEY_LEFT;
    if (keyMask & KEY_RIGHT) nextDir = KEY_RIGHT;

    // Move Pac-Man once every 2 frames (~15 tiles/sec at 30 FPS) for responsive control
    if ((frameCounter % 7) == 0) {
        // Check if the queued turn direction (nextDir) is open; if so, switch direction
        int8_t qx = (int8_t)pacX + ((nextDir == KEY_RIGHT) ? 1 : (nextDir == KEY_LEFT ? -1 : 0));
        int8_t qy = (int8_t)pacY + ((nextDir == KEY_DOWN) ? 1 : (nextDir == KEY_UP ? -1 : 0));
        if (qx < 0) qx = FB_WIDTH - 1;
        if (qx >= FB_WIDTH) qx = 0;

        if (!isWall((uint8_t)qx, (uint8_t)qy)) {
            pacDir = nextDir;
        }

        // Advance along active travel direction (pacDir) if clear
        int8_t nx = (int8_t)pacX + ((pacDir == KEY_RIGHT) ? 1 : (pacDir == KEY_LEFT ? -1 : 0));
        int8_t ny = (int8_t)pacY + ((pacDir == KEY_DOWN) ? 1 : (pacDir == KEY_UP ? -1 : 0));

        // Wrap around horizontally through the side warp tunnel
        if (nx < 0) nx = FB_WIDTH - 1;
        if (nx >= FB_WIDTH) nx = 0;

        if (!isWall((uint8_t)nx, (uint8_t)ny)) {
            pacX = (uint8_t)nx;
            pacY = (uint8_t)ny;

            uint8_t cell = playfield[pacY][pacX];
            if (cell == COL_DOT) {
                // Eat standard Pac-Dot (+10 points) and log activity in virtual SRAM
                playfield[pacY][pacX] = COL_BG;
                score += 10;
                soundTimer = 2;
                writeMem(0x0400 + pacY, pacX);
            } else if (cell == COL_POWER) {
                // Eat Power Pellet (+50 points) and turn ghosts vulnerable blue
                playfield[pacY][pacX] = COL_BG;
                score += 50;
                frightenedTimer = 120;
                soundTimer = 6;
                writeMem(0x0420, frightenedTimer);
            }
        }
    }

    // Move all 4 ghosts once every 3 frames (~10 tiles/sec at 30 FPS)
    if ((frameCounter % 7) == 0) {
        const uint8_t dirs[4] = { KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT };

        for (uint8_t g = 0; g < 4; g++) {
            uint8_t valid[4];
            uint8_t count = 0;

            for (uint8_t d = 0; d < 4; d++) {
                int8_t gx = (int8_t)ghostX[g] + ((dirs[d] == KEY_RIGHT) ? 1 : (dirs[d] == KEY_LEFT ? -1 : 0));
                int8_t gy = (int8_t)ghostY[g] + ((dirs[d] == KEY_DOWN) ? 1 : (dirs[d] == KEY_UP ? -1 : 0));
                if (gx < 0) gx = FB_WIDTH - 1;
                if (gx >= FB_WIDTH) gx = 0;

                if (!isWall((uint8_t)gx, (uint8_t)gy)) {
                    valid[count++] = dirs[d];
                }
            }

            if (count > 0) {
                bool keepDir = false;
                for (uint8_t k = 0; k < count; k++) {
                    if (valid[k] == ghostDir[g] && random(0, 100) < 75) {
                        keepDir = true;
                        break;
                    }
                }
                if (!keepDir) {
                    ghostDir[g] = valid[random(0, count)];
                }

                if (ghostDir[g] == KEY_UP)    ghostY[g]--;
                if (ghostDir[g] == KEY_DOWN)  ghostY[g]++;
                if (ghostDir[g] == KEY_LEFT)  ghostX[g] = (ghostX[g] == 0) ? (FB_WIDTH - 1) : (ghostX[g] - 1);
                if (ghostDir[g] == KEY_RIGHT) ghostX[g] = (ghostX[g] + 1) % FB_WIDTH;
            }
        }
    }

    // Check if all Pac-Dots and Power Pellets on the current level have been cleared
    bool dotsRemaining = false;
    for (uint8_t y = 0; y < FB_HEIGHT && !dotsRemaining; y++) {
        for (uint8_t x = 0; x < FB_WIDTH; x++) {
            if (playfield[y][x] == COL_DOT || playfield[y][x] == COL_POWER) {
                dotsRemaining = true;
                break;
            }
        }
    }
    if (!dotsRemaining) {
        score += 500;
        soundTimer = 12;
        initMaze();
        frameDirty = true;
        return;
    }

    // Resolve Pac-Man collisions with each ghost
    for (uint8_t g = 0; g < 4; g++) {
        if (ghostX[g] == pacX && ghostY[g] == pacY) {
            if (frightenedTimer > 0) {
                score += 200;
                soundTimer = 8;
                ghostX[g] = 31;
                ghostY[g] = 11;
            } else {
                soundTimer = 15;
                if (lives > 0) {
                    lives--;
                }
                if (lives == 0) {
                    reset();
                    return;
                }

                pacX = 31; pacY = 17;
                ghostX[0] = 29; ghostY[0] = 9;
                ghostX[1] = 31; ghostY[1] = 11;
                ghostX[2] = 33; ghostY[2] = 11;
                ghostX[3] = 35; ghostY[3] = 9;
            }
        }
    }

    frameDirty = true;
}

// Composites walls, dots, bonus fruit, Pac-Man, and ghosts into packed 4-bit VRAM (0x0C00..0x0EFF)
void MegaPacManVM::renderPlayfield() {
    for (uint8_t y = 0; y < FB_HEIGHT; y++) {
        for (uint8_t x = 0; x < FB_WIDTH; x++) {
            uint8_t color = playfield[y][x];

            if (x == 31 && y == 13 && color == COL_BG) {
                color = COL_FRUIT;
            }

            if (x == pacX && y == pacY) {
                color = COL_PACMAN;
            }

            for (uint8_t g = 0; g < 4; g++) {
                if (x == ghostX[g] && y == ghostY[g]) {
                    color = (frightenedTimer > 0) ? (uint8_t)COL_FRIGHTENED : (uint8_t)(COL_BLINKY + g);
                }
            }

            uint16_t addr = 0x0C00 + ((y * FB_WIDTH + x) >> 1);
            if ((x & 1) == 0) {
                sram[addr] = (sram[addr] & 0x0F) | (color << 4);
            } else {
                sram[addr] = (sram[addr] & 0xF0) | (color & 0x0F);
            }
        }
    }
}

// Populates all fields of the 1,060-byte TelemetryPacket and appends the XOR checksum
void MegaPacManVM::buildTelemetryPacket(TelemetryPacket& packet, uint8_t execState) {
    renderPlayfield();

    packet.magic[0]   = 0x4D;
    packet.magic[1]   = 0x56;
    packet.vmState    = execState;
    packet.flags      = ((soundTimer > 0) ? 0x01 : 0x00) | (frameDirty ? 0x02 : 0x00);

    packet.pc         = pc;
    packet.indexReg   = indexReg;
    packet.sp         = sp;
    packet.delayTimer = delayTimer;
    packet.soundTimer = soundTimer;
    packet.reserved   = 0x00;
    memcpy(packet.v, v, sizeof(v));

    packet.lastOpcode = lastOpcode;
    packet.lastAddr   = lastAddr;

    memcpy(packet.framebuffer, &sram[0x0C00], FB_PACKED_BYTES);
    memcpy(packet.sramHeatmap, heatmap, HEATMAP_CELLS);

    packet.score      = score;
    packet.lives      = lives;

    const uint8_t* raw = reinterpret_cast<const uint8_t*>(&packet);
    uint8_t xorSum = 0;
    for (uint16_t i = 0; i < sizeof(TelemetryPacket) - 1; i++) {
        xorSum ^= raw[i];
    }
    packet.checksum = xorSum;
    frameDirty = false;
}







