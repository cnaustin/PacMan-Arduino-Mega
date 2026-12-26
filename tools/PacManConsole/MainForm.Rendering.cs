/*
 * File: MainForm.Rendering.cs
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Implemented GDI+ 64x24 color Pac-Man renderer and 16x16 SRAM heatmap renderer
 *   - 12/25/2026: Added full XML documentation comments and inline comments
 * Description:
 *   Partial class for MainForm handling custom vector/pixel rendering of the
 *   Pac-Man playfield (walls, dots, Pac-Man wedge, ghosts) and the 4 KB SRAM heat grid.
 */

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PacManConsole;

/// <summary>
/// Represents the <see cref="MainForm"/> class.
/// </summary>
public sealed partial class MainForm {
    // 4-bit color palette matching Section 3 of docs/serial_protocol.md
    private int lastPacX = -1, lastPacY = -1;
    private float pacMouthStartAngle = 35F;
    private bool pacMouthOpen = true;

    private static readonly Color[] ArcadePalette = [
        Color.FromArgb(5, 7, 14),      // 0x0: Maze Background
        Color.FromArgb(30, 64, 175),   // 0x1: Maze Wall
        Color.FromArgb(250, 204, 21),  // 0x2: Pac-Man Yellow
        Color.FromArgb(253, 230, 138), // 0x3: Pac-Dot
        Color.FromArgb(255, 255, 255), // 0x4: Power Pellet
        Color.FromArgb(239, 68, 68),   // 0x5: Blinky (Red Ghost)
        Color.FromArgb(244, 114, 182), // 0x6: Pinky (Pink Ghost)
        Color.FromArgb(56, 189, 248),  // 0x7: Inky (Cyan Ghost)
        Color.FromArgb(251, 146, 60),  // 0x8: Clyde (Orange Ghost)
        Color.FromArgb(37, 99, 235),   // 0x9: Frightened Ghost (Blue)
        Color.FromArgb(16, 185, 129)   // 0xA: Bonus Fruit
    ];

