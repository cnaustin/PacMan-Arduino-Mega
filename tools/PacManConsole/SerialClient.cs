﻿/*
 * File: SerialClient.cs
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Implemented 500,000 bps USB serial framing, XOR verification, and opcode disassembler
 *   - 12/25/2026: Added full XML documentation comments across all types, properties, and methods
 * Description:
 *   Handles serial communication with the Arduino Mega 2560, parses 1,060-byte
 *   TelemetryPackets, transmits 5-byte ControlPackets, and decodes 16-bit opcodes.
 */

using System.IO.Ports;

namespace PacManConsole;

/// <summary>
/// Represents an immutable telemetry and video snapshot parsed from a validated
/// 1,060-byte Arduino Mega <c>TelemetryPacket</c>.
/// </summary>
public sealed class TelemetrySnapshot {
    /// <summary>Gets the current virtual machine execution state (Running, Paused, or GameOver).</summary>
    public byte VmState { get; init; }

    /// <summary>Gets the status flags bitfield (Bit 0: sound buzzer active, Bit 1: frame dirty).</summary>
    public byte Flags { get; init; }

    /// <summary>Gets the 16-bit virtual Program Counter (<c>PC</c>).</summary>
    public ushort Pc { get; init; }

    /// <summary>Gets the 16-bit virtual Index Register (<c>I</c>).</summary>
    public ushort IndexReg { get; init; }

    /// <summary>Gets the 8-bit virtual call Stack Pointer (<c>SP</c>).</summary>
    public byte Sp { get; init; }

    /// <summary>Gets the 60 Hz Delay Timer value.</summary>
    public byte DelayTimer { get; init; }

    /// <summary>Gets the 60 Hz Sound Timer value.</summary>
    public byte SoundTimer { get; init; }

    /// <summary>Gets the 16 general-purpose 8-bit virtual CPU registers (<c>V0</c> through <c>VF</c>).</summary>
    public byte[] Registers { get; init; } = new byte[16];

    /// <summary>Gets the most recently executed 16-bit virtual opcode.</summary>
    public ushort LastOpcode { get; init; }

    /// <summary>Gets the virtual SRAM address where <see cref="LastOpcode"/> was fetched.</summary>
    public ushort LastAddr { get; init; }

    /// <summary>Gets the packed 768-byte (64x24, 4-bit color) arcade framebuffer.</summary>
    public byte[] Framebuffer { get; init; } = new byte[768];

    /// <summary>Gets the 256-cell read/write activity heatmap covering the 4 KB virtual SRAM.</summary>
    public byte[] SramHeatmap { get; init; } = new byte[256];

    /// <summary>Gets the current Pac-Man game score.</summary>
    public ushort Score { get; init; }

    /// <summary>Gets the remaining number of Pac-Man lives.</summary>
    public byte Lives { get; init; }
}

/// <summary>
/// Manages the 500,000 bps USB serial connection to the Arduino Mega 2560, frames incoming
/// 1,060-byte telemetry packets, sends 5-byte control packets, and disassembles opcodes.
/// </summary>
public sealed class SerialClient : IDisposable {
    /// <summary>USB CDC serial baud rate matching the Arduino Mega firmware.</summary>
    public const int BaudRate = 500000;

    /// <summary>Fixed byte length of an incoming Mega-to-Host telemetry packet.</summary>
    public const int TelemetryPacketSize = 1060;

    /// <summary>Fixed byte length of an outgoing Host-to-Mega control packet.</summary>
    public const int ControlPacketSize = 5;

    private SerialPort? port;
    private readonly List<byte> rxBuffer = new(4096);
    private readonly object syncLock = new();

    /// <summary>Raised when a valid 1,060-byte telemetry packet is received and verified.</summary>
    public event Action<TelemetrySnapshot>? PacketReceived;

    /// <summary>Raised when the serial port connection status or error message changes.</summary>
    public event Action<string, bool>? StatusChanged;

    /// <summary>Gets a value indicating whether the serial port is currently open.</summary>
    public bool IsConnected => port != null && port.IsOpen;

