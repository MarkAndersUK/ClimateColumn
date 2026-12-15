using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ClimateColumn.Charts;

/// <summary>
/// Switches a window's title bar between Windows' light and dark frames.
/// </summary>
/// <remarks>
/// The title bar is not part of the form: the desktop window manager draws it, and no WinForms
/// property reaches it. In dark mode that left a white bar across the top of an otherwise dark
/// window. DWM has a per-window attribute for this; it is what Windows' own apps set.
///
/// The attribute's number changed once. Windows 11 and Windows 10 from 20H1 use 20; earlier
/// Windows 10 builds (1809 to 1909) used 19 for the same thing. Older Windows has neither, and
/// both calls simply fail there, leaving the system's frame - which is the right fallback, as
/// the window still works and only the bar stays light.
/// </remarks>
internal static class TitleBar
{
    private const int UseImmersiveDarkMode = 20;
    private const int UseImmersiveDarkModeBefore20H1 = 19;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    public static void SetDark(Form form, bool dark)
    {
        // Before the handle exists there is no window to set it on; MainForm calls again from
        // OnHandleCreated.
        if (!form.IsHandleCreated || !OperatingSystem.IsWindows()) return;

        int value = dark ? 1 : 0;
        if (DwmSetWindowAttribute(form.Handle, UseImmersiveDarkMode, ref value, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(form.Handle, UseImmersiveDarkModeBefore20H1, ref value, sizeof(int));
        }
    }
}
