/*
 * File: MainForm.cs
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Split MainForm into MainForm.cs, MainForm.Layout.cs, and MainForm.Rendering.cs
 *   - 12/25/2026: Fixed ProcessCmdKey arrow-key steering, cleared sticky directional bits, and throttled UI redraws
 * Description:
 *   Core form class handling low-latency serial telemetry updates, COM port connection toggling,
 *   keyboard input forwarding, and debugger control commands.
 */

using System.Drawing;
using System.Windows.Forms;

namespace PacManConsole;

/// <summary>
/// Main split-screen Windows Forms console displaying Pac-Man on the left and
/// live Arduino Mega 2560 hardware telemetry on the right.
/// </summary>
public sealed partial class MainForm : Form {
    private const byte CmdNop = 0x00;
    private const byte CmdRun = 0x01;
    private const byte CmdPause = 0x02;
    private const byte CmdStep = 0x03;
    private const byte CmdReset = 0x04;

    private const byte KeyMaskUp = 0x01;
    private const byte KeyMaskDown = 0x02;
    private const byte KeyMaskLeft = 0x04;
    private const byte KeyMaskRight = 0x08;
    private const byte KeyMaskStart = 0x10;

    private static readonly Color BgWindow = Color.FromArgb(15, 23, 42);
    private static readonly Color BgPanel = Color.FromArgb(24, 33, 52);
    private static readonly Color TextPrimary = Color.FromArgb(248, 250, 252);
    private static readonly Color TextMuted = Color.FromArgb(148, 163, 184);
    private static readonly Color AccentGold = Color.FromArgb(250, 204, 21);

    private readonly SerialClient serialClient = new();
        private readonly PacManSoundEngine soundEngine = new();
    private TelemetrySnapshot? latestSnapshot;
    private byte activeKeyMask;
    private ushort lastLoggedAddr = 0xFFFF;
    private int uiUpdatePending;

