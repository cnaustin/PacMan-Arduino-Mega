/*
 * File: megavm_arcade.cpp
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Description: Implements maze initialization, Pac-Man movement, scoring, ghost pathfinding, pixel packing, and packet checksums.
 */
#include "megavm.h"
#include "pacman_rom.h"
#include <string.h>

// Holds Pac-Man and ghosts idle during the ~4.35s startup jingle (~152 frames at 35 FPS)
static uint8_t readyFrames = 152;

// Copies the 64x24 ASCII maze blueprint from Flash into playfield[][] and spawns entities
void MegaPacManVM::initMaze() {
    // Loop through every row (y) and column (x) of the 64x24 maze
    for (uint8_t y = 0; y < FB_HEIGHT; y++) {
        for (uint8_t x = 0; x < FB_WIDTH; x++) {
            // Read one ASCII character from the PROGMEM maze template in Flash
            char tile = (char)pgm_read_byte(&MAZE_TEMPLATE[y][x]);

            // Convert the ASCII character into its 4-bit playfield color/tile ID
            if (tile == '#') 
                playfield[y][x] = COL_WALL;
            else if (tile == '.') 
                playfield[y][x] = COL_DOT;
            else if (tile == 'o') 
                playfield[y][x] = COL_POWER;
            else playfield[y][x] = COL_BG;
        }
    }

    // Spawn Pac-Man in the lower-center corridor facing left
    pacX = 31; pacY = 17;
    readyFrames = 45; pacDir = KEY_LEFT;

    // Hold gameplay for 152 frames (~4.35s) while the opening jingle plays
    readyFrames = 152;

    // Spawn the 4 ghosts (Blinky, Pinky, Inky, Clyde) in their starting positions
    ghostX[0] = 29; ghostY[0] = 9;  ghostDir[0] = KEY_LEFT;
    ghostX[1] = 31; ghostY[1] = 11; ghostDir[1] = KEY_UP;
    ghostX[2] = 33; ghostY[2] = 11; ghostDir[2] = KEY_RIGHT;
    ghostX[3] = 35; ghostY[3] = 9;  ghostDir[3] = KEY_RIGHT;
}

// Checks whether a playfield coordinate is out of bounds or blocked by a blue wall
bool MegaPacManVM::isWall(uint8_t x, uint8_t y) const {
    // Treat out-of-bounds coordinates as solid walls; otherwise check if the tile is COL_WALL
    return (x >= FB_WIDTH || y >= FB_HEIGHT) ? true : (playfield[y][x] == COL_WALL);
}

