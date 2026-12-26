/*
 * File: MegaPacMan.ino
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Initial 500,000 bps serial bridge, RX parser, and telemetry loop
 *   - 12/25/2026: Tuned frame interval to 33,333 us (30 FPS) to prevent USB CDC buffer backlog
 *   - 12/25/2026: Added chunked 64-byte TX with mid-frame RX polling for instant arrow-key response
 * Description:
 *   Main Arduino Mega 2560 sketch. Synchronizes on 5-byte ControlPackets from the
 *   .NET 11 PacManConsole over USB serial, executes RUN/PAUSE/STEP/RESET commands on
 *   MegaPacManVM, and streams 1,060-byte TelemetryPackets back to Windows at 30 FPS.
 */
#include "megavm.h"

constexpr uint32_t SERIAL_BAUD_RATE  = 500000;  // Set up a USB connection at 500,000 bps
constexpr uint32_t FRAME_INTERVAL_US = 28500;   // 1,000,000 / 28,500 = 35.09 FPS

// Global virtual machine instance and serial packet buffers
MegaPacManVM    vm;                                 // Hardware-hosted MegaVM & Pac-Man engine
TelemetryPacket txPacket;                           // Outgoing 1,060-byte binary frame + register snapshot
uint8_t         rxBuffer[sizeof(ControlPacket)];    // 5-byte staging buffer for incoming PC commands
uint8_t         rxIndex         = 0;                // Current write index inside rxBuffer (0..4)
uint8_t         currentState    = VM_STATE_RUNNING; // Active VM execution state (Running / Paused)
uint8_t         activeKeyMask   = 0;                // Latest keyboard directional bitmask from PC
uint32_t        lastFrameMicros = 0;                // Timestamp (in microseconds) of last transmitted frame

// Forward declaration so sendTelemetryFrame() can drain RX bytes between TX chunks
void pollSerialCommands();

// Builds and transmits the 1,060-byte TelemetryPacket in 64-byte chunks while polling RX keys
void sendTelemetryFrame() {
    vm.buildTelemetryPacket(txPacket, currentState);
    const uint8_t* ptr = reinterpret_cast<const uint8_t*>(&txPacket);
    uint16_t remaining = sizeof(TelemetryPacket);

    while (remaining > 0) {
        uint8_t chunk = (remaining > 64) ? 64 : (uint8_t)remaining;
        Serial.write(ptr, chunk);
        ptr += chunk;
        remaining -= chunk;
        pollSerialCommands(); // Keep reading incoming arrow keys mid-frame
    }
}

// Validates the XOR checksum of a received 5-byte ControlPacket and executes its command
void processControlPacket(const ControlPacket& pkt) {
    // Verify XOR checksum across bytes 0..3 ('P' ^ 'M' ^ command ^ keyMask)
    uint8_t expectedXor = pkt.magic[0] ^ pkt.magic[1] ^ pkt.command ^ pkt.keyMask;
    if (pkt.checksum != expectedXor) 
        return; // Drop corrupted packet silently

    // Store latest directional input mask from the Windows keyboard
    activeKeyMask = pkt.keyMask;

    // Handle debugger execution controls (RUN, PAUSE, STEP, RESET)
    switch (pkt.command) {
        case CMD_RUN:
            // Resume continuous 30 FPS execution
            currentState = VM_STATE_RUNNING;
            break;
        case CMD_PAUSE:
            // Halt execution and immediately send a frozen register/SRAM snapshot
            currentState = VM_STATE_PAUSED;
            sendTelemetryFrame();
            break;
        case CMD_STEP:
            // Execute exactly one virtual opcode on physical silicon, then stay paused
            currentState = VM_STATE_PAUSED;
            vm.decayHeatmap();
            vm.stepInstruction();
            sendTelemetryFrame();
            break;
        case CMD_RESET:
            // Reload ROM from PROGMEM, clear SRAM/registers, and resume running
            vm.reset();
            currentState = VM_STATE_RUNNING;
            sendTelemetryFrame();
            break;
        case CMD_NOP:
        default:
            // Input-only update; keep existing RUN or PAUSE state
            break;
    }
}

// Non-blocking byte-by-byte RX parser synchronized on the 2-byte "PM" (0x50, 0x4D) header
void pollSerialCommands() {
    while (Serial.available() > 0) {
        uint8_t incoming = (uint8_t)Serial.read();

        if (rxIndex == 0) {
            // Wait for first magic byte 'P' (0x50)
            if (incoming == 0x50) 
                rxBuffer[rxIndex++] = incoming;
        } 
        else if (rxIndex == 1) {
            // Verify second magic byte 'M' (0x4D); resync if mismatched
            if (incoming == 0x4D) 
                rxBuffer[rxIndex++] = incoming;
            else 
                rxIndex = (incoming == 0x50) ? 1 : 0;
        } 
        else {
            // Collect remaining payload and checksum bytes until full 5-byte packet arrives
            rxBuffer[rxIndex++] = incoming;
            if (rxIndex == sizeof(ControlPacket)) {
                ControlPacket pkt;
                memcpy(&pkt, rxBuffer, sizeof(ControlPacket));
                processControlPacket(pkt);
                rxIndex = 0; // Reset parser for next incoming packet
            }
        }
    }
}

// Runs once when the Arduino Mega 2560 powers on or resets
void setup() {
    // Configure onboard Pin 13 LED as a visual frame heartbeat indicator
    pinMode(LED_BUILTIN, OUTPUT);
    digitalWrite(LED_BUILTIN, LOW);

    // Seed pseudo-random number generator from floating analog pin A0 for ghost AI variety
    randomSeed(analogRead(A0));

    // Initialize high-speed 500,000 bps USB serial connection
    Serial.begin(SERIAL_BAUD_RATE);
    while (!Serial) 
        ; // Wait for USB serial port enumeration

    // Initialize virtual machine state and record starting frame timestamp
    vm.reset();
    lastFrameMicros = micros();
}

// Main superloop: polls incoming host commands and streams 30 FPS telemetry packets
void loop() {
    // Process any incoming keyboard or debugger control packets immediately
    pollSerialCommands();

    // When in RUN mode, step the arcade VM and stream a telemetry frame every 33.33 ms
    uint32_t now = micros();
    if (currentState == VM_STATE_RUNNING && (now - lastFrameMicros) >= FRAME_INTERVAL_US) {
        lastFrameMicros = now;

        // Toggle onboard LED as a live visual heartbeat during active streaming
        digitalWrite(LED_BUILTIN, !digitalRead(LED_BUILTIN));

        // Advance game simulation by 1 frame; enter GAMEOVER if lives hit 0
        vm.updateFrame(activeKeyMask);
        sendTelemetryFrame();
        if (txPacket.lives == 0) {
            currentState = VM_STATE_GAMEOVER;
            sendTelemetryFrame();
        }
    }
    else if (currentState == VM_STATE_GAMEOVER && (activeKeyMask & KEY_START)) {
        // Press Enter or Space in PacManConsole to start a new game after Game Over
        vm.reset();
        currentState = VM_STATE_RUNNING;
        sendTelemetryFrame();
    }
}