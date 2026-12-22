using System.Windows;

namespace StreamTools.Core.Theming
{
    /// <summary>
    /// Base WPF <see cref="Window"/> that automatically attaches <see cref="ThemeEngine.Instance"/>
    /// and applies Windows 10/11 DWM theme chrome.
    /// </summary>
    public class ThemedWindow : Window
    {
        public ThemedWindow()
        {
            ThemeEngine.Instance.Attach(this);
        }
    }
}
