using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;

namespace LuluPet;

// Pre-extracted premultiplied ARGB pixel surface for fast CPU triangle/quad mesh warping.
internal sealed class MeshTexture
{
    public int Width { get; }
    public int Height { get; }
    public Point Origin { get; }
    public int[] Pixels { get; }

    public MeshTexture(Bitmap source, Point origin)
    {
        Width = source.Width;
        Height = source.Height;
        Origin = origin;
        Pixels = new int[Width * Height];

        using var pargb = source.PixelFormat == PixelFormat.Format32bppPArgb
            ? null
            : source.Clone(new Rectangle(0, 0, Width, Height), PixelFormat.Format32bppPArgb);
        var target = pargb ?? source;
        var data = target.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, Pixels, y * Width, Width);
            }
        }
        finally
        {
            target.UnlockBits(data);
        }
    }
}

// Live2D-style 2D triangle/quad mesh deformer with bilinear premultiplied-alpha filtering.
// Supports curved multi-segment hair waves, cloth skirt billows, and 2.5D head perspective warps
// at desktop framerate with zero external native dependencies.
internal sealed class MeshDeformer : IDisposable
{
    private Bitmap? scratch;
    private int[] buffer = [];
    private readonly ImageAttributes clampAttrs = CreateClampAttributes();

    private static ImageAttributes CreateClampAttributes()
    {
        var attrs = new ImageAttributes();
        attrs.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
        return attrs;
    }

    public void DrawQuadGrid(Graphics g, MeshTexture src, Vector2[,] grid, int cols, int rows)
    {
        float minXf = float.MaxValue, minYf = float.MaxValue;
        float maxXf = float.MinValue, maxYf = float.MinValue;
        for (int r = 0; r <= rows; r++)
        {
            for (int c = 0; c <= cols; c++)
            {
                var p = grid[c, r];
                if (p.X < minXf) minXf = p.X;
                if (p.Y < minYf) minYf = p.Y;
                if (p.X > maxXf) maxXf = p.X;
                if (p.Y > maxYf) maxYf = p.Y;
            }
        }

        int minX = Math.Clamp((int)MathF.Floor(minXf) - 1, 0, 383);
        int minY = Math.Clamp((int)MathF.Floor(minYf) - 1, 0, 383);
        int maxX = Math.Clamp((int)MathF.Ceiling(maxXf) + 1, 0, 384);
        int maxY = Math.Clamp((int)MathF.Ceiling(maxYf) + 1, 0, 384);
        int outW = maxX - minX;
        int outH = maxY - minY;
        if (outW <= 1 || outH <= 1) return;

        // Leave a 2px transparent gutter on all sides inside scratch so HighQualityBicubic never samples stale pixels
        int bufW = outW + 4;
        int bufH = outH + 4;
        int needed = bufW * bufH;
        if (buffer.Length < needed) buffer = new int[needed];
        Array.Clear(buffer, 0, needed);

        float maxU = src.Width - 1;
        float maxV = src.Height - 1;
        var originOffset = new Vector2(minX - 2, minY - 2);

        for (int r = 0; r < rows; r++)
        {
            float v0 = r / (float)rows * maxV;
            float v1 = (r + 1) / (float)rows * maxV;
            for (int c = 0; c < cols; c++)
            {
                float u0 = c / (float)cols * maxU;
                float u1 = (c + 1) / (float)cols * maxU;

                var p00 = grid[c, r] - originOffset;
                var p10 = grid[c + 1, r] - originOffset;
                var p01 = grid[c, r + 1] - originOffset;
                var p11 = grid[c + 1, r + 1] - originOffset;

                RasterizeTriangle(src, buffer, bufW, bufH, p00, p10, p11, u0, v0, u1, v0, u1, v1);
                RasterizeTriangle(src, buffer, bufW, bufH, p00, p11, p01, u0, v0, u1, v1, u0, v1);
            }
        }

        if (scratch is null || scratch.Width < bufW || scratch.Height < bufH)
        {
            scratch?.Dispose();
            scratch = new Bitmap(Math.Max(bufW, 132), Math.Max(bufH, 132), PixelFormat.Format32bppPArgb);
        }

        var copyRect = new Rectangle(0, 0, bufW, bufH);
        var bits = scratch.LockBits(copyRect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < bufH; y++)
            {
                Marshal.Copy(buffer, y * bufW, bits.Scan0 + y * bits.Stride, bufW);
            }
        }
        finally
        {
            scratch.UnlockBits(bits);
        }

