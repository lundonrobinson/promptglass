using System;

// Pure geometry, all in physical pixels.
static class Placement
{
    // Where a w x h window goes so that it is always wholly inside work, and near the cursor.
    // The visible card hangs from the window's top edge, or from its bottom edge when growUp is true (cursor in the lower half).
    // When there is room the cursor lands grabX from the window's left, and grabTop from its top or grabBottom from its bottom, whichever edge the card hangs from.
    public static void Fit(int cursorX, int cursorY, System.Drawing.Rectangle work, int w, int h, int grabX, int grabTop, int grabBottom, out int x, out int y, out bool growUp)
    {
        // A window taller than the screen has its bottom edge off screen, so the card must hang from the top.
        growUp = h <= work.Height && cursorY >= work.Top + work.Height / 2;
        x = Math.Max(work.Left, Math.Min(work.Right - w, cursorX - grabX));
        y = Math.Max(work.Top, Math.Min(work.Bottom - h, growUp ? cursorY + grabBottom - h : cursorY - grabTop));
    }
}
