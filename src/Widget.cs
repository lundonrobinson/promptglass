using System;
using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// The window: input, result, keyboard. Created on the first press of the hotkey.
sealed class Widget : Window
{
    // Edge is the clear margin around the card that holds its shadow (Card.Margin in widget.xaml).
    const double Wide = 640, Tall = 500, Edge = 32;
    const string Hint = "Enter to improve  ·  Shift+Enter for a new line  ·  Esc to close";

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    const uint NoSize = 1, NoZOrder = 4, NoActivate = 16;

    readonly Glass glass = new Glass { CornerRadius = new CornerRadius(28) };
    readonly Swarm swarm = new Swarm { Height = 72 };
    readonly Grid card;
    readonly Border tray;
    readonly TextBox input, result;
    readonly TextBlock status;
    readonly Button go;
    readonly DispatcherTimer idle = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
    CancellationTokenSource run;
    bool ready; // the result belongs to the text in the input box, so the button copies
    int showing; // counts the openings

    public Widget()
    {
        Title = "PromptGlass";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = null;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Width = Wide;

        FrameworkElement root;
        using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("widget.xaml"))
            root = (FrameworkElement)XamlReader.Load(xaml);
        Content = root;
        card = (Grid)root.FindName("Card");
        tray = (Border)root.FindName("Tray");
        input = (TextBox)root.FindName("Input");
        result = (TextBox)root.FindName("Result");
        status = (TextBlock)root.FindName("Status");
        go = (Button)root.FindName("Go");
        ((Grid)root.FindName("GlassHost")).Children.Add(glass);
        Grid.SetRow(swarm, 1);
        ((Grid)tray.Parent).Children.Add(swarm);

        go.Click += delegate { if (run != null) run.Cancel(); else Enter(); };
        input.TextChanged += delegate { if (ready) { ready = false; Say(Hint, "Improve"); } };
        input.PreviewKeyDown += (s, e) =>
        {
            if (e.Key != Key.Enter || Keyboard.Modifiers == ModifierKeys.Shift) return;
            e.Handled = true;
            if (run == null) Enter();
        };
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (run != null) run.Cancel(); else Dismiss();
        };
        card.MouseLeftButtonDown += delegate { DragMove(); MoveToMouse(true); };
        idle.Tick += delegate { if (!IsVisible && run == null && input.Text == "") Program.Restart(); };
        Reset();
    }

    // Show at the mouse, or hide when already showing.
    public void Toggle()
    {
        if (IsVisible) { Dismiss(); return; }
        idle.Stop();
        showing++;
        MoveToMouse(false);
        glass.Start(this);
        Show();
        Activate();
        input.Focus();
        input.SelectAll();

        var time = TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 180 : 0);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = ease });
        var grow = new DoubleAnimation(0.94, 1, time) { EasingFunction = ease };
        card.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        card.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    // Alt+F4 hides too: the window is reused, and a closed WPF window cannot be shown again.
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Dismiss();
    }

    void Enter() { if (ready) Copy(); else Improve(); }

    // After a drag the card stays where it was dropped, as far as it fits, but hangs from the edge that gives it room to grow.
    void MoveToMouse(bool dropped)
    {
        IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();
        var mouse = System.Windows.Forms.Cursor.Position;
        Rectangle work = System.Windows.Forms.Screen.FromPoint(mouse).WorkingArea;
        if (!dropped) SetWindowPos(hwnd, IntPtr.Zero, work.X, work.Y, 0, 0, NoSize | NoZOrder | NoActivate); // take on that monitor's scaling first
        double scale = GetDpiForWindow(hwnd) / 96.0;
        int w = (int)(Wide * scale), h = (int)Math.Min(Tall * scale, work.Height), x, y;
        bool up;
        var at = dropped ? card.PointFromScreen(new System.Windows.Point(mouse.X, mouse.Y)) : new System.Windows.Point(44, 30);
        double below = dropped ? card.ActualHeight - at.Y : at.Y;
        Placement.Fit(mouse.X, mouse.Y, work, w, h, (int)((Edge + at.X) * scale), (int)((Edge + at.Y) * scale), (int)((Edge + below) * scale), out x, out y, out up);
        card.VerticalAlignment = up ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, NoZOrder | NoActivate);
    }

    void Dismiss()
    {
        if (!IsVisible) return;
        // Draw one empty frame before hiding, or the old picture flashes at the next opening.
        card.BeginAnimation(OpacityProperty, null);
        card.Opacity = 0;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => { Hide(); glass.Stop(); Program.Trim(); idle.Start(); }));
    }

    async void Improve()
    {
        string text = input.Text.Trim();
        if (text.Length == 0) return;
        var mine = run = new CancellationTokenSource();
        ready = false;
        input.IsReadOnly = result.IsReadOnly = true;
        tray.Visibility = Visibility.Collapsed;
        swarm.Visibility = Visibility.Visible;
        Say("Improving your prompt", "Stop");
        try
        {
            string claude = Improver.Find();
            if (claude == null) throw new Exception("Claude Code was not found on this PC. Install it, sign in, then try again.");
            string better = await Improver.Run(claude, text, part => Dispatcher.BeginInvoke(new Action(() => { if (run == mine) ShowResult(part); })), mine.Token);
            ShowResult(better);
            ready = true;
            Say("Ready. Press Enter to copy.", "Copy");
        }
        catch (OperationCanceledException) { Say("Stopped", "Improve"); }
        catch (Exception e) { Say(e.Message, "Improve"); }
        run = null;
        swarm.Visibility = Visibility.Collapsed;
        input.IsReadOnly = result.IsReadOnly = false;
        if (ready) go.Focus(); else input.Focus();
        if (!IsVisible) Program.Trim(); // it finished while hidden
    }

    void ShowResult(string text)
    {
        swarm.Visibility = Visibility.Collapsed;
        tray.Visibility = Visibility.Visible;
        result.Text = text;
    }

    async void Copy()
    {
        try { Clipboard.SetDataObject(result.Text, true); }
        catch (ExternalException) { Say("Another program is using the clipboard. Try again.", "Copy"); return; }
        Say("Copied. Paste it anywhere with Ctrl+V.", "Copied");
        int now = showing;
        await Task.Delay(650);
        if (now != showing) return; // closed and opened again meanwhile
        Dismiss();
        Reset();
    }

    void Reset()
    {
        ready = false;
        input.Clear();
        result.Clear();
        tray.Visibility = swarm.Visibility = Visibility.Collapsed;
        Say(Hint, "Improve");
    }

    void Say(string text, string button)
    {
        status.Text = text;
        go.Content = button;
        var peer = UIElementAutomationPeer.CreatePeerForElement(status);
        if (peer != null) peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