    /// <summary>
    /// Renders the 64x24 Pac-Man playfield onto <see cref="arcadeCanvas"/> from the
    /// packed 768-byte framebuffer received in the latest telemetry packet.
    /// </summary>
    /// <param name="sender">The canvas panel raising the paint event.</param>
    /// <param name="e">Paint event arguments providing the GDI+ <see cref="Graphics"/> surface.</param>
    private void OnPaintArcadeCanvas(object? sender, PaintEventArgs e) {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(ArcadePalette[0]);

        // Display connection prompt until the first telemetry frame arrives from the Mega
        if(latestSnapshot == null) {
            using Font hintFont = new("Consolas", 11F, FontStyle.Bold);
            using SolidBrush hintBrush = new(TextMuted);
            g.DrawString(
                "Select your Arduino Mega 2560 COM port and click CONNECT...",
                hintFont,
                hintBrush,
                new PointF(24, arcadeCanvas.Height / 2F - 12));
            return;
        }

        const int cols = 64;
        const int rows = 24;
        float cellW = (float)arcadeCanvas.Width / cols;
        float cellH = (float)arcadeCanvas.Height / rows;
        byte[] fb = latestSnapshot.Framebuffer;

        // Unpack 2 horizontal 4-bit pixels per byte and draw walls, dots, Pac-Man, and ghosts
        for(int y = 0; y < rows; y++) {
            for(int x = 0; x < cols; x++) {
                int byteIdx = (y * cols + x) >> 1;
                byte packed = fb[byteIdx];
                byte colorIdx = ((x & 1) == 0) ? (byte)((packed >> 4) & 0x0F) : (byte)(packed & 0x0F);

                if(colorIdx == 0)
                    continue;

                float px = x * cellW;
                float py = y * cellH;
                Color tileColor = (colorIdx < ArcadePalette.Length) ? ArcadePalette[colorIdx] : Color.White;

                if(colorIdx == 1) {
                    // Solid blue maze wall block
                    using SolidBrush wallBrush = new(tileColor);
                    g.FillRectangle(wallBrush, px, py, cellW + 0.5F, cellH + 0.5F);
                }
                else if(colorIdx == 3) {
                    // Collectible Pac-Dot centered inside corridor cell
                    float dotSize = Math.Max(3F, Math.Min(cellW, cellH) * 0.28F);
                    using SolidBrush dotBrush = new(tileColor);
                    g.FillEllipse(dotBrush, px + (cellW - dotSize) / 2F, py + (cellH - dotSize) / 2F, dotSize, dotSize);
                }
                else if(colorIdx == 4) {
                    // Larger white Power Pellet energizer
                    float pelletSize = Math.Max(6F, Math.Min(cellW, cellH) * 0.62F);
                    using SolidBrush pelletBrush = new(tileColor);
                    g.FillEllipse(pelletBrush, px + (cellW - pelletSize) / 2F, py + (cellH - pelletSize) / 2F, pelletSize, pelletSize);
                }
                else if(colorIdx == 2) {
                    // Classic yellow Pac-Man wedge with open mouth
                    float size = Math.Min(cellW, cellH) * 1.15F;
                    using SolidBrush pacBrush = new(tileColor);
                    if (lastPacX >= 0 && (x != lastPacX || y != lastPacY)) {
                        int dx = x - lastPacX, dy = y - lastPacY;
                                            if (Math.Abs(dx) == 1) pacMouthStartAngle = dx > 0 ? 0F : 180F;
                    else if (Math.Abs(dy) == 1) pacMouthStartAngle = dy > 0 ? 90F : 270F;
                    pacMouthOpen = !pacMouthOpen;
                } else if ((activeKeyMask & 0x08) != 0) pacMouthStartAngle = 0F;
                else if ((activeKeyMask & 0x02) != 0) pacMouthStartAngle = 90F;
                else if ((activeKeyMask & 0x04) != 0) pacMouthStartAngle = 180F;
                else if ((activeKeyMask & 0x01) != 0) pacMouthStartAngle = 270F;
                lastPacX = x; lastPacY = y;
                float pSize = Math.Min(cellW, cellH) * 1.35F;
                float pLeft = px - (pSize - cellW) / 2F;
                float pTop = py - (pSize - cellH) / 2F;
                float mouthGap = pacMouthOpen ? 38F : 6F;
                g.FillPie(pacBrush, pLeft, pTop, pSize, pSize, pacMouthStartAngle + mouthGap, 360F - (mouthGap * 2F));
                float eyeR = Math.Max(1.6F, pSize * 0.08F);
                float eyeX = pLeft + pSize * (pacMouthStartAngle == 180F ? 0.52F : 0.48F);
                float eyeY = pTop + pSize * (pacMouthStartAngle is 90F or 270F ? 0.45F : 0.22F);
                if (pacMouthStartAngle == 90F) eyeX = pLeft + pSize * 0.68F;
                if (pacMouthStartAngle == 270F) eyeX = pLeft + pSize * 0.26F;
                g.FillEllipse(Brushes.Black, eyeX - eyeR, eyeY - eyeR, eyeR * 2F, eyeR * 2F);
                }
                else if(colorIdx is >= 5 and <= 9) {
                    // Ghost sprite silhouette (Blinky, Pinky, Inky, Clyde, or Frightened Blue)
                    // Classic 1980 arcade ghost: domed head, 3-wave scalloped skirt, and eyes
                    float size = Math.Min(cellW, cellH) * 1.35F;
                    float gx = px - (size - cellW) / 2F;
                    float gy = py - (size - cellH) / 2F;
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

                    using SolidBrush ghostBrush = new(tileColor);
                    g.FillPath(ghostBrush, body);

                    float eyeW = size * 0.25F, eyeH = size * 0.32F, eyeY = gy + size * 0.26F;
                    float leftEyeX = gx + size * 0.20F, rightEyeX = gx + size * 0.55F;
                    if (colorIdx == 9) {
                        using SolidBrush eyeBrush = new(Color.FromArgb(254, 240, 138));
                        g.FillEllipse(eyeBrush, leftEyeX + eyeW * 0.15F, eyeY + eyeH * 0.15F, eyeW * 0.65F, eyeH * 0.65F);
                        g.FillEllipse(eyeBrush, rightEyeX + eyeW * 0.15F, eyeY + eyeH * 0.15F, eyeW * 0.65F, eyeH * 0.65F);
                        using Pen mouthPen = new(Color.FromArgb(254, 240, 138), Math.Max(1.3F, size * 0.08F));
                        float my = gy + size * 0.70F;
                        g.DrawLines(mouthPen, new[] {
                            new PointF(gx + size * 0.18F, my),
                            new PointF(gx + size * 0.34F, my - size * 0.08F),
                            new PointF(gx + size * 0.50F, my),
                            new PointF(gx + size * 0.66F, my - size * 0.08F),
                            new PointF(gx + size * 0.82F, my)
                        });
                    } else {
                        g.FillEllipse(Brushes.White, leftEyeX, eyeY, eyeW, eyeH);
                        g.FillEllipse(Brushes.White, rightEyeX, eyeY, eyeW, eyeH);
                        using SolidBrush pupilBrush = new(Color.FromArgb(30, 64, 175));
                        g.FillEllipse(pupilBrush, leftEyeX + eyeW * 0.25F, eyeY + eyeH * 0.25F, eyeW * 0.55F, eyeH * 0.55F);
                        g.FillEllipse(pupilBrush, rightEyeX + eyeW * 0.25F, eyeY + eyeH * 0.25F, eyeW * 0.55F, eyeH * 0.55F);
                    }
                }
                else {
                    // Emerald bonus fruit item
                    float size = Math.Min(cellW, cellH) * 0.85F;
                    using SolidBrush fruitBrush = new(tileColor);
                    g.FillEllipse(fruitBrush, px + (cellW - size) / 2F, py + (cellH - size) / 2F, size, size);
                }
            }
        }
        var snap = Volatile.Read(ref latestSnapshot);
        if (snap != null && (snap.Flags & 0x04) != 0) {
            using var readyFont = new Font("Consolas", 18f, FontStyle.Bold);
            using var readyBrush = new SolidBrush(AccentGold);
            var sz = e.Graphics.MeasureString("READY!", readyFont);
            e.Graphics.DrawString("READY!", readyFont, readyBrush, (arcadeCanvas.Width - sz.Width) / 2f, arcadeCanvas.Height * 0.56f);
        }
        if (snap != null && (snap.Lives == 0 || snap.VmState == 0x03)) {
            using var overFont = new Font("Consolas", 18f, FontStyle.Bold);
            using var overBrush = new SolidBrush(Color.FromArgb(239, 68, 68));
            const string msg = "GAME OVER - PRESS ENTER";
            var sz = e.Graphics.MeasureString(msg, overFont);
            e.Graphics.DrawString(msg, overFont, overBrush, (arcadeCanvas.Width - sz.Width) / 2f, arcadeCanvas.Height * 0.56f);
        }
    }

