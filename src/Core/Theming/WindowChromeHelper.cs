using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Applies Windows 10/11 Desktop Window Manager (DWM) attributes so native window title bars,
    /// caption colors, and corners match the active StreamTools theme cleanly.
    /// </summary>
    internal static class WindowChromeHelper
    {
        private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
        private const int DwmwaUseImmersiveDarkMode = 20;
        private const int DwmwaWindowCornerPreference = 33;
        private const int DwmwaBorderColor = 34;
        private const int DwmwaCaptionColor = 35;
        private const int DwmwaTextColor = 36;
        private const int DwmwcpRound = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyToWindow(Window window, IThemeProvider theme)
        {
            if (window == null || theme == null)
                return;

            var helper = new WindowInteropHelper(window);
            IntPtr hwnd = helper.Handle;
            if (hwnd == IntPtr.Zero)
                return;

            try
            {
                int darkValue = theme.IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref darkValue, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkModeBefore20H1, ref darkValue, sizeof(int));
                }

                // Windows 11 seamless caption color + subtle matching border + rounded corners.
                // Ignored gracefully on Windows 10.
                int captionColor = ToColorRef(theme.Palette.SidebarBackground);
                DwmSetWindowAttribute(hwnd, DwmwaCaptionColor, ref captionColor, sizeof(int));

                int textColor = ToColorRef(theme.Palette.TextPrimary);
                DwmSetWindowAttribute(hwnd, DwmwaTextColor, ref textColor, sizeof(int));

                int borderColor = ToColorRef(theme.Palette.Border);
                DwmSetWindowAttribute(hwnd, DwmwaBorderColor, ref borderColor, sizeof(int));

                int cornerPref = DwmwcpRound;
                DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));
            }
            catch
            {
                // Older Windows versions or headless environments may not support all DWM attributes.
            }
        }

        private static int ToColorRef(Color color)
        {
            // Win32 COLORREF is 0x00BBGGRR
            return color.R | (color.G << 8) | (color.B << 16);
        }
    }
}
