using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
/*
 * File: MainForm.Layout.cs
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Extracted split-screen WinForms UI builder into MainForm.Layout.cs
 *   - 12/25/2026: Added full XML documentation comments and inline comments
 * Description:
 *   Constructs the left-hand Pac-Man arcade display panel and the right-hand
 *   hardware telemetry sidebar (COM bar, registers, SRAM heatmap, buttons, and log).
 */

using System.Drawing;
using System.Windows.Forms;

namespace PacManConsole;

/// <summary>
/// Represents the <see cref="MainForm"/> class.
/// </summary>
public sealed partial class MainForm {
    /// <summary>
    /// Builds the split-screen Windows Forms layout with the Pac-Man display on the left
    /// and the hardware debugger sidebar docked to the right.
    /// </summary>
    private void BuildLayout() {
        // Left panel: Pac-Man arcade display frame and score header
        Panel leftContainer = new() { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = BgWindow };
        Panel arcadeFrame = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(5, 7, 14), Padding = new Padding(10) };

        scoreLivesLabel.Dock = DockStyle.Top;
        scoreLivesLabel.Height = 32;
        scoreLivesLabel.Font = new Font("Consolas", 12F, FontStyle.Bold);
        scoreLivesLabel.ForeColor = AccentGold;
        scoreLivesLabel.TextAlign = ContentAlignment.MiddleCenter;
        scoreLivesLabel.Text = "1UP: 00000    LIVES: 3    [ARROWS / WASD TO MOVE]";

        arcadeCanvas.Dock = DockStyle.Fill;
        arcadeCanvas.BackColor = Color.FromArgb(5, 7, 14);
        arcadeCanvas.Paint += OnPaintArcadeCanvas;

        arcadeFrame.Controls.Add(arcadeCanvas);
        arcadeFrame.Controls.Add(scoreLivesLabel);
        leftContainer.Controls.Add(arcadeFrame);

