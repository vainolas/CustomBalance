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

    /// <summary>Texture pixels per UI unit for the shop's fallback pictures: a Picture draws its texture at about its own
    /// size whatever size the control has (January 2, 1920x1080: 80-pixel icons drew about 59 units wide in cells of 43,
    /// 55 and 59 units; 60-pixel copies drew about 52). Only used when the shop's sprites are not served.</summary>
    internal const float PixelsPerUnit = 2160f / 1600f;
    private static readonly Dictionary<string, byte[]> Drawn = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<(string Path, int Pixels), (string Path, IDisposable File)> Sized = [];

    /// <summary>The shop's icon sprites (January 2): <c>mod.json</c> <c>nativeClient.spritePatches</c> names one per
    /// icon, the whole 80-pixel texture (the rectangle's end is inclusive, like <c>RegisterSprite</c>). A frame background
    /// draws a sprite stretched to the frame, so the icon takes the size the shop gives it; a Picture cannot. The game
    /// reads its sprite list once at startup, and ClientExtender merges the declared sprites into it when the game
    /// starts.</summary>
    internal const string SpriteFolder = "Art/2DArt/UIImages/InGame/CustomBalance/Shop/";
    private static HashSet<string>? served;

    /// <summary>The sprite declared for the icon at <paramref name="iconPath"/>.</summary>
    internal static string SpriteName(string iconPath)
    {
        string name = iconPath[(iconPath.LastIndexOf('/') + 1)..];
        return SpriteFolder + (name.EndsWith(".dds", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name);
    }

    /// <summary>The shop sprites in the sprite list the game read at startup, read once: a frame given a sprite the game
    /// does not know draws nothing (and a <c>.ui</c> naming one crashes), so the shop shows pictures for the others.</summary>
    internal static IReadOnlySet<string> ServedSprites(IClientContext context)
    {
        if (served is not null) return served;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (context.Game.Files.ReadAllBytes("art/uiimages1.txt") is { Length: > 1 } bytes)
            {
                // UTF-16LE, with or without a byte order mark.
                string list = bytes[0] == 0xFF && bytes[1] == 0xFE
                    ? System.Text.Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2)
                    : System.Text.Encoding.Unicode.GetString(bytes);
                string marker = "\"" + SpriteFolder;
                for (int at = list.IndexOf(marker, StringComparison.OrdinalIgnoreCase); at >= 0;
                     at = list.IndexOf(marker, at + marker.Length, StringComparison.OrdinalIgnoreCase))
                {
                    int end = list.IndexOf('"', at + 1);
                    if (end > at) names.Add(list[(at + 1)..end]);
                }
            }
        }
        catch (Exception e)
        {
            context.Logger.Warn($"Currency icons: cannot read the sprite list ({e.Message}); the shop shows pictures.");
        }
        context.Logger.Info($"Currency icons: the game's sprite list has {names.Count} shop sprites.");
        return served = names;
    }

    internal static void Register(IClientContext context)
    {
        foreach (var family in CurrencyCrafting.Families)
            RegisterRanks(context, $"Art/2DItems/Currency/{family.IconFile ?? family.StockId}.dds",
                rank => CurrencyCrafting.VariantId(family, rank)[CurrencyCrafting.CurrencyPath.Length..], fallback: false, tint: 0);
        // Ranked essences (January 2): the stock essence art with the rank halo; served without the numeral if the art
        // cannot be drawn, since their datpatch rows point at these files only.
        foreach (var family in CurrencyCrafting.EssenceFamilies)
            RegisterRanks(context, $"Art/2DItems/Currency/{family.IconFile}.dds",
                rank => CurrencyCrafting.EssenceVariantId(family, rank)[CurrencyCrafting.CurrencyPath.Length..], fallback: true, tint: 0);
        // Ranked synthesis orbs (December 29): Synthesis art that is no inventory item's icon (the Synthesiser for
        // Synthesis, the Synthesis pet's light for Recollection; the medallion and stabiliser first used were unreadable). Their datpatch rows point at these files
        // only, so an icon that cannot be drawn is served without its numeral rather than left missing. That art is a
        // 156-pixel, two-cell hideout picture the game shrank into one cell, blurry and dark (owner: low quality, both
        // families looked alike): it is redrawn as an 80-pixel currency icon, brighter and sharper, inset so the rank
        // halo shows around it.
        foreach (var family in CurrencyCrafting.SynthesisOrbFamilies)
            RegisterRanks(context, family.StockIcon, rank => family.Key + rank, fallback: true, tint: 0, asCurrency: true);
    }

    private static void RegisterRanks(IClientContext context, string stockPath, Func<int, string> idOf, bool fallback, float tint,
        bool asCurrency = false)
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
        if (drawable && asCurrency && width != CurrencySize)
        {
            stock = AsCurrencyIcon(stock, width, height);
            (width, height, mips) = (CurrencySize, CurrencySize, CurrencyMips);
        }
        for (int rank = 1; rank <= CurrencyCrafting.RankNames.Length; rank++)
        {
            byte[] dds = stock;
            if (drawable)
            {
                dds = BuildDds(stock, width, height, mips, Colours[rank - 1], CurrencyCrafting.RankNames[rank - 1], tint);
            }
            context.TrackDisposable(files.RegisterVirtualFile(Folder + idOf(rank) + ".dds", dds, priority: 50));
            if (drawable) Drawn[Folder + idOf(rank) + ".dds"] = dds;
        }
    }

    /// <summary>The icon at <paramref name="path"/> (one of ours, or a stock RGBA8 one) redrawn square at
    /// <paramref name="pixels"/> pixels, served at a virtual path made once per size; the path itself when it cannot be
    /// redrawn.</summary>
    internal static string AtSize(IClientContext context, string path, int pixels)
    {
        if (Sized.TryGetValue((path, pixels), out var made)) return made.Path;
        if (!Drawn.TryGetValue(path, out var dds))
        {
            try { dds = context.Game.Files.ReadStockGameFile(path); }
            catch (Exception) { dds = null; }
            if (dds is null || !TryReadRgba8(dds, out _, out _, out _)) return path;
            Drawn[path] = dds;
        }
        if (!TryReadRgba8(dds, out int width, out int height, out _)) return path;
        var top = dds.AsSpan(HeaderSize, width * height * 4).ToArray();
        // Bilinear down to half the size (a box average at ratios under 2 keeps one source pixel here and two there).
        var level = pixels * 2 >= width && pixels * 2 >= height
            ? Resample(top, width, height, pixels, pixels)
            : Downsample(top, width, height, pixels, pixels);
        int mips = 1;
        while ((pixels >> mips) > 0) mips++;
        var result = new byte[HeaderSize + MipBytes(pixels, pixels, mips)];
        Buffer.BlockCopy(dds, 0, result, 0, HeaderSize);
        BitConverter.GetBytes(pixels).CopyTo(result, 12);
        BitConverter.GetBytes(pixels).CopyTo(result, 16);
        BitConverter.GetBytes(pixels * 4).CopyTo(result, 20);
        BitConverter.GetBytes(mips).CopyTo(result, 28);
        int offset = HeaderSize, size = pixels;
        for (int i = 0; i < mips; i++)
        {
            Buffer.BlockCopy(level, 0, result, offset, level.Length);
            offset += level.Length;
            int next = Math.Max(1, size >> 1);
            if (i + 1 < mips) level = Downsample(level, size, size, next, next);
            size = next;
        }
        string name = path[(path.LastIndexOf('/') + 1)..];
        if (name.EndsWith(".dds", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        string sizedPath = $"{Folder}Sized/{name}_{pixels}.dds";
        Sized[(path, pixels)] = (sizedPath, context.Game.Files.RegisterVirtualFile(sizedPath, result, priority: 50));
        return sizedPath;
    }

    /// <summary>Drops the redrawn icons of the sizes <paramref name="keep"/> refuses.</summary>
    internal static void ReleaseSizes(Func<int, bool> keep)
    {
        foreach (var key in new List<(string Path, int Pixels)>(Sized.Keys))
        {
            if (keep(key.Pixels)) continue;
            try { Sized[key].File.Dispose(); }
            catch (Exception) { }
            Sized.Remove(key);
        }
    }

    /// <summary>Bilinear resampling (premultiplied pixels blend as they are).</summary>
    private static byte[] Resample(byte[] src, int w, int h, int nw, int nh)
    {
        var dst = new byte[nw * nh * 4];
        for (int y = 0; y < nh; y++)
        {
            float sy = Math.Clamp((y + 0.5f) * h / nh - 0.5f, 0, h - 1);
            int y0 = (int)sy, y1 = Math.Min(y0 + 1, h - 1);
            float fy = sy - y0;
            for (int x = 0; x < nw; x++)
            {
                float sx = Math.Clamp((x + 0.5f) * w / nw - 0.5f, 0, w - 1);
                int x0 = (int)sx, x1 = Math.Min(x0 + 1, w - 1);
                float fx = sx - x0;
                for (int c = 0; c < 4; c++)
                {
                    float top = src[(y0 * w + x0) * 4 + c] * (1 - fx) + src[(y0 * w + x1) * 4 + c] * fx;
                    float bottom = src[(y1 * w + x0) * 4 + c] * (1 - fx) + src[(y1 * w + x1) * 4 + c] * fx;
                    dst[(y * nw + x) * 4 + c] = (byte)Math.Clamp(MathF.Round(top * (1 - fy) + bottom * fy), 0, 255);
                }
            }
        }
        return dst;
    }

    private const int CurrencySize = 80, CurrencyMips = 7;
    /// <summary>The art's share of the icon: the rest is room for the halo.</summary>
    private const float ArtShare = 0.94f;

    /// <summary>A stock-sized currency icon (80 pixels, 7 levels) from bigger art: each level is the art's top level
    /// averaged down to that size, inset, brightened (gamma 0.8, saturation +25%) and sharpened (unsharp mask).</summary>
    private static byte[] AsCurrencyIcon(byte[] stock, int width, int height)
    {
        var dds = new byte[HeaderSize + MipBytes(CurrencySize, CurrencySize, CurrencyMips)];
        Buffer.BlockCopy(stock, 0, dds, 0, HeaderSize);
        BitConverter.GetBytes(CurrencySize).CopyTo(dds, 12);
        BitConverter.GetBytes(CurrencySize).CopyTo(dds, 16);
        BitConverter.GetBytes(CurrencySize * 4).CopyTo(dds, 20);
        BitConverter.GetBytes(CurrencyMips).CopyTo(dds, 28);
        var top = Cropped(stock.AsSpan(HeaderSize, width * height * 4).ToArray(), ref width, ref height);
        int offset = HeaderSize;
        for (int level = 0; level < CurrencyMips; level++)
        {
            int size = Math.Max(1, CurrencySize >> level);
            int art = Math.Max(1, (int)MathF.Round(size * ArtShare)), pad = (size - art) / 2;
            var small = Enhance(Downsample(top, width, height, art, art), art, art);
            for (int y = 0; y < art; y++)
                Buffer.BlockCopy(small, y * art * 4, dds, offset + ((y + pad) * size + pad) * 4, art * 4);
            offset += size * size * 4;
        }
        return dds;
    }

    /// <summary>The art cut to the square around its visible pixels (alpha above 10%): the pictures have wide empty
    /// margins, and drawn small they filled half their cell (owner, December 29).</summary>
    private static byte[] Cropped(byte[] src, ref int w, ref int h)
    {
        int x0 = w, y0 = h, x1 = -1, y1 = -1;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (src[(y * w + x) * 4 + 3] > 25) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
        if (x1 < 0) return src;
        int side = Math.Max(x1 - x0 + 1, y1 - y0 + 1);
        int cx = (x0 + x1 + 1) / 2, cy = (y0 + y1 + 1) / 2, left = cx - side / 2, topY = cy - side / 2;
        var dst = new byte[side * side * 4];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int sx = left + x, sy = topY + y;
                if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                Buffer.BlockCopy(src, (sy * w + sx) * 4, dst, (y * side + x) * 4, 4);
            }
        w = h = side;
        return dst;
    }

    private static byte[] Enhance(byte[] src, int w, int h)
    {
        int n = w * h;
        var col = new float[n * 3];
        for (int i = 0; i < n; i++)
        {
            float a = src[i * 4 + 3] / 255f;
            for (int k = 0; k < 3; k++)
                col[i * 3 + k] = a > 0 ? MathF.Pow(Math.Min(1f, src[i * 4 + k] / 255f / a), 0.7f) : 0;
            float lum = 0.3f * col[i * 3] + 0.59f * col[i * 3 + 1] + 0.11f * col[i * 3 + 2];
            for (int k = 0; k < 3; k++) col[i * 3 + k] = lum + (col[i * 3 + k] - lum) * 1.25f;
        }
        var dst = new byte[n * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float a = src[i * 4 + 3] / 255f;
                for (int k = 0; k < 3; k++)
                {
                    float sum = 0; int count = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                            sum += col[(yy * w + xx) * 3 + k]; count++;
                        }
                    float v = col[i * 3 + k], sharp = w >= 16 ? v + 0.6f * (v - sum / count) : v;
                    dst[i * 4 + k] = (byte)Math.Clamp(MathF.Round(Math.Clamp(sharp, 0, 1) * a * 255), 0, 255);
                }
                dst[i * 4 + 3] = src[i * 4 + 3];
            }
        return dst;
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
        if (width is <= 0 or > 512 || height is <= 0 or > 512) return false;
        // Only the levels the file really holds (the header keeps its own count; missing levels are averaged).
        while (mips > 1 && dds.Length < HeaderSize + MipBytes(width, height, mips)) mips--;
        return dds.Length >= HeaderSize + width * height * 4;
    }

    private static int MipBytes(int width, int height, int mips)
    {
        int total = 0;
        for (int level = 0; level < mips; level++)
            total += Math.Max(1, width >> level) * Math.Max(1, height >> level) * 4;
        return total;
    }

    /// <summary>Keeps the stock header (same size, format and mip count) and draws the rank on each of the stock's own mip
    /// levels (December 29: rebuilding the small levels by averaging the big one made the icons blurry next to stock
    /// ones; the game shows those small levels in the inventory). Levels under 16 pixels are averaged from the level above.</summary>
    private static byte[] BuildDds(byte[] stock, int width, int height, int mips, (float R, float G, float B) col, string numeral,
        float tint)
    {
        int levels = Math.Max(mips, Math.Max(1, BitConverter.ToInt32(stock, 28)));
        var dds = new byte[HeaderSize + MipBytes(width, height, levels)];
        Buffer.BlockCopy(stock, 0, dds, 0, HeaderSize);
        int offset = HeaderSize;
        byte[]? previous = null;
        int pw = 0, ph = 0;
        for (int level = 0; level < levels; level++)
        {
            int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
            byte[] pixels = level == 0 || (level < mips && Math.Min(w, h) >= 16)
                ? Compose(stock.AsSpan(offset, w * h * 4), w, h, col, numeral, tint)
                : Downsample(previous!, pw, ph, w, h);
            Buffer.BlockCopy(pixels, 0, dds, offset, pixels.Length);
            offset += pixels.Length;
            (previous, pw, ph) = (pixels, w, h);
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
    private static byte[] Compose(ReadOnlySpan<byte> src, int w, int h, (float R, float G, float B) col, string numeral,
        float tint)
    {
        var px = new float[w * h * 4];
        for (int i = 0; i < px.Length; i++) px[i] = src[i] / 255f;
        float[] c = [col.R, col.G, col.B];
        // Tint (premultiplied): the art's brightness in the rank colour, mixed in.
        if (tint > 0)
            for (int i = 0; i < px.Length; i += 4)
            {
                float lum = 0.3f * px[i] + 0.59f * px[i + 1] + 0.11f * px[i + 2];
                for (int k = 0; k < 3; k++) px[i + k] = px[i + k] * (1 - tint) + Math.Min(px[i + 3], lum * 1.25f * c[k]) * tint;
            }
        var alpha = new float[w * h];
        for (int i = 0; i < w * h; i++) alpha[i] = px[i * 4 + 3];
        // Halo: the orb's alpha, dilated and blurred, in the rank colour behind the orb (radii follow the level's size).
        float size = h / 80f;
        int r = Math.Max(1, (int)MathF.Round(3 * size)), r2 = Math.Max(1, (int)MathF.Round(2 * size));
        var glow = Blur(Blur(Dilate(alpha, w, h, r), w, h, r), w, h, r2);
        for (int i = 0; i < w * h; i++)
        {
            float ga = Math.Min(1f, glow[i]) * 0.75f, oa = px[i * 4 + 3];
            for (int k = 0; k < 3; k++) px[i * 4 + k] += c[k] * ga * (1 - oa);
            px[i * 4 + 3] = oa + ga * (1 - oa);
        }
        // Numeral: straight strokes in the bottom-right corner, a dark outline then the rank colour.
        float scale = h / 80f;
        // Small mip levels keep a stroke at least about 2 pixels wide, or the numeral fades out.
        float stroke = Math.Max(1.7f * scale, 1.15f), outline = Math.Max(3.4f * scale, stroke + 0.9f);
        var strokes = NumeralStrokes(numeral, w - 4 * scale, h - 4 * scale, 20f * scale, scale, 2 * outline);
        float[] dark = [0.04f, 0.04f, 0.04f];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = float.MaxValue;
                foreach (var (ax, ay, bx, by) in strokes) d = Math.Min(d, SegDist(x + 0.5f, y + 0.5f, ax, ay, bx, by));
                int i = (y * w + x) * 4;
                Over(px, i, dark, Math.Clamp(outline - d, 0, 1) * 0.95f);
                Over(px, i, c, Math.Clamp(stroke - d, 0, 1));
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
        float scale, float minGap)
    {
        // The strokes of II/III/IV stay apart: the gap is wider than a stroke with its outline (December 29: III read as
        // one thick bar).
        float top = bottom - height, gap = Math.Max(7f * scale, minGap), vHalf = 6f * scale, total = 0;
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