    /// <summary>
    /// Renders the 256-cell (16x16) 4 KB SRAM memory access heatmap onto <see cref="heatmapCanvas"/>.
    /// </summary>
    /// <param name="sender">The heatmap panel raising the paint event.</param>
    /// <param name="e">Paint event arguments providing the GDI+ <see cref="Graphics"/> surface.</param>
    private void OnPaintHeatmapCanvas(object? sender, PaintEventArgs e) {
        Graphics g = e.Graphics;
        g.Clear(Color.FromArgb(10, 15, 28));

        const int gridDim = 16;
        float cellW = (float)heatmapCanvas.Width / gridDim;
        float cellH = (float)heatmapCanvas.Height / gridDim;
        byte[]? heat = latestSnapshot?.SramHeatmap;

        for(int row = 0; row < gridDim; row++) {
            for(int col = 0; col < gridDim; col++) {
                int idx = row * gridDim + col;
                byte intensity = (heat != null) ? heat[idx] : (byte)0;
                Color cellColor = MapHeatToColor(intensity);

                using SolidBrush brush = new(cellColor);
                g.FillRectangle(brush, col * cellW + 1F, row * cellH + 1F, cellW - 2F, cellH - 2F);
            }
        }
    }

    /// <summary>
    /// Maps an 8-bit SRAM activity heat intensity (0..255) to a color gradient from cool navy to gold.
    /// </summary>
    /// <param name="heat">Memory access intensity byte (0 = idle, 255 = peak activity).</param>
    /// <returns>A <see cref="Color"/> representing the activity level of that 16-byte SRAM block.</returns>
    private static Color MapHeatToColor(byte heat) {
        if(heat == 0)
            return Color.FromArgb(20, 30, 52);
        if(heat < 85)
            return Color.FromArgb(14, 116, 144);
        if(heat < 170)
            return Color.FromArgb(16, 185, 129);
        return Color.FromArgb(250, 204, 21);
}
}