    /// <summary>
    /// Enumerates and sorts all available Windows serial COM port names.
    /// </summary>
    /// <returns>An alphabetically sorted array of COM port names (e.g., <c>COM3</c>, <c>COM4</c>).</returns>
    public static string[] GetAvailablePorts() {
        string[] ports = SerialPort.GetPortNames();
        Array.Sort(ports);
        return ports;
    }

    /// <summary>
    /// Opens the specified COM port at 500,000 bps (8-N-1) and begins listening for telemetry packets.
    /// </summary>
    /// <param name="portName">Windows COM port identifier (e.g., <c>COM3</c>).</param>
    public void Connect(string portName) {
        Disconnect();

        try {
            port = new SerialPort(portName, BaudRate, Parity.None, 8, StopBits.One) { Handshake = Handshake.None,
                ReadTimeout = 50,
                WriteTimeout = 50,
                DtrEnable = true,
                RtsEnable = true
            };
            port.DataReceived += OnDataReceived;
            port.Open();

            lock(syncLock)
                rxBuffer.Clear();

            StatusChanged?.Invoke($"MEGA 2560: CONNECTED ({portName} @ {BaudRate} bps)", true);
        }
        catch(Exception ex) {
            StatusChanged?.Invoke($"CONNECTION FAILED: {ex.Message}", false);
            Disconnect();
        }
    }

    /// <summary>
    /// Closes and disposes the active serial port connection cleanly.
    /// </summary>
    public void Disconnect() {
        if(port == null)
            return;

        try {
            port.DataReceived -= OnDataReceived;
            if(port.IsOpen)
                port.Close();
            port.Dispose();
        }
        catch {
            // Ignore disposal exceptions if the USB cable was unplugged
        }
        finally {
            port = null;
            StatusChanged?.Invoke("MEGA 2560: DISCONNECTED", false);
        }
    }

    /// <summary>
    /// Builds and transmits a 5-byte <c>ControlPacket</c> ("PM" + command + keyMask + XOR checksum) to the Mega.
    /// </summary>
    /// <param name="command">Debugger command byte (<c>0x00</c>–<c>0x04</c>).</param>
    /// <param name="keyMask">Active directional and action key bitmask.</param>
    public void SendControl(byte command, byte keyMask) {
        if(port == null || !port.IsOpen)
            return;

        byte[] packet = new byte[ControlPacketSize];
        packet[0] = 0x50; // 'P'
        packet[1] = 0x4D; // 'M'
        packet[2] = command;
        packet[3] = keyMask;
        packet[4] = (byte)(packet[0] ^ packet[1] ^ packet[2] ^ packet[3]);

        try {
            port.Write(packet, 0, packet.Length);
        }
        catch {
            Disconnect();
        }
    }

