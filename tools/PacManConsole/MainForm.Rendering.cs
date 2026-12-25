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

public sealed partial class MainForm {
    // 4-bit color palette matching Section 3 of docs/serial_protocol.md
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
                    g.FillPie(pacBrush, px - (size - cellW) / 2F, py - (size - cellH) / 2F, size, size, 35F, 290F);
                }
                else if(colorIdx is >= 5 and <= 9) {
                    // Ghost sprite silhouette (Blinky, Pinky, Inky, Clyde, or Frightened Blue)
                    float size = Math.Min(cellW, cellH) * 1.15F;
                    using SolidBrush ghostBrush = new(tileColor);
                    g.FillEllipse(ghostBrush, px - (size - cellW) / 2F, py - (size - cellH) / 2F, size, size);
                }
                else {
                    // Emerald bonus fruit item
                    float size = Math.Min(cellW, cellH) * 0.85F;
                    using SolidBrush fruitBrush = new(tileColor);
                    g.FillEllipse(fruitBrush, px + (cellW - size) / 2F, py + (cellH - size) / 2F, size, size);
                }
            }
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
