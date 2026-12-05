using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Media;

namespace Blabbermouth.Platform.Windows;

public static partial class TitlebarColorChanger
{
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_TEXT_COLOR = 36;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int size);

    public static void SetTitlebarColors(this Window window, Color background, Color foreground, bool useDarkMode)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        if (window.TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == 0) return;

        int bg = ToBgr(background);
        int fg = ToBgr(foreground);
        int darkMode = useDarkMode ? 1 : 0;

        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref bg, sizeof(int));
        DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref fg, sizeof(int));
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
    }

    private static int ToBgr(Color c) => (c.B << 16) | (c.G << 8) | c.R;
}