    private readonly DoubleBufferedPanel arcadeCanvas = new();
    private readonly DoubleBufferedPanel heatmapCanvas = new();
    private readonly ComboBox portComboBox = new();
    private readonly Button connectButton = new();
        private readonly Button muteButton = new();
    private readonly Label statusBanner = new();
    private readonly Label scoreLivesLabel = new();
    private readonly Label pcLabel = new();
    private readonly Label indexLabel = new();
    private readonly Label spLabel = new();
    private readonly Label[] regLabels = new Label[16];
    private readonly ListBox instructionLog = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="MainForm"/> class.
    /// </summary>
    public MainForm() {
        Text = "Pac-Man   Arduino Mega 2560";
        FormBorderStyle = FormBorderStyle.None;
        Padding = new Padding(1);
        Icon = CreatePacManIcon();
        Size = new Size(1240, 740);
        MinimumSize = new Size(1060, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgWindow;
        ForeColor = TextPrimary;
        KeyPreview = true;

        BuildLayout();
        WireEvents();
        RefreshComPorts();
    }

    /// <summary>
    /// Generates a 32x32 transparent Pac-Man <see cref="Icon"/> for the window title bar and Windows taskbar.
    /// </summary>
    /// <returns>An <see cref="Icon"/> depicting the classic yellow Pac-Man with an open mouth and dark eye.</returns>
    private static Icon CreatePacManIcon() {
        using Bitmap bmp = new(32, 32);
        using Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using SolidBrush bodyBrush = new(Color.FromArgb(250, 204, 21));
        g.FillPie(bodyBrush, 2, 2, 28, 28, 35F, 290F);
        g.FillEllipse(Brushes.Black, 14, 7, 4, 4);

        return Icon.FromHandle(bmp.GetHicon());
    }

    /// <summary>
    /// Executes <see cref="WireEvents"/>.
    /// </summary>
    private void WireEvents() {
        serialClient.PacketReceived += OnTelemetryReceived;
        serialClient.StatusChanged += OnSerialStatusChanged;
        base.KeyDown += OnConsoleKeyDown;
        base.KeyUp += OnConsoleKeyUp;
        FormClosing += (_, _) => { soundEngine.Dispose(); serialClient.Dispose(); };
    }

    /// <summary>
    /// Executes <see cref="RefreshComPorts"/>.
    /// </summary>
    private void RefreshComPorts() {
        string[] ports = SerialClient.GetAvailablePorts();
        portComboBox.Items.Clear();
        portComboBox.Items.AddRange(ports);
        int com3Idx = Array.IndexOf(ports, "COM3"); if (com3Idx >= 0) portComboBox.SelectedIndex = com3Idx; else if (ports.Length > 0) portComboBox.SelectedItem = "COM3"; if (portComboBox.SelectedIndex < 0) portComboBox.SelectedIndex = ports.Length - 1;
    }

    /// <summary>
    /// Executes <see cref="OnConnectClicked"/>.
    /// </summary>
    /// <param name="sender">The sender parameter.</param>
    /// <param name="e">The e parameter.</param>
    private void OnConnectClicked(object? sender, EventArgs e) {
        if (serialClient.IsConnected) {
            soundEngine.StopAll();
                serialClient.Disconnect();
            connectButton.Text = "CONNECT";
            connectButton.BackColor = Color.FromArgb(37, 99, 235);
            return;
        }

        if (portComboBox.SelectedItem is string selectedPort) {
            serialClient.Connect(selectedPort);
            if (serialClient.IsConnected) {
                connectButton.Text = "DISCONNECT";
                connectButton.BackColor = Color.FromArgb(185, 28, 28);
                serialClient.SendControl(CmdRun, activeKeyMask);
                soundEngine.PlayIntroJingle();
            }
        }
    }

    /// <summary>
    /// Executes <see cref="OnSerialStatusChanged"/>.
    /// </summary>
    /// <param name="message">The message parameter.</param>
    /// <param name="connected">The connected parameter.</param>
    private void OnSerialStatusChanged(string message, bool connected) {
        if (InvokeRequired) {
            BeginInvoke(() => OnSerialStatusChanged(message, connected));
            return;
        }
        statusBanner.Text = message;
        statusBanner.BackColor = connected ? Color.FromArgb(6, 78, 59) : Color.FromArgb(30, 41, 59);
        statusBanner.ForeColor = connected ? Color.FromArgb(110, 231, 183) : TextMuted;
    }

    /// <summary>
    /// Coalesces incoming telemetry packets so the UI thread always renders the newest frame without queue lag.
    /// </summary>
    private void OnTelemetryReceived(TelemetrySnapshot snapshot) {
        Volatile.Write(ref latestSnapshot, snapshot);
        if (Interlocked.Exchange(ref uiUpdatePending, 1) == 0)
            BeginInvoke(RenderLatestSnapshot);
    }

    /// <summary>
    /// Executes <see cref="RenderLatestSnapshot"/>.
    /// </summary>
    private void RenderLatestSnapshot() {
        Interlocked.Exchange(ref uiUpdatePending, 0);
        TelemetrySnapshot? snapshot = Volatile.Read(ref latestSnapshot);
        if (snapshot == null)
            return;

        soundEngine.ProcessTelemetry(snapshot.VmState, snapshot.Score, snapshot.Lives, snapshot.Flags);
            scoreLivesLabel.Text = $"1UP: {snapshot.Score:D5}    LIVES: {snapshot.Lives}    [ARROWS / WASD TO MOVE]";
        pcLabel.Text = $"PC: 0x{snapshot.Pc:X4}";
        indexLabel.Text = $"I:  0x{snapshot.IndexReg:X4}";
        spLabel.Text = $"SP: 0x{snapshot.Sp:X2}";

        for (int i = 0; i < 16; i++)
            regLabels[i].Text = $"V{i:X}: 0x{snapshot.Registers[i]:X2}";

        if (snapshot.LastOpcode != 0 && snapshot.LastAddr != lastLoggedAddr) {
            lastLoggedAddr = snapshot.LastAddr;
            string mnemonic = SerialClient.DisassembleOpcode(snapshot.LastOpcode);
            instructionLog.Items.Add($"0x{snapshot.LastAddr:X4}: {snapshot.LastOpcode:X4} - {mnemonic}");
            if (instructionLog.Items.Count > 80)
                instructionLog.Items.RemoveAt(0);
            instructionLog.TopIndex = instructionLog.Items.Count - 1;
        }

        if (activeKeyMask != 0) serialClient.SendControl(CmdNop, activeKeyMask); arcadeCanvas.Invalidate();
        heatmapCanvas.Invalidate();
    }

    /// <summary>
    /// Intercepts Arrow Keys before WinForms button focus navigation so Pac-Man steers immediately.
    /// </summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        Keys key = keyData & Keys.KeyCode;
        if (key is Keys.Up or Keys.Down or Keys.Left or Keys.Right) {
            ApplyDirectionKey(key);
            return true;
        }
        if (key is Keys.Enter or Keys.Space) {
            activeKeyMask &= unchecked((byte)~KeyMaskStart);
            var snap = Volatile.Read(ref latestSnapshot);
            if (snap != null && (snap.Lives == 0 || snap.VmState == 0x03)) {
                instructionLog.Items.Clear();
                lastLoggedAddr = 0xFFFF;
                serialClient.SendControl(CmdReset, activeKeyMask);
            }
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// Executes <see cref="ApplyDirectionKey"/>.
    /// </summary>
    /// <param name="key">The key parameter.</param>
    private void ApplyDirectionKey(Keys key) {
        byte dirBit = key switch {
            Keys.Up or Keys.W => KeyMaskUp,
            Keys.Down or Keys.S => KeyMaskDown,
            Keys.Left or Keys.A => KeyMaskLeft,
            Keys.Right or Keys.D => KeyMaskRight,
            _ => 0
        };

        if (dirBit == 0)
            return;

        // Replace any previous directional bit so Pac-Man turns cleanly on the very next tile
        byte updated = (byte)((activeKeyMask & KeyMaskStart) | dirBit);
        if (updated != activeKeyMask) {
            activeKeyMask = updated;
            serialClient.SendControl(CmdNop, activeKeyMask);
        }
    }

    /// <summary>
    /// Executes <see cref="OnConsoleKeyDown"/>.
    /// </summary>
    /// <param name="sender">The sender parameter.</param>
    /// <param name="e">The e parameter.</param>
    private void OnConsoleKeyDown(object? sender, KeyEventArgs e) {
        if (e.KeyCode is Keys.W or Keys.S or Keys.A or Keys.D) {
            ApplyDirectionKey(e.KeyCode);
            e.Handled = true;
            return;
        }

        if (e.KeyCode is Keys.Enter or Keys.Space) {
            activeKeyMask |= KeyMaskStart;
            serialClient.SendControl(CmdNop, activeKeyMask);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Executes <see cref="OnConsoleKeyUp"/>.
    /// </summary>
    /// <param name="sender">The sender parameter.</param>
    /// <param name="e">The e parameter.</param>
    private void OnConsoleKeyUp(object? sender, KeyEventArgs e) {
        if (e.KeyCode is Keys.Enter or Keys.Space) {
            activeKeyMask &= unchecked((byte)~KeyMaskStart);
            serialClient.SendControl(CmdNop, activeKeyMask);
        }
    }
}

/// <summary>
/// Represents the <see cref="DoubleBufferedPanel"/> class.
/// </summary>
internal sealed class DoubleBufferedPanel : Panel {
    public DoubleBufferedPanel() {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}
