using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LuluPet;

internal interface IPetRenderer : IDisposable
{
    void Render(Graphics g, Pose frame, Outfit outfit, float factor);
}

internal sealed class LayeredSurface : IDisposable
{
    public const int WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    private IntPtr dc, dib, previous;
    private Bitmap? backing;
    private Graphics? graphics;
    private Point? previousPosition;
    private (Pose Pose, Outfit Outfit, FacialFeedback Expression)? previousArt;
    public int Size { get; private set; }

    internal Bitmap Snapshot() => (Bitmap)(backing ?? throw new InvalidOperationException()).Clone();

    public void Present(IntPtr hwnd, Point position, int size, Pose pose, Outfit outfit, IPetRenderer rig,
        FacialFeedback expression = default)
    {
        if (Size != size) Allocate(size);
        var art = (pose, outfit, expression);
        if (previousArt == art && previousPosition == position) return;
        if (previousArt != art)
        {
            var g = graphics!;
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float factor = size / 384f;
            var petRig = rig as PetRig;
            bool sprite = expression.IsActive && petRig is not null && FacialFeedbackLayer.UsesSprite(petRig, outfit);
            var renderedPose = expression.IsActive && petRig is not null && !sprite ? expression.ApplyToRig(pose) : pose;
            rig.Render(g, renderedPose, outfit, factor);
            if (expression.IsActive && petRig is not null)
            {
                bool mist = outfit == Outfit.Mist;
                FacialFeedbackLayer.Draw(g, factor, renderedPose, expression,
                    sprite ? petRig.SpriteEngine?.LastFramePlacement : null, petRig.SpriteEngine?.OriginalClosedEyes(mist), mist);
            }
            g.Flush();
        }
        var dst = new NativePoint(position.X, position.Y);
        var src = new NativePoint(0, 0);
        var side = new NativeSize(size, size);
        var blend = new Blend(0, 0, 255, 1);
        if (!UpdateLayeredWindow(hwnd, IntPtr.Zero, ref dst, ref side, dc, ref src, 0, ref blend, 2))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法绘制透明窗口。");
        previousPosition = position;
        previousArt = art;
    }

    private void Allocate(int size)
    {
        Dispose();
        dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        var info = new BitmapInfo
        {
            HeaderSize = 40, Width = size, Height = -size, Planes = 1, BitCount = 32,
        };
        dib = CreateDIBSection(dc, ref info, 0, out var bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero || bits == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        previous = SelectObject(dc, dib);
        if (previous == IntPtr.Zero || previous == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
        backing = new Bitmap(size, size, size * 4, PixelFormat.Format32bppPArgb, bits);
        graphics = Graphics.FromImage(backing);
        Size = size;
    }

    public void Invalidate() { previousPosition = null; previousArt = null; }

    public void Dispose()
    {
        graphics?.Dispose(); graphics = null;
        backing?.Dispose(); backing = null;
        if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(dc, previous);
        if (dib != IntPtr.Zero) DeleteObject(dib);
        if (dc != IntPtr.Zero) DeleteDC(dc);
        dc = dib = previous = IntPtr.Zero;
        previousPosition = null; previousArt = null;
        Size = 0;
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativePoint(int X, int Y);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativeSize(int Width, int Height);
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private readonly record struct Blend(byte Operation, byte Flags, byte Alpha, byte Format);
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint HeaderSize;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, ImageSize;
        public int XPelsPerMeter, YPelsPerMeter;
        public uint Colors, Important, Palette;
    }

    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateCompatibleDC(IntPtr handle);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dstDc, ref NativePoint dst, ref NativeSize size, IntPtr srcDc, ref NativePoint src, uint colorKey, ref Blend blend, uint flags);
}
