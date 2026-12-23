using System.Drawing;

static class PlacementTests
{
    const int W = 700, H = 500, GrabX = 40, GrabTop = 30, GrabBottom = 55;

    public static void Run()
    {
        var screens = new[] {
            new Rectangle(0, 0, 1920, 1080), new Rectangle(-1920, -200, 1920, 1080), new Rectangle(1920, 300, 2560, 1440)
        };
        foreach (var screen in screens)
        {
            // The taskbar takes 60 pixels, but the cursor can still be on it.
            var work = new Rectangle(screen.X, screen.Y, screen.Width, screen.Height - 60);
            for (int cx = screen.Left; cx < screen.Right; cx = Next(cx, screen.Right))
                for (int cy = screen.Top; cy < screen.Bottom; cy = Next(cy, screen.Bottom))
                    CheckFit(cx, cy, work);
        }

        int x, y; bool up;
        Placement.Fit(300, 100, new Rectangle(0, 0, 1920, 300), W, H, GrabX, GrabTop, GrabBottom, out x, out y, out up);
        Tests.Check(x == 260 && y == 0 && !up, "work area shorter than the window: top edge");
        Placement.Fit(-1500, 290, new Rectangle(-1920, 0, 600, 300), W, H, GrabX, GrabTop, GrabBottom, out x, out y, out up);
        Tests.Check(x == -1920 && y == 0 && !up, "work area smaller both ways: top left, card at the top");
    }

    // Steps of 37, and always the last row or column.
    static int Next(int at, int end) { return at == end - 1 ? end : System.Math.Min(at + 37, end - 1); }

    static void CheckFit(int cx, int cy, Rectangle work)
    {
        int x, y; bool up;
        Placement.Fit(cx, cy, work, W, H, GrabX, GrabTop, GrabBottom, out x, out y, out up);
        string at = " at " + cx + "," + cy + " in " + work;
        Tests.Check(work.Contains(new Rectangle(x, y, W, H)), "window inside" + at);
        Tests.Check(up == (cy >= work.Top + work.Height / 2), "grows away from the nearer edge" + at);

        int cornerY = up ? cy + GrabBottom : cy - GrabTop;
        if (cx - GrabX >= work.Left && cx - GrabX + W <= work.Right) Tests.Check(cx - x == GrabX, "cursor x on the card" + at);
        if (cornerY >= work.Top && cornerY <= work.Bottom) Tests.Check((up ? y + H : y) == cornerY, "cursor y on the card" + at);
    }
}
