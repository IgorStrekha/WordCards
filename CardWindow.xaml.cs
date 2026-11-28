using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Interop;

namespace WordCards;

public partial class CardWindow : Window
{
    const int GWL_EXSTYLE = -20;
    const int WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
    static readonly IntPtr HWND_TOPMOST = new(-1), HWND_NOTOPMOST = new(-2);
    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    IntPtr _hwnd;

    public CardWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Reposition();
        SourceInitialized += (_, _) => { _hwnd = new WindowInteropHelper(this).Handle; ApplySettings(); };
    }

    public void ApplySettings()
    {
        var s = App.Settings;
        EnText.FontSize = s.EnglishFontSize;
        RuText.FontSize = s.TranslationFontSize;
        Card.Opacity = s.Opacity;
        Visibility = s.CardVisible ? Visibility.Visible : Visibility.Hidden;
        if (_hwnd != IntPtr.Zero)
        {
            int ex = GetWindowLong(_hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
            ex = s.ClickThrough ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT;
            SetWindowLong(_hwnd, GWL_EXSTYLE, ex);
        }
        Topmost = s.AlwaysOnTop;
        EnsureTopmost();
        UpdateLayout();
        Reposition();
    }

    /// <summary>Re-asserts topmost z-order (other apps, e.g. players, can push the window down).</summary>
    public void EnsureTopmost()
    {
        if (_hwnd == IntPtr.Zero || !App.Settings.CardVisible) return;
        SetWindowPos(_hwnd, App.Settings.AlwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST,
            0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    void Reposition()
    {
        var wa = SystemParameters.WorkArea; // excludes the taskbar
        int m = App.Settings.Margin;
        switch (App.Settings.Anchor)
        {
            case "BottomLeft": Left = wa.Left + m; break;
            case "BottomCenter": Left = wa.Left + (wa.Width - ActualWidth) / 2; break;
            default: Left = wa.Right - ActualWidth - m; break;
        }
        Top = wa.Bottom - ActualHeight - m;
    }

    public void ShowWord(WordItem w)
    {
        void Set()
        {
            if (w == null) { EnText.Text = "WordCards"; RuText.Text = "Нет слов: выберите уровни в настройках"; }
            else { EnText.Text = w.English; RuText.Text = w.Translation; }
            Card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, App.Settings.Opacity, TimeSpan.FromMilliseconds(250)));
        }
        var fadeOut = new DoubleAnimation(Card.Opacity, 0, TimeSpan.FromMilliseconds(120));
        fadeOut.Completed += (_, _) => Set();
        Card.BeginAnimation(OpacityProperty, fadeOut);
    }
}
