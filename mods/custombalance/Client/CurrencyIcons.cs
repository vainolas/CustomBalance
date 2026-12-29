using System;
using System.Collections.Generic;
using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

/// <summary>
/// Rank icons for the ranked currencies (December 18): the stock orb art with a halo and the Roman rank
/// numeral in the rank colour. The icons are drawn at load from the player's own client art, so the mod ships no game
/// art. Each one is served at the <c>DDSFile</c> of its <c>ItemVisualIdentity</c> row in the datpatch; the server sends
/// that row's HASH16 with the item (<c>CurrencyCrafting.IconHashes</c>).
/// </summary>
internal static class CurrencyIcons
{
    internal const string Folder = "Art/2DItems/Currency/CustomBalance/";

    private static readonly (float R, float G, float B)[] Colours =
    [
        (240 / 255f, 240 / 255f, 240 / 255f), // I white
        (70 / 255f, 140 / 255f, 255 / 255f),  // II blue
        (255 / 255f, 215 / 255f, 50 / 255f),  // III yellow
        (255 / 255f, 135 / 255f, 25 / 255f),  // IV orange
        (255 / 255f, 45 / 255f, 35 / 255f),   // V red
    ];

    // Stock currency icons: DX10 DDS, DXGI_FORMAT_R8G8B8A8_UNORM (28), premultiplied alpha, with a full mip chain.
    private const int HeaderSize = 148;
    private const uint Rgba8Unorm = 28;

    internal static void Register(IClientContext context)
    {
        foreach (var family in CurrencyCrafting.Families)
            RegisterRanks(context, $"Art/2DItems/Currency/{family.IconFile ?? family.StockId}.dds",
                rank => CurrencyCrafting.VariantId(family, rank)[CurrencyCrafting.CurrencyPath.Length..], fallback: false);
        // Ranked synthesis orbs (December 29): the plain orbs' hideout art. Their datpatch rows point at these files
        // only, so an icon that cannot be drawn is served without its numeral rather than left missing.
        foreach (var (key, stockPath) in SynthesisOrbIcons)
            RegisterRanks(context, stockPath, rank => key + rank, fallback: true);
    }

    /// <summary>The ranked synthesis orbs' Id prefix (after <c>Metadata/Items/Currency/</c>) and stock icon, as in the
    /// datpatch's ItemVisualIdentity rows of the plain orbs.</summary>
    private static readonly (string Key, string StockPath)[] SynthesisOrbIcons =
    [
        ("CustomBalanceSynthesisOrb", "Art/2DItems/Hideout/SynthesisMedallion.dds"),
        ("CustomBalanceRecollectionOrb", "Art/2DItems/Hideout/SynthesisMemoryStabiliser.dds"),
    ];

    private static void RegisterRanks(IClientContext context, string stockPath, Func<int, string> idOf, bool fallback)
    {
        var files = context.Game.Files;
        byte[]? stock;
        try { stock = files.ReadStockGameFile(stockPath); }
        catch (Exception e)
        {
            context.Logger.Warn($"Currency icons: cannot read {stockPath}: {e.Message}");
            return;
        }
        if (stock is null) return;
        bool drawable = TryReadRgba8(stock, out int width, out int height, out int mips);
        if (!drawable)
        {
            context.Logger.Warn($"Currency icons: {stockPath} is not an uncompressed RGBA8 DDS; stock icon kept.");
            if (!fallback) return;
        }
        for (int rank = 1; rank <= CurrencyCrafting.RankNames.Length; rank++)
        {
            byte[] dds = stock;
            if (drawable)
            {
                var top = Compose(stock.AsSpan(HeaderSize, width * height * 4), width, height, Colours[rank - 1],
                    CurrencyCrafting.RankNames[rank - 1]);
                dds = BuildDds(stock.AsSpan(0, HeaderSize), top, width, height, mips);
            }
            context.TrackDisposable(files.RegisterVirtualFile(Folder + idOf(rank) + ".dds", dds, priority: 50));
        }
    }

    private static bool TryReadRgba8(byte[] dds, out int width, out int height, out int mips)
    {
        width = height = mips = 0;
        if (dds.Length < HeaderSize || BitConverter.ToUInt32(dds, 0) != 0x20534444 /* "DDS " */ ||
            BitConverter.ToUInt32(dds, 84) != 0x30315844 /* "DX10" */ || BitConverter.ToUInt32(dds, 128) != Rgba8Unorm)
            return false;
        height = BitConverter.ToInt32(dds, 12);
        width = BitConverter.ToInt32(dds, 16);
        mips = Math.Max(1, BitConverter.ToInt32(dds, 28));
        return width is > 0 and <= 512 && height is > 0 and <= 512 && dds.Length >= HeaderSize + width * height * 4;
    }

    /// <summary>Keeps the stock header (same size, format and mip count) and rebuilds every mip from the new top level.</summary>
    private static byte[] BuildDds(ReadOnlySpan<byte> header, byte[] top, int width, int height, int mips)
    {
        var levels = new List<byte[]> { top };
        int w = width, h = height;
        for (int level = 1; level < mips; level++)
        {
            int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
            levels.Add(Downsample(levels[^1], w, h, nw, nh));
            (w, h) = (nw, nh);
        }
        int size = HeaderSize;
        foreach (var level in levels) size += level.Length;
        var dds = new byte[size];
        header.CopyTo(dds);
        int offset = HeaderSize;
        foreach (var level in levels)
        {
            Buffer.BlockCopy(level, 0, dds, offset, level.Length);
            offset += level.Length;
        }
        return dds;
    }