        // Right panel: 5-row vertical stack of hardware telemetry sections
        Panel rightSidebar = new() { Dock = DockStyle.Right, Width = 440, Padding = new Padding(0, 16, 16, 16), BackColor = BgWindow };
        TableLayoutPanel sidebarStack = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = BgWindow };
        sidebarStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        sidebarStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 192));
        sidebarStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 210));
        sidebarStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        sidebarStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        sidebarStack.Controls.Add(BuildConnectionBar(), 0, 0);
        sidebarStack.Controls.Add(BuildRegistersGroup(), 0, 1);
        sidebarStack.Controls.Add(BuildHeatmapGroup(), 0, 2);
        sidebarStack.Controls.Add(BuildControlsGroup(), 0, 3);
        sidebarStack.Controls.Add(BuildInstructionLogGroup(), 0, 4);

        rightSidebar.Controls.Add(sidebarStack);
        Controls.Add(leftContainer);
        Controls.Add(rightSidebar);
        Controls.Add(BuildCustomTitleBar());
    }

    /// <summary>
    /// Creates the top serial connection bar with COM port dropdown, refresh button, and connect toggle.
    /// </summary>
    /// <returns>Configured <see cref="Panel"/> containing serial port controls.</returns>

    /// <summary>Releases mouse capture so a borderless window can be dragged by its custom title bar.</summary>
    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    /// <summary>Sends a Win32 non-client caption drag message (<c>WM_NCLBUTTONDOWN</c>) to move the window.</summary>
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Builds a custom 36 px borderless title bar featuring the yellow Pac-Man emblem, window title,
    /// all four full-color arcade ghosts (Blinky, Pinky, Inky, Clyde), and window control buttons.
    /// </summary>
    /// <returns>A top-docked <see cref="Panel"/> acting as the window title bar.</returns>
    private Panel BuildCustomTitleBar() {
        Panel titleBar = new() {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.FromArgb(15, 23, 42)
        };

        titleBar.Paint += (_, e) => {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Yellow Pac-Man icon on the left
            using (SolidBrush pacBrush = new(AccentGold))
                g.FillPie(pacBrush, 12F, 7F, 22F, 22F, 35F, 290F);
            g.FillEllipse(Brushes.Black, 21F, 11F, 3.5F, 3.5F);

            // Title text
            const string title = "Pac-Man   Arduino Mega 2560";
            using Font titleFont = new("Segoe UI", 10F, FontStyle.Bold);
            SizeF textSize = g.MeasureString(title, titleFont);
            g.DrawString(title, titleFont, Brushes.White, 42F, (36F - textSize.Height) / 2F);

            // All four full-color ghosts immediately to the right of the title text
            Color[] ghostColors = {
                Color.FromArgb(239, 68, 68),   // Blinky (Red)
                Color.FromArgb(244, 114, 182), // Pinky (Pink)
                Color.FromArgb(56, 189, 248),  // Inky (Cyan)
                Color.FromArgb(251, 146, 60)   // Clyde (Orange)
            };

            const float size = 20F;
            const float gap = 6F;
            float startX = 42F + textSize.Width + 12F;
            float gy = (36F - size) / 2F;

            for (int i = 0; i < ghostColors.Length; i++) {
                float gx = startX + i * (size + gap);
                float skirtTop = gy + size * 0.80F;
                float bottom = gy + size;
                float w3 = size / 3F;

                using GraphicsPath body = new();
                body.AddArc(gx, gy, size, size, 180F, 180F);
                body.AddLine(gx + size, gy + size * 0.5F, gx + size, bottom);
                body.AddLine(gx + size, bottom, gx + size - w3 * 0.5F, skirtTop);
                body.AddLine(gx + size - w3 * 0.5F, skirtTop, gx + size - w3, bottom);
                body.AddLine(gx + size - w3, bottom, gx + size * 0.5F, skirtTop);
                body.AddLine(gx + size * 0.5F, skirtTop, gx + w3, bottom);
                body.AddLine(gx + w3, bottom, gx + w3 * 0.5F, skirtTop);
                body.AddLine(gx + w3 * 0.5F, skirtTop, gx, bottom);
                body.CloseFigure();

                using SolidBrush ghostBrush = new(ghostColors[i]);
                g.FillPath(ghostBrush, body);

                float eyeW = size * 0.25F, eyeH = size * 0.32F, eyeY = gy + size * 0.26F;
                float leftEyeX = gx + size * 0.20F, rightEyeX = gx + size * 0.55F;
                g.FillEllipse(Brushes.White, leftEyeX, eyeY, eyeW, eyeH);
                g.FillEllipse(Brushes.White, rightEyeX, eyeY, eyeW, eyeH);

                using SolidBrush pupilBrush = new(Color.FromArgb(30, 64, 175));
                g.FillEllipse(pupilBrush, leftEyeX + eyeW * 0.25F, eyeY + eyeH * 0.25F, eyeW * 0.55F, eyeH * 0.55F);
                g.FillEllipse(pupilBrush, rightEyeX + eyeW * 0.25F, eyeY + eyeH * 0.25F, eyeW * 0.55F, eyeH * 0.55F);
            }

            using Pen borderPen = new(Color.FromArgb(30, 41, 59), 1F);
            g.DrawLine(borderPen, 0, 35, titleBar.Width, 35);
        };

        titleBar.MouseDown += (_, e) => {
            if (e.Button == MouseButtons.Left) {
                ReleaseCapture();
                SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
            }
        };

        Button closeBtn = CreateTitleButton("âœ•", Color.FromArgb(220, 38, 38));
        closeBtn.Click += (_, _) => Close();

        Button maxBtn = CreateTitleButton("â–¡", Color.FromArgb(51, 65, 85));
        maxBtn.Click += (_, _) => WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;

        Button minBtn = CreateTitleButton("â€”", Color.FromArgb(51, 65, 85));
        minBtn.Click += (_, _) => WindowState = FormWindowState.Minimized;

        titleBar.Controls.Add(minBtn);
        titleBar.Controls.Add(maxBtn);
        titleBar.Controls.Add(closeBtn);
        return titleBar;
    }

    /// <summary>Creates a right-aligned caption control button (Minimize, Maximize, or Close) for the custom title bar.</summary>
    /// <param name="glyph">Button symbol text.</param>
    /// <param name="hoverColor">Hover highlight fill color.</param>
    /// <returns>A configured flat caption <see cref="Button"/>.</returns>
    private static Button CreateTitleButton(string glyph, Color hoverColor) {
        Button btn = new() {
            Text = glyph,
            Dock = DockStyle.Right,
            Width = 44,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.Transparent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = hoverColor;
        return btn;
    }

    /// <summary>
    /// Executes <see cref="BuildConnectionBar"/>.
    /// </summary>
    /// <returns>The resulting value.</returns>
    private Panel BuildConnectionBar() {
        Panel bar = new() { Dock = DockStyle.Fill, BackColor = BgPanel, Padding = new Padding(8, 6, 8, 6) };
        Label portTitle = new() {
            Text = "PORT:",
            AutoSize = false,
            Width = 48,
            Dock = DockStyle.Left,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Consolas", 9.5F, FontStyle.Bold),
            ForeColor = TextMuted
        };

        portComboBox.Width = 110;
        portComboBox.Dock = DockStyle.Left;
        portComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        portComboBox.BackColor = BgWindow;
        portComboBox.ForeColor = TextPrimary;
        portComboBox.Font = new Font("Consolas", 9.5F, FontStyle.Bold);

        Button refreshBtn = CreateActionButton("â†»", Color.FromArgb(51, 65, 85), 36);
        refreshBtn.Dock = DockStyle.Left;
        refreshBtn.Click += (_, _) => RefreshComPorts();

        connectButton.Text = "CONNECT";
        connectButton.Dock = DockStyle.Right;
        connectButton.Width = 110;
        connectButton.FlatStyle = FlatStyle.Flat;
        connectButton.FlatAppearance.BorderSize = 0;
        connectButton.BackColor = Color.FromArgb(37, 99, 235);
        connectButton.ForeColor = Color.White;
        connectButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        connectButton.Click += OnConnectClicked;

        muteButton.Text = "MUTE";
        muteButton.Dock = DockStyle.Right;
        muteButton.Width = 85;
        muteButton.FlatStyle = FlatStyle.Flat;
        muteButton.FlatAppearance.BorderSize = 0;
        muteButton.BackColor = Color.FromArgb(51, 65, 85);
        muteButton.ForeColor = Color.White;
        muteButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        muteButton.Click += (_, _) => {
            soundEngine.IsMuted = !soundEngine.IsMuted;
            muteButton.Text = soundEngine.IsMuted ? "UNMUTE" : "MUTE";
            muteButton.BackColor = soundEngine.IsMuted ? Color.FromArgb(185, 28, 28) : Color.FromArgb(51, 65, 85);
            if (!soundEngine.IsMuted && serialClient.IsConnected) soundEngine.PlayIntroJingle();
        };

        bar.Controls.Add(muteButton);
        bar.Controls.Add(connectButton);
        bar.Controls.Add(refreshBtn);
        bar.Controls.Add(portComboBox);
        bar.Controls.Add(portTitle);
        return bar;
    }

    /// <summary>
    /// Creates the CPU Registers section displaying PC, I, SP, and V0 through VF.
    /// </summary>
    /// <returns>Configured <see cref="Panel"/> displaying live CPU register labels.</returns>
    private Panel BuildRegistersGroup() {
        Panel box = CreateSectionPanel("CPU REGISTERS");
        TableLayoutPanel grid = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 7, BackColor = BgPanel };
        for(int c = 0; c < 3; c++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));

        Font mono = new("Consolas", 9.5F, FontStyle.Bold);
        pcLabel.Font = mono;
        pcLabel.ForeColor = AccentGold;
        pcLabel.Text = "PC: 0x0200";
        indexLabel.Font = mono;
        indexLabel.ForeColor = Color.FromArgb(56, 189, 248);
        indexLabel.Text = "I:  0x0300";
        spLabel.Font = mono;
        spLabel.ForeColor = Color.FromArgb(52, 211, 153);
        spLabel.Text = "SP: 0x00";

        grid.Controls.Add(pcLabel, 0, 0);
        grid.Controls.Add(indexLabel, 1, 0);
        grid.Controls.Add(spLabel, 2, 0);

        for(int i = 0; i < 16; i++) {
            Label lbl = new() { Font = mono, ForeColor = TextPrimary, Text = $"V{i:X}: 0x00", Dock = DockStyle.Fill };
            regLabels[i] = lbl;
            grid.Controls.Add(lbl, i % 3, (i / 3) + 1);
        }

        box.Controls.Add(grid);
        grid.BringToFront();
        return box;
    }

    /// <summary>
    /// Creates the 4 KB SRAM Memory Heatmap panel hosting the 16x16 activity grid canvas.
    /// </summary>
    /// <returns>Configured <see cref="Panel"/> containing <see cref="heatmapCanvas"/>.</returns>
    private Panel BuildHeatmapGroup() {
        Panel box = CreateSectionPanel("4KB SRAM MEMORY HEATMAP (0x0000 - 0x0FFF)");
        heatmapCanvas.Dock = DockStyle.Fill;
        heatmapCanvas.BackColor = Color.FromArgb(10, 15, 28);
        heatmapCanvas.Paint += OnPaintHeatmapCanvas;
        box.Controls.Add(heatmapCanvas);
        heatmapCanvas.BringToFront();
        return box;
    }

    /// <summary>
    /// Creates the RUN, STEP, PAUSE, and RESET debugger buttons and the serial status banner.
    /// </summary>
    /// <returns>Configured <see cref="Panel"/> containing execution controls and connection status.</returns>
    private Panel BuildControlsGroup() {
        Panel container = new() { Dock = DockStyle.Fill, BackColor = BgWindow, Padding = new Padding(0, 4, 0, 4) };
        TableLayoutPanel btnRow = new() { Dock = DockStyle.Top, Height = 38, ColumnCount = 4, RowCount = 1 };
        for(int i = 0; i < 4; i++)
            btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        Button runBtn = CreateActionButton("â–¶ RUN", Color.FromArgb(5, 150, 105), 90);
        Button stepBtn = CreateActionButton("â­ STEP", Color.FromArgb(37, 99, 235), 90);
        Button pauseBtn = CreateActionButton("â¸ PAUSE", Color.FromArgb(217, 119, 6), 90);
        Button resetBtn = CreateActionButton("â†» RESET", Color.FromArgb(220, 38, 38), 90);

        runBtn.Click += (_, _) => serialClient.SendControl(CmdRun, activeKeyMask);
        stepBtn.Click += (_, _) => serialClient.SendControl(CmdStep, activeKeyMask);
        pauseBtn.Click += (_, _) => serialClient.SendControl(CmdPause, activeKeyMask);
        resetBtn.Click += (_, _) => {
            instructionLog.Items.Clear();
            lastLoggedAddr = 0xFFFF;
            serialClient.SendControl(CmdReset, activeKeyMask);
        };

        btnRow.Controls.Add(runBtn, 0, 0);
        btnRow.Controls.Add(stepBtn, 1, 0);
        btnRow.Controls.Add(pauseBtn, 2, 0);
        btnRow.Controls.Add(resetBtn, 3, 0);

        statusBanner.Dock = DockStyle.Bottom;
        statusBanner.Height = 28;
        statusBanner.BackColor = Color.FromArgb(30, 41, 59);
        statusBanner.ForeColor = TextMuted;
        statusBanner.Font = new Font("Consolas", 9F, FontStyle.Bold);
        statusBanner.TextAlign = ContentAlignment.MiddleCenter;
        statusBanner.Text = "MEGA 2560: DISCONNECTED";

        container.Controls.Add(btnRow);
        container.Controls.Add(statusBanner);
        return container;
    }

    /// <summary>
    /// Creates the scrolling Serial Instruction Log section for disassembled VM opcodes.
    /// </summary>
    /// <returns>Configured <see cref="Panel"/> hosting <see cref="instructionLog"/>.</returns>
    private Panel BuildInstructionLogGroup() {
        Panel box = CreateSectionPanel("SERIAL INSTRUCTION LOG");
        instructionLog.Dock = DockStyle.Fill;
        instructionLog.BackColor = Color.FromArgb(10, 15, 28);
        instructionLog.ForeColor = Color.FromArgb(125, 211, 252);
        instructionLog.BorderStyle = BorderStyle.None;
        instructionLog.Font = new Font("Consolas", 9F, FontStyle.Regular);
        box.Controls.Add(instructionLog);
        instructionLog.BringToFront();
        return box;
    }

    /// <summary>
    /// Helper factory that creates a dark-mode section container with a styled uppercase header label.
    /// </summary>
    /// <param name="title">Header caption displayed at the top of the section panel.</param>
    /// <returns>A styled <see cref="Panel"/> ready for child controls.</returns>
    private static Panel CreateSectionPanel(string title) {
        Panel panel = new() { Dock = DockStyle.Fill, BackColor = BgPanel, Padding = new Padding(10, 6, 10, 8), Margin = new Padding(0, 6, 0, 0) };
        Label header = new() { Text = title, Dock = DockStyle.Top, Height = 22, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = TextMuted };
        panel.Controls.Add(header);
        return panel;
    }
    /// 
    /// Helper factory that creates a flat-styled action button for the debugger toolbar.
    /// 
    /// Button label text.
    /// Background fill color of the button.
    /// Default button width in pixels.
    /// A configured flat  instance.
    private static Button CreateActionButton(string text, Color bgColor, int width) {
        return new Button {
            Text = text,
            Dock = DockStyle.Fill,
            Width = width,
            Margin = new Padding(3),
            FlatStyle = FlatStyle.Flat,
            BackColor = bgColor,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            FlatAppearance = { BorderSize = 0 }
        };
    }
}
