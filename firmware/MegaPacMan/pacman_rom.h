/*
 * File: pacman_rom.h
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Added PROGMEM bytecode ROM image and 64x24 arcade maze blueprint
 *   - 12/25/2026: Added comprehensive inline comments for ROM opcodes and maze tiles
 * Description:
 *   Stores the virtual machine bytecode loop and 64x24 arcade maze blueprint in
 *   ATmega2560 Flash memory (PROGMEM) so they consume zero physical SRAM until copied.

 *   In MegaPacManVM (and CHIP-8), every 16-bit instruction is packed into 4 hex nibbles (4 bits each). 
 *   0x6000, 0x6001, 0xA300, 0x7001, 0x8200
 *   First nibble                                   Second nibble           Third                   Fourth nibble       
 *   6 = Load a const num into a reg                0 = into reg V0         00 = the num 0x00       Combined                     
 *   6 = Load a const num into a reg                1 = into reg V1         01 = the num 0x01       Combined                       
 *   A = Load a 12-bit mem addr into Index Reg I    300 = 12-bit target addr: (0x0300) inside the 4 KB sram array
 *   7 = Add a const num to a reg                   0 = into regi V0        01 = Add 1 to whatever is currently in V0.
 *   8 = Reg-to-reg ALU / transfer operations       2 = destination reg V2  0 = source reg V0       0 = direct copy V0 = V2    
 *   TODO...  
 */
#ifndef PACMAN_ROM_H
#define PACMAN_ROM_H

#include <Arduino.h>
#include <avr/pgmspace.h>
#include <stdint.h>

// Size in bytes of the embedded virtual machine ROM program
constexpr uint16_t PACMAN_ROM_SIZE = 32;

// 16-bit big-endian bytecode routine loaded into virtual SRAM at 0x0200 on reset.
// Executes real MegaVM opcodes (LD, ADD, RND, DRW, SE, JP) so the desktop disassembler
// log, CPU registers, and 4 KB SRAM heatmap reflect authentic instruction cycles.
const uint8_t PACMAN_ROM[PACMAN_ROM_SIZE] PROGMEM = {
    0x60, 0x00, // 0x0200: LD V0, 0x00     - Clear frame loop counter in register V0
    0x61, 0x01, // 0x0202: LD V1, 0x01     - Load step constant (1) into register V1
    0xA3, 0x00, // 0x0204: LD I, 0x0300    - Point 16-bit Index register I to sprite data table
    0x70, 0x01, // 0x0206: ADD V0, 0x01    - Increment cycle counter V0 by 1
    0x82, 0x00, // 0x0208: LD V2, V0       - Copy cycle counter V0 into V2
    0xC3, 0x03, // 0x020A: RND V3, 0x03    - Generate 2-bit random entropy in V3 for ghost AI
    0xF2, 0x1E, // 0x020C: ADD I, V2       - Offset Index register I by V2 for VRAM heatmap spread
    0xD0, 0x15, // 0x020E: DRW V0, V1, 5   - Read 5 sprite bytes at I and write to virtual VRAM
    0x64, 0x3C, // 0x0210: LD V4, 0x3C     - Load 60 (0x3C) into V4 for 60 Hz timer sync
    0xF4, 0x15, // 0x0212: LD DT, V4       - Set 60 Hz Delay Timer from V4
    0x30, 0xFF, // 0x0214: SE V0, 0xFF     - Skip next jump instruction if V0 reaches 0xFF
    0x12, 0x04, // 0x0216: JP 0x0204       - Jump back to 0x0204 to continue main VM execution loop
    0x60, 0x00, // 0x0218: LD V0, 0x00     - Reset V0 counter to 0x00 upon reaching 0xFF
    0x12, 0x04, // 0x021A: JP 0x0204       - Jump back to 0x0204
    0x00, 0xE0, // 0x021C: CLS             - Utility subroutine: clear virtual VRAM buffer
    0x00, 0xEE  // 0x021E: RET             - Return from subroutine
};

// 24-row x 64-column Pac-Man maze blueprint stored in Flash (64 chars + null terminator per row).
// Tile Legend:
//   '#' = Blue Maze Wall (COL_WALL)
//   '.' = Collectible Pac-Dot, +10 pts (COL_DOT)
//   'o' = Power Pellet / Energizer, +50 pts (COL_POWER)
//   ' ' = Open Corridor / Warp Tunnel (COL_BG)
const char MAZE_TEMPLATE[24][65] PROGMEM = {
    "################################################################",
    "#o...........##..................................##...........o#",
    "#.####.#####.##.####.######################.####.##.#####.####.#",
    "#.#  #.#   #.##.#  #.#                    #.#  #.#.##   #.#  #.#",
    "#.####.#####.##.####.######################.####.##.####.#####.#",
    "#..............................................................#",
    "#.####.##.########.##########################.########.##.####.#",
    "#......##....##....##..........##..........##....##....##......#",
    "######.#####.##.#####.########.##.########.#####.##.#####.######",
    "     #.#            #.#                  #.#            #.#     ",
    "######.#.##########.#.#   ####    ####   #.#.##########.#.######",
    "      .  #        #...#   #          #   #...#        #  .      ",
    "######.#.##########.#.#   ############   #.#.##########.#.######",
    "     #.#            #.#                  #.#            #.#     ",
    "######.#.##########.#.####################.#.##########.#.######",
    "#............##................##................##............#",
    "#.####.#####.##.##############.##.##############.##.#####.####.#",
    "#...##.......##................  ................##.......##...#",
    "###.##.##.########.##########################.########.##.##.###",
    "#......##....##....##..........##..........##....##....##......#",
    "#.##########.##.#####.########.##.########.#####.##.##########.#",
    "#o............................................................o#",
    "#.############################################################.#",
    "################################################################"
};

#endif // PACMAN_ROM_H