        g.DrawImage(scratch, new Rectangle(minX, minY, outW, outH), 2, 2, outW, outH, GraphicsUnit.Pixel, clampAttrs);
    }

    // Direct indexed UV triangle rasterizer for external Live2D Cubism (.moc3) ArtMeshes.
    public void DrawIndexedTriangles(
        Graphics g, MeshTexture src, Vector2[] positions, Vector2[] uvs, ushort[] indices, float opacity)
    {
        if (opacity <= .005f || indices.Length < 3 || positions.Length == 0) return;

        float minXf = float.MaxValue, minYf = float.MaxValue;
        float maxXf = float.MinValue, maxYf = float.MinValue;
        for (int i = 0; i < positions.Length; i++)
        {
            var p = positions[i];
            if (p.X < minXf) minXf = p.X;
            if (p.Y < minYf) minYf = p.Y;
            if (p.X > maxXf) maxXf = p.X;
            if (p.Y > maxYf) maxYf = p.Y;
        }

        int minX = Math.Clamp((int)MathF.Floor(minXf) - 1, 0, 383);
        int minY = Math.Clamp((int)MathF.Floor(minYf) - 1, 0, 383);
        int maxX = Math.Clamp((int)MathF.Ceiling(maxXf) + 1, 0, 384);
        int maxY = Math.Clamp((int)MathF.Ceiling(maxYf) + 1, 0, 384);
        int outW = maxX - minX;
        int outH = maxY - minY;
        if (outW <= 1 || outH <= 1) return;

        int bufW = outW + 4;
        int bufH = outH + 4;
        int needed = bufW * bufH;
        if (buffer.Length < needed) buffer = new int[needed];
        Array.Clear(buffer, 0, needed);

        float maxU = src.Width - 1;
        float maxV = src.Height - 1;
        var originOffset = new Vector2(minX - 2, minY - 2);

        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            int i0 = indices[i], i1 = indices[i + 1], i2 = indices[i + 2];
            if (i0 >= positions.Length || i1 >= positions.Length || i2 >= positions.Length) continue;
            var p0 = positions[i0] - originOffset;
            var p1 = positions[i1] - originOffset;
            var p2 = positions[i2] - originOffset;
            // Live2D Cubism UVs use V=0 at bottom, V=1 at top -> flip V for top-down bitmap
            float u0 = uvs[i0].X * maxU, v0 = (1f - uvs[i0].Y) * maxV;
            float u1 = uvs[i1].X * maxU, v1 = (1f - uvs[i1].Y) * maxV;
            float u2 = uvs[i2].X * maxU, v2 = (1f - uvs[i2].Y) * maxV;
            RasterizeTriangle(src, buffer, bufW, bufH, p0, p1, p2, u0, v0, u1, v1, u2, v2);
        }

        if (opacity < .995f)
        {
            int scale = (int)MathF.Round(Math.Clamp(opacity, 0f, 1f) * 255f);
            for (int i = 0; i < needed; i++)
            {
                int px = buffer[i];
                if (px == 0) continue;
                int a = (((px >>> 24) & 255) * scale + 127) / 255;
                int r = (((px >> 16) & 255) * scale + 127) / 255;
                int gr = (((px >> 8) & 255) * scale + 127) / 255;
                int b = ((px & 255) * scale + 127) / 255;
                buffer[i] = (a << 24) | (r << 16) | (gr << 8) | b;
            }
        }

        if (scratch is null || scratch.Width < bufW || scratch.Height < bufH)
        {
            scratch?.Dispose();
            scratch = new Bitmap(Math.Max(bufW, 132), Math.Max(bufH, 132), PixelFormat.Format32bppPArgb);
        }

        var copyRect = new Rectangle(0, 0, bufW, bufH);
        var bits = scratch.LockBits(copyRect, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int y = 0; y < bufH; y++)
            {
                Marshal.Copy(buffer, y * bufW, bits.Scan0 + y * bits.Stride, bufW);
            }
        }
        finally
        {
            scratch.UnlockBits(bits);
        }

        g.DrawImage(scratch, new Rectangle(minX, minY, outW, outH), 2, 2, outW, outH, GraphicsUnit.Pixel, clampAttrs);
    }

    private static void RasterizeTriangle(
        MeshTexture src, int[] dst, int dstW, int dstH,
        Vector2 p0, Vector2 p1, Vector2 p2,
        float u0, float v0, float u1, float v1, float u2, float v2)
    {
        float area = (p1.X - p0.X) * (p2.Y - p0.Y) - (p1.Y - p0.Y) * (p2.X - p0.X);
        if (MathF.Abs(area) < 1e-3f) return;
        float invArea = 1f / area;

        int minX = Math.Clamp((int)MathF.Floor(MathF.Min(p0.X, MathF.Min(p1.X, p2.X))), 0, dstW - 1);
        int maxX = Math.Clamp((int)MathF.Ceiling(MathF.Max(p0.X, MathF.Max(p1.X, p2.X))), 0, dstW - 1);
        int minY = Math.Clamp((int)MathF.Floor(MathF.Min(p0.Y, MathF.Min(p1.Y, p2.Y))), 0, dstH - 1);
        int maxY = Math.Clamp((int)MathF.Ceiling(MathF.Max(p0.Y, MathF.Max(p1.Y, p2.Y))), 0, dstH - 1);

        int srcW = src.Width, srcH = src.Height;
        int maxSrcX = srcW - 1, maxSrcY = srcH - 1;
        var srcPx = src.Pixels;

        float e0dx = -(p2.Y - p1.Y) * invArea;
        float e1dx = -(p0.Y - p2.Y) * invArea;

        for (int y = minY; y <= maxY; y++)
        {
            float py = y + .5f;
            float px0 = minX + .5f;
            float w0 = ((p2.X - p1.X) * (py - p1.Y) - (p2.Y - p1.Y) * (px0 - p1.X)) * invArea;
            float w1 = ((p0.X - p2.X) * (py - p2.Y) - (p0.Y - p2.Y) * (px0 - p2.X)) * invArea;
            int rowIndex = y * dstW;

            for (int x = minX; x <= maxX; x++, w0 += e0dx, w1 += e1dx)
            {
                float w2 = 1f - w0 - w1;
                if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;

                float su = Math.Clamp(w0 * u0 + w1 * u1 + w2 * u2, 0f, maxSrcX);
                float sv = Math.Clamp(w0 * v0 + w1 * v1 + w2 * v2, 0f, maxSrcY);
                int ix = (int)su, iy = (int)sv;
                int ix1 = ix < maxSrcX ? ix + 1 : maxSrcX;
                int iy1 = iy < maxSrcY ? iy + 1 : maxSrcY;
                float fx = su - ix, fy = sv - iy;
                float omx = 1f - fx, omy = 1f - fy;

                int c00 = srcPx[iy * srcW + ix];
                int c10 = srcPx[iy * srcW + ix1];
                int c01 = srcPx[iy1 * srcW + ix];
                int c11 = srcPx[iy1 * srcW + ix1];
                if ((c00 | c10 | c01 | c11) == 0) continue;

                float k00 = omx * omy, k10 = fx * omy, k01 = omx * fy, k11 = fx * fy;
                int a = (int)(((c00 >>> 24) & 255) * k00 + ((c10 >>> 24) & 255) * k10 + ((c01 >>> 24) & 255) * k01 + ((c11 >>> 24) & 255) * k11 + .5f);
                if (a <= 0) continue;
                int r = (int)(((c00 >> 16) & 255) * k00 + ((c10 >> 16) & 255) * k10 + ((c01 >> 16) & 255) * k01 + ((c11 >> 16) & 255) * k11 + .5f);
                int gr = (int)(((c00 >> 8) & 255) * k00 + ((c10 >> 8) & 255) * k10 + ((c01 >> 8) & 255) * k01 + ((c11 >> 8) & 255) * k11 + .5f);
                int b = (int)((c00 & 255) * k00 + (c10 & 255) * k10 + (c01 & 255) * k01 + (c11 & 255) * k11 + .5f);

                int idx = rowIndex + x;
                int prev = dst[idx];
                if (prev == 0 || a >= 254)
                {
                    dst[idx] = (a << 24) | (Math.Min(r, a) << 16) | (Math.Min(gr, a) << 8) | Math.Min(b, a);
                }
                else
                {
                    int invA = 255 - a;
                    int outA = Math.Min(255, a + (((prev >>> 24) & 255) * invA + 127) / 255);
                    int outR = Math.Min(outA, r + (((prev >> 16) & 255) * invA + 127) / 255);
                    int outG = Math.Min(outA, gr + (((prev >> 8) & 255) * invA + 127) / 255);
                    int outB = Math.Min(outA, b + ((prev & 255) * invA + 127) / 255);
                    dst[idx] = (outA << 24) | (outR << 16) | (outG << 8) | outB;
                }
            }
        }
    }

    public void Dispose()
    {
        scratch?.Dispose();
        scratch = null;
        clampAttrs.Dispose();
    }
}
