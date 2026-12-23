using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Draws the live, refracted picture of whatever is behind the window. Sits as the bottom layer of the card.
sealed class Glass : Border
{
    readonly Lens lens = new Lens();
    readonly ImageBrush picture = new ImageBrush();
    readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    WriteableBitmap bitmap;
    RECT behind;     // the screen area in the picture: the whole window, so a growing card needs no new bitmap
    bool grabbing;

    // Shared with the thread that grabs, under the gate.
    readonly object gate = new object();
    IntPtr window, memory, dib, bits;
    int shrink, width, height;
    RECT grabbed;

    public Glass()
    {
        // Copying from the screen waits for its next refresh, up to 16 ms. On this thread that would make typing stutter.
        timer.Tick += async delegate
        {
            if (grabbing) return;
            grabbing = true;
            bool ok = await Task.Run((Func<bool>)Grab);
            grabbing = false;
            if (ok) Present();
            Aim();
        };
    }

    // Corner radius in DIPs comes from Border.CornerRadius.
    // Begin capturing. Call when the window has a handle and is about to be shown.
    public void Start(Window owner)
    {
        Stop();
        Effect = RenderCapability.IsPixelShaderVersionSupported(3, 0) ? lens : null;
        lens.Radius = CornerRadius.TopLeft;
        lock (gate)
        {
            window = new WindowInteropHelper(owner).Handle;
            shrink = Effect == null ? 8 : 3;    // without the shader the stretching is the only frost
        }
        // Glass that can see itself would film its own picture, so then one picture from before the window shows must do.
        bool live = Environment.GetEnvironmentVariable("PROMPTGLASS_SHOT") != "1" && SetWindowDisplayAffinity(window, 0x11);
        if (Grab()) Present();
        InvalidateVisual();
        if (live) timer.Start();
    }

    // Stop capturing and free every bitmap, so a hidden widget costs nothing.
    public void Stop()
    {
        timer.Stop();
        picture.ImageSource = bitmap = null;
        lock (gate)
        {
            window = IntPtr.Zero;
            Free();
        }
    }

    void Free()
    {
        DeleteDC(memory);
        DeleteObject(dib);
        memory = dib = IntPtr.Zero;
    }

    // Any step can fail (locked desktop, UAC prompt, display change): the last picture stays and the next tick tries again.
    bool Grab()
    {
        lock (gate)
        {
            RECT r;
            if (window == IntPtr.Zero || !GetWindowRect(window, out r)) return false;
            int w = (r.Right - r.Left) / shrink, h = (r.Bottom - r.Top) / shrink;
            if (w < 1 || h < 1) return false;
            IntPtr screen = GetDC(IntPtr.Zero);
            try
            {
                if (dib == IntPtr.Zero || w != width || h != height)
                {
                    Free();
                    memory = CreateCompatibleDC(screen);
                    BITMAPINFOHEADER info = new BITMAPINFOHEADER { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
                    dib = CreateDIBSection(screen, ref info, 0, out bits, IntPtr.Zero, 0);
                    if (dib == IntPtr.Zero) return false;
                    SelectObject(memory, dib);
                    SetStretchBltMode(memory, 4);    // HALFTONE averages the pixels it drops, so fine text does not shimmer
                    width = w;
                    height = h;
                }
                if (!StretchBlt(memory, 0, 0, w, h, screen, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0xCC0020)) return false;
                GdiFlush();
            }
            finally { ReleaseDC(IntPtr.Zero, screen); }
            grabbed = r;
            return true;
        }
    }

    void Present()
    {
        lock (gate)
        {
            if (dib == IntPtr.Zero) return;    // stopped while the picture was on its way
            behind = grabbed;
            bool fresh = bitmap == null || bitmap.PixelWidth != width || bitmap.PixelHeight != height;
            if (fresh) picture.ImageSource = bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
            int size = width * height * 4;
            if (fresh || memcmp(bits, bitmap.BackBuffer, (IntPtr)size) != 0)
                bitmap.WritePixels(new Int32Rect(0, 0, width, height), bits, size, width * 4);
        }
    }

    // Points the brush at the part of the picture that is behind this element right now.
    void Aim()
    {
        double w = behind.Right - behind.Left, h = behind.Bottom - behind.Top;
        if (bitmap == null || w <= 0 || h <= 0 || PresentationSource.FromVisual(this) == null) return;
        Point a = PointToScreen(new Point()), b = PointToScreen(new Point(ActualWidth, ActualHeight));
        picture.Viewbox = new Rect((a.X - behind.Left) / w, (a.Y - behind.Top) / h, (b.X - a.X) / w, (b.Y - a.Y) / h);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        lens.Size = info.NewSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        Aim();
        Rect all = new Rect(RenderSize);
        if (Effect != null) { dc.DrawRectangle(picture, null, all); return; }
        double r = CornerRadius.TopLeft;
        dc.DrawRoundedRectangle(picture, null, all, r, r);
        all.Inflate(-0.5, -0.5);
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(145, 2, 3, 9)), new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 1), all, r, r);
    }

    sealed class Lens : ShaderEffect
    {
        static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(Lens), 0);
        static readonly DependencyProperty SizeProperty = DependencyProperty.Register("Size", typeof(Size), typeof(Lens), new UIPropertyMetadata(new Size(1, 1), PixelShaderConstantCallback(0)));
        static readonly DependencyProperty RadiusProperty = DependencyProperty.Register("Radius", typeof(double), typeof(Lens), new UIPropertyMetadata(0.0, PixelShaderConstantCallback(1)));

        public Size Size { set { SetValue(SizeProperty, value); } }
        public double Radius { set { SetValue(RadiusProperty, value); } }

        public Lens()
        {
            PixelShader = new PixelShader();
            PixelShader.SetStreamSource(Assembly.GetExecutingAssembly().GetManifestResourceStream("glass.ps"));
            UpdateShaderValue(InputProperty);
            UpdateShaderValue(SizeProperty);
            UpdateShaderValue(RadiusProperty);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER { public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPerMeter, YPerMeter, Used, Important; }

    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, uint rop);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(IntPtr a, IntPtr b, IntPtr n);
}
