/*
 * File: Program.cs
 * Project: Pac-Man with Arduino Mega (PacMan-Arduino-Mega)
 * Author: Christina Austin (@cnaustin)
 * Created: 12/25/2026
 * Revision History:
 *   - 12/25/2026: Initial Windows Forms entry point for PacManConsole
 *   - 12/25/2026: Added full XML documentation comments
 * Description:
 *   Configures high-DPI rendering and launches the split-screen PacManConsole UI.
 */

namespace PacManConsole;

/// <summary>
/// Application entry point container for the .NET 11 PacManConsole desktop debugger.
/// </summary>
internal static class Program {
    /// <summary>
    /// Initializes Windows Forms visual styles and starts the main <see cref="MainForm"/> message loop.
    /// </summary>
    [STAThread]
    private static void Main() {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