    /// <summary>
    /// Reads incoming bytes from the serial port into <see cref="rxBuffer"/> and extracts framed packets.
    /// </summary>
    /// <param name="sender">The <see cref="SerialPort"/> raising the event.</param>
    /// <param name="e">Serial data received event arguments.</param>
    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e) {
        if(port == null || !port.IsOpen)
            return;

        try {
            int available = port.BytesToRead;
            if(available <= 0)
                return;

            byte[] chunk = new byte[available];
            int bytesRead = port.Read(chunk, 0, available);

            lock(syncLock) {
                for(int i = 0; i < bytesRead; i++)
                    rxBuffer.Add(chunk[i]);

                ProcessRxBuffer();
            }
        }
        catch {
            // Ignore transient read errors during disconnect
        }
    }

    /// <summary>
    /// Synchronizes on the 2-byte "MV" (0x4D, 0x56) magic header, validates the XOR checksum,
    /// and dispatches parsed <see cref="TelemetrySnapshot"/> frames.
    /// </summary>
    private void ProcessRxBuffer() {
        while(rxBuffer.Count >= TelemetryPacketSize) {
            if(rxBuffer[0] != 0x4D || rxBuffer[1] != 0x56) {
                rxBuffer.RemoveAt(0);
                continue;
            }

            byte xorSum = 0;
            for(int i = 0; i < TelemetryPacketSize - 1; i++)
                xorSum ^= rxBuffer[i];

            if(xorSum != rxBuffer[TelemetryPacketSize - 1]) {
                rxBuffer.RemoveAt(0);
                continue;
            }

            byte[] raw = rxBuffer.GetRange(0, TelemetryPacketSize).ToArray();
            rxBuffer.RemoveRange(0, TelemetryPacketSize);

            TelemetrySnapshot snapshot = ParseSnapshot(raw);
            PacketReceived?.Invoke(snapshot);
        }
    }

    /// <summary>
    /// Unpacks a validated 1,060-byte raw packet array into a <see cref="TelemetrySnapshot"/> instance.
    /// </summary>
    /// <param name="raw">1,060-byte packet buffer matching <c>docs/serial_protocol.md</c>.</param>
    /// <returns>A populated <see cref="TelemetrySnapshot"/>.</returns>
    private static TelemetrySnapshot ParseSnapshot(byte[] raw) {
        byte[] regs = new byte[16];
        Array.Copy(raw, 12, regs, 0, 16);

        byte[] fb = new byte[768];
        Array.Copy(raw, 32, fb, 0, 768);

        byte[] heat = new byte[256];
        Array.Copy(raw, 800, heat, 0, 256);

        return new TelemetrySnapshot {
            VmState = raw[2],
            Flags = raw[3],
            Pc = BitConverter.ToUInt16(raw, 4),
            IndexReg = BitConverter.ToUInt16(raw, 6),
            Sp = raw[8],
            DelayTimer = raw[9],
            SoundTimer = raw[10],
            Registers = regs,
            LastOpcode = BitConverter.ToUInt16(raw, 28),
            LastAddr = BitConverter.ToUInt16(raw, 30),
            Framebuffer = fb,
            SramHeatmap = heat,
            Score = BitConverter.ToUInt16(raw, 1056),
            Lives = raw[1058]
        };
    }

    /// <summary>
    /// Decodes a 16-bit MegaVM opcode into a human-readable assembly instruction string.
    /// </summary>
    /// <param name="opcode">16-bit virtual machine instruction word.</param>
    /// Formatted assembly mnemonic (e.g., LD V0, 0x00 or DRW V0, V1, 5).
    public static string DisassembleOpcode(ushort opcode) {
        ushort nnn = (ushort)(opcode & 0x0FFF);
        byte nn = (byte)(opcode & 0x00FF);
        byte n = (byte)(opcode & 0x000F);
        byte x = (byte)((opcode >> 8) & 0x0F);
        byte y = (byte)((opcode >> 4) & 0x0F);
        return (opcode & 0xF000) switch {
            0x0000 when opcode == 0x00E0 => "CLS",
            0x0000 when opcode == 0x00EE => "RET",
            0x1000 => $"JP 0x{nnn:X3}",
            0x2000 => $"CALL 0x{nnn:X3}",
            0x3000 => $"SE V{x:X}, 0x{nn:X2}",
            0x4000 => $"SNE V{x:X}, 0x{nn:X2}",
            0x6000 => $"LD V{x:X}, 0x{nn:X2}",
            0x7000 => $"ADD V{x:X}, 0x{nn:X2}",
            0x8000 when n == 0x0 => $"LD V{x:X}, V{y:X}",
            0x8000 when n == 0x4 => $"ADD V{x:X}, V{y:X}",
            0xA000 => $"LD I, 0x{nnn:X3}",
            0xC000 => $"RND V{x:X}, 0x{nn:X2}",
            0xD000 => $"DRW V{x:X}, V{y:X}, {n}",
            0xF000 when nn == 0x15 => $"LD DT, V{x:X}",
            0xF000 when nn == 0x18 => $"LD ST, V{x:X}",
            0xF000 when nn == 0x1E => $"ADD I, V{x:X}",
            _ => $"DATA 0x{opcode:X4}"
        };
    }

    /// 
    /// Releases the underlying  resource when the application closes.
    /// 
    public void Dispose() {
        Disconnect();
    }
}