    private static byte[] Downsample(byte[] src, int w, int h, int nw, int nh)
    {
        var dst = new byte[nw * nh * 4];
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
            {
                int x0 = x * w / nw, x1 = Math.Max(x0 + 1, (x + 1) * w / nw);
                int y0 = y * h / nh, y1 = Math.Max(y0 + 1, (y + 1) * h / nh);
                for (int c = 0; c < 4; c++)
                {
                    int sum = 0, n = 0;
                    for (int yy = y0; yy < y1; yy++)
                        for (int xx = x0; xx < x1; xx++, n++) sum += src[(yy * w + xx) * 4 + c];
                    dst[(y * nw + x) * 4 + c] = (byte)((sum + n / 2) / n);
                }
            }
        return dst;
    }

    /// <summary>
    /// PoE item icons are premultiplied alpha (stock RGB never exceeds A), so every step composites premultiplied:
    /// out = top + bottom × (1 − top alpha). Straight-alpha colours filled the whole inventory cell in game.
    /// </summary>
    private static byte[] Compose(ReadOnlySpan<byte> src, int w, int h, (float R, float G, float B) col, string numeral)
    {
        var px = new float[w * h * 4];
        for (int i = 0; i < px.Length; i++) px[i] = src[i] / 255f;
        var alpha = new float[w * h];
        for (int i = 0; i < w * h; i++) alpha[i] = px[i * 4 + 3];
        // Halo: the orb's alpha, dilated and blurred, in the rank colour behind the orb.
        var glow = Blur(Blur(Dilate(alpha, w, h, 3), w, h, 3), w, h, 2);
        float[] c = [col.R, col.G, col.B];
        for (int i = 0; i < w * h; i++)
        {
            float ga = Math.Min(1f, glow[i]) * 0.75f, oa = px[i * 4 + 3];
            for (int k = 0; k < 3; k++) px[i * 4 + k] += c[k] * ga * (1 - oa);
            px[i * 4 + 3] = oa + ga * (1 - oa);
        }
        // Numeral: straight strokes in the bottom-right corner, a dark outline then the rank colour.
        float scale = h / 80f;
        var strokes = NumeralStrokes(numeral, w - 4 * scale, h - 4 * scale, 20f * scale, scale);
        float[] dark = [0.04f, 0.04f, 0.04f];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = float.MaxValue;
                foreach (var (ax, ay, bx, by) in strokes) d = Math.Min(d, SegDist(x + 0.5f, y + 0.5f, ax, ay, bx, by));
                int i = (y * w + x) * 4;
                Over(px, i, dark, Math.Clamp(4.0f * scale - d, 0, 1) * 0.95f);
                Over(px, i, c, Math.Clamp(2.2f * scale - d, 0, 1));
            }
        var dst = new byte[w * h * 4];
        for (int i = 0; i < dst.Length; i++) dst[i] = (byte)Math.Clamp(MathF.Round(px[i] * 255), 0, 255);
        for (int i = 0; i < dst.Length; i += 4)
            for (int k = 0; k < 3; k++) dst[i + k] = Math.Min(dst[i + k], dst[i + 3]);
        return dst;
    }

    private static void Over(float[] px, int i, float[] colour, float a)
    {
        if (a <= 0) return;
        for (int k = 0; k < 3; k++) px[i + k] = colour[k] * a + px[i + k] * (1 - a);
        px[i + 3] = a + px[i + 3] * (1 - a);
    }

    private static List<(float, float, float, float)> NumeralStrokes(string numeral, float right, float bottom, float height,
        float scale)
    {
        float top = bottom - height, gap = 3.5f * scale, vHalf = 6f * scale, total = 0;
        foreach (char ch in numeral) total += ch == 'V' ? vHalf * 2 : 0;
        total += gap * (numeral.Length - 1);
        float x = right - total;
        var strokes = new List<(float, float, float, float)>();
        foreach (char ch in numeral)
        {
            if (ch == 'V')
            {
                strokes.Add((x, top, x + vHalf, bottom));
                strokes.Add((x + vHalf, bottom, x + vHalf * 2, top));
                x += vHalf * 2 + gap;
            }
            else
            {
                strokes.Add((x, top, x, bottom));
                x += gap;
            }
        }
        return strokes;
    }

    private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, len = dx * dx + dy * dy;
        float t = len == 0 ? 0 : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / len, 0, 1);
        float ex = ax + t * dx - px, ey = ay + t * dy - py;
        return MathF.Sqrt(ex * ex + ey * ey);
    }

    private static float[] Dilate(float[] a, int w, int h, int r)
    {
        var o = new float[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float m = 0;
                for (int j = -r; j <= r; j++)
                    for (int i = -r; i <= r; i++)
                    {
                        if (i * i + j * j > r * r) continue;
                        int xx = x + i, yy = y + j;
                        if (xx >= 0 && yy >= 0 && xx < w && yy < h) m = Math.Max(m, a[yy * w + xx]);
                    }
                o[y * w + x] = m;
            }
        return o;
    }

    private static float[] Blur(float[] a, int w, int h, int r)
    {
        var t = new float[a.Length];
        var o = new float[a.Length];
        int n = 2 * r + 1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0;
                for (int i = -r; i <= r; i++) { int xx = x + i; if (xx >= 0 && xx < w) s += a[y * w + xx]; }
                t[y * w + x] = s / n;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0;
                for (int j = -r; j <= r; j++) { int yy = y + j; if (yy >= 0 && yy < h) s += t[yy * w + x]; }
                o[y * w + x] = s / n;
            }
        return o;
    }
}
