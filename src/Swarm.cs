using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

// The waiting animation: a swarm of small lights that follows a figure of eight through the glass.
sealed class Swarm : FrameworkElement
{
    readonly Stopwatch clock = Stopwatch.StartNew();

    public Swarm()
    {
        EventHandler tick = delegate { InvalidateVisual(); };
        IsVisibleChanged += delegate
        {
            CompositionTarget.Rendering -= tick;
            if (IsVisible && SystemParameters.ClientAreaAnimation) CompositionTarget.Rendering += tick;
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        double t = clock.Elapsed.TotalSeconds, w = ActualWidth, h = ActualHeight;
        for (int i = 0; i < 34; i++)
        {
            double own = i * 2.4, lead = t * 1.1 - i * 0.045;
            double x = w / 2 + w * 0.34 * Math.Sin(lead) + 24 * Math.Sin(t * 2.1 + own);
            double y = h / 2 + h * 0.2 * Math.Sin(lead * 2) + h * 0.16 * Math.Cos(t * 2.7 + own * 1.7);
            double near = 0.5 + 0.5 * Math.Sin(own * 3 + t * 1.6);
            dc.PushOpacity(0.35 + 0.65 * near);
            dc.DrawEllipse(Brushes.White, null, new Point(x, y), 1.1 + 1.5 * near, 1.1 + 1.5 * near);
            dc.Pop();
        }
    }
}