// Advances one full frame of VM execution, Pac-Man input, ghost movement, and collisions
void MegaPacManVM::updateFrame(uint8_t keyMask) {
    // Increment the total frame counter and fade older SRAM heatmap activity
    frameCounter++;
    decayHeatmap();

    // Pause movement while the opening jingle plays
    if (readyFrames > 0) {
        readyFrames--;

        if (frightenedTimer > 0) 
            frightenedTimer--;

        // Mark the frame dirty so the host keeps receiving READY! banner telemetry
        frameDirty = true;
        return;
    }

    // Execute 8 virtual machine opcodes per video frame to update registers and SRAM
    for (uint8_t i = 0; i < 8; i++)
        stepInstruction();

    // Count down the virtual machine's delay and sound timers at the frame rate
    if (delayTimer > 0) 
        delayTimer--;

    if (soundTimer > 0) 
        soundTimer--;

    // Translate the active keyMask bitmask into Pac-Man's requested next direction
    uint8_t nextDir = pacDir;
    if (keyMask & KEY_UP) 
        nextDir = KEY_UP;

    if (keyMask & KEY_DOWN) 
        nextDir = KEY_DOWN;

    if (keyMask & KEY_LEFT) 
        nextDir = KEY_LEFT;

    if (keyMask & KEY_RIGHT) 
        nextDir = KEY_RIGHT;

    // Move Pac-Man once every 7 frames (~5 tiles per second)
    if ((frameCounter % 7) == 0) {
        // Test the requested turn direction (qx, qy) with horizontal tunnel wrap-around
        int8_t qx = (int8_t)pacX + ((nextDir == KEY_RIGHT) ? 1 : (nextDir == KEY_LEFT ? -1 : 0));
        int8_t qy = (int8_t)pacY + ((nextDir == KEY_DOWN) ? 1 : (nextDir == KEY_UP ? -1 : 0));

        if (qx < 0) 
            qx = FB_WIDTH - 1;

        if (qx >= FB_WIDTH) 
            qx = 0;

        // Commit the turn only if the target tile is open (prevents corner snagging)
        if (!isWall((uint8_t)qx, (uint8_t)qy)) 
            pacDir = nextDir;

        // Calculate Pac-Man's next tile along his active direction, wrapping left/right tunnels
        int8_t nx = (int8_t)pacX + ((pacDir == KEY_RIGHT) ? 1 : (pacDir == KEY_LEFT ? -1 : 0));
        int8_t ny = (int8_t)pacY + ((pacDir == KEY_DOWN) ? 1 : (pacDir == KEY_UP ? -1 : 0));

        if (nx < 0) 
            nx = FB_WIDTH - 1;

        if (nx >= FB_WIDTH) 
            nx = 0;

        // Advance Pac-Man if the next tile is not a wall
        if (!isWall((uint8_t)nx, (uint8_t)ny)) {
            pacX = (uint8_t)nx;
            pacY = (uint8_t)ny;
            uint8_t cell = playfield[pacY][pacX];

            // Eat standard Pac-Dot (+10 points) and log activity in virtual SRAM
            if (cell == COL_DOT) {
                playfield[pacY][pacX] = COL_BG;
                score += 10;
                soundTimer = 2;
                // Write Pac-Man's X coordinate to row-indexed SRAM so the heatmap lights up
                writeMem(0x0400 + pacY, pacX);
            }
            // Eat Power Pellet (+50 points) and turn ghosts vulnerable blue
            else if (cell == COL_POWER) {
                playfield[pacY][pacX] = COL_BG;
                score += 50;
                // Set frightened mode duration to 120 frames and trigger power-pellet audio
                frightenedTimer = 120;
                soundTimer = 6;
                writeMem(0x0420, frightenedTimer);
            }
        }
    }
    // Move all four ghosts once every 7 frames
    if ((frameCounter % 7) == 0) {
        const uint8_t dirs[4] = { KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT };

        // Evaluate open neighbor tiles and step each of the 4 ghosts
        for (uint8_t g = 0; g < 4; g++) {
            uint8_t valid[4], count = 0;

            // Collect all non-wall directions around ghost g (with tunnel wrap-around)
            for (uint8_t d = 0; d < 4; d++) {
                int8_t gx = (int8_t)ghostX[g] + ((dirs[d] == KEY_RIGHT) ? 1 : (dirs[d] == KEY_LEFT ? -1 : 0));
                int8_t gy = (int8_t)ghostY[g] + ((dirs[d] == KEY_DOWN) ? 1 : (dirs[d] == KEY_UP ? -1 : 0));

                if (gx < 0) 
                    gx = FB_WIDTH - 1;

                if (gx >= FB_WIDTH) 
                    gx = 0;

                if (!isWall((uint8_t)gx, (uint8_t)gy)) 
                    valid[count++] = dirs[d];
            }

            if (count > 0) {
                // 75% chance to continue straight if the current direction is still open
                bool keepDir = false;

                for (uint8_t k = 0; k < count; k++) {
                    if (valid[k] == ghostDir[g] && random(0, 100) < 75) { 
                        keepDir = true; 
                        break; 
                    }
                }
                
                // Otherwise pick a random valid direction at intersections or dead ends
                if (!keepDir) 
                    ghostDir[g] = valid[random(0, count)];

                // Step the ghost one tile in its chosen direction
                if (ghostDir[g] == KEY_UP) 
                    ghostY[g]--;

                if (ghostDir[g] == KEY_DOWN) 
                    ghostY[g]++;

                if (ghostDir[g] == KEY_LEFT) 
                    ghostX[g] = (ghostX[g] == 0) ? (FB_WIDTH - 1) : (ghostX[g] - 1);

                if (ghostDir[g] == KEY_RIGHT) 
                    ghostX[g] = (ghostX[g] + 1) % FB_WIDTH;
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

    // Award a 500-point stage clear bonus and reset the maze if no dots remain
    if (!dotsRemaining) {
        score += 500;
        soundTimer = 12;
        initMaze(); 

        if (frightenedTimer > 0) 
            frightenedTimer--;
        
        frameDirty = true;
        return;
    }

    // Check if Pac-Man occupies the same tile as any of the 4 ghosts
    for (uint8_t g = 0; g < 4; g++) {
        if (ghostX[g] == pacX && ghostY[g] == pacY) {
            if (frightenedTimer > 0) {
                // Frightened ghost eaten: award 200 points and send ghost back to the center pen
                score += 200;
                soundTimer = 8;
                ghostX[g] = 31; ghostY[g] = 11;
            } 
            else {
                // Deadly collision: play life-lost sound and decrement remaining lives
                soundTimer = 15;
                if (lives > 0) 
                    lives--;
                // Stop resetting positions when lives hit 0 so the host switches to Game Over
                if (lives == 0) {
                    if (frightenedTimer > 0) frightenedTimer--;
                    frameDirty = true;
                    return;
                }

                // Spawn Pac-Man in the lower-center corridor facing left
                pacX = 31; pacY = 17;
                readyFrames = 45;

                // Spawn the 4 ghosts (Blinky, Pinky, Inky, Clyde) in their starting positions
                ghostX[0] = 29; ghostY[0] = 9;
                ghostX[1] = 31; ghostY[1] = 11;
                ghostX[2] = 33; ghostY[2] = 11;
                ghostX[3] = 35; ghostY[3] = 9;
            }
        }
    }

    // Tick down the frightened blue timer and flag the framebuffer as updated
    if (frightenedTimer > 0) 
        frightenedTimer--;
    
    frameDirty = true;
}

// Composites walls, dots, bonus fruit, Pac-Man, and ghosts into packed 4-bit VRAM (0x0C00..0x0EFF)
void MegaPacManVM::renderPlayfield() {
    for (uint8_t y = 0; y < FB_HEIGHT; y++) {
        for (uint8_t x = 0; x < FB_WIDTH; x++) {
            // Start with the static maze tile (background, wall, dot, or power pellet)
            uint8_t color = playfield[y][x];

            // Overlay the bonus fruit sprite at center tile (31, 13) if empty
            if (x == 31 && y == 13 && color == COL_BG) 
                color = COL_FRUIT;

            // Overlay Pac-Man at his current tile coordinate
            if (x == pacX && y == pacY) 
                color = COL_PACMAN;

            // Overlay each ghost (frightened blue if active, otherwise Blinky/Pinky/Inky/Clyde)
            for (uint8_t g = 0; g < 4; g++) {
                if (x == ghostX[g] && y == ghostY[g])
                    color = (frightenedTimer > 0) ? (uint8_t)COL_FRIGHTENED : (uint8_t)(COL_BLINKY + g);
            }

            // Pack two 4-bit pixels per byte into virtual SRAM (even X in high nibble, odd X in low nibble)
            uint16_t addr = 0x0C00 + ((y * FB_WIDTH + x) >> 1);
            if ((x & 1) == 0) 
                sram[addr] = (sram[addr] & 0x0F) | (color << 4);
            else 
                sram[addr] = (sram[addr] & 0xF0) | (color & 0x0F);
        }
    }
}

// Populates all fields of the 1,060-byte TelemetryPacket and appends the XOR checksum
void MegaPacManVM::buildTelemetryPacket(TelemetryPacket& packet, uint8_t execState) {
    // Render the latest playfield into virtual SRAM (0x0C00..0x0EFF) before copying
    renderPlayfield();

    // Write the 2-byte ASCII "MV" magic header and execution state
    packet.magic[0] = 0x4D; packet.magic[1] = 0x56;
    packet.vmState = execState;

    // Pack status bits: 0x01 = audio active, 0x02 = frame dirty, 0x04 = READY! hold active
    packet.flags = ((soundTimer > 0) ? 0x01 : 0x00) | (frameDirty ? 0x02 : 0x00) | ((readyFrames > 0) ? 0x04 : 0x00);

    // Copy CPU pointers, timers, general-purpose registers (V0..VF), and last opcode trace
    packet.pc = pc; packet.indexReg = indexReg; packet.sp = sp;
    packet.delayTimer = delayTimer; packet.soundTimer = soundTimer; packet.reserved = 0x00;
    memcpy(packet.v, v, sizeof(v));
    packet.lastOpcode = lastOpcode; packet.lastAddr = lastAddr;

    // Copy the 768-byte packed framebuffer and 256-byte SRAM heatmap
    memcpy(packet.framebuffer, &sram[0x0C00], FB_PACKED_BYTES);
    memcpy(packet.sramHeatmap, heatmap, HEATMAP_CELLS);

    // Write current score and remaining lives
    packet.score = score; packet.lives = lives;

    // Compute a bitwise XOR checksum across bytes 0..1058 for serial packet validation
    const uint8_t* raw = reinterpret_cast<const uint8_t*>(&packet);
    uint8_t xorSum = 0; 

    for (uint16_t i = 0; i < sizeof(TelemetryPacket) - 1; i++) 
        xorSum ^= raw[i];
    
    packet.checksum = xorSum;

    // Clear the dirty flag now that the frame has been packaged for transmission
    frameDirty = false;
}
