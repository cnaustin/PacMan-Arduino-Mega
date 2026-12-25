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
    }

    /// <summary>
    /// Creates the top serial connection bar with COM port dropdown, refresh button, and connect toggle.
    /// </summary>
    /// <returns>Configured <see cref="Panel"/> containing serial port controls.</returns>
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

        Button refreshBtn = CreateActionButton("↻", Color.FromArgb(51, 65, 85), 36);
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

        Button runBtn = CreateActionButton("▶ RUN", Color.FromArgb(5, 150, 105), 90);
        Button stepBtn = CreateActionButton("⏭ STEP", Color.FromArgb(37, 99, 235), 90);
        Button pauseBtn = CreateActionButton("⏸ PAUSE", Color.FromArgb(217, 119, 6), 90);
        Button resetBtn = CreateActionButton("↻ RESET", Color.FromArgb(220, 38, 38), 90);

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
