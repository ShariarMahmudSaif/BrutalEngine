using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// CLAHE — Contrast Limited Adaptive Histogram Equalization.
/// The "Anti-Fog" filter: pulls details out of dark shadows without blowing out highlights.
/// Works by applying histogram equalization to local tiles and interpolating.
/// Parameters: "tileSize" (int, 32), "clipLimit" (float, 2.0)
/// </summary>
public sealed class ClaheFilter : IImageFilter
{
    public string Name => "CLAHE";
    public string Category => "Visibility";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int tileSize = GetInt(parameters, "tileSize", 32);
        float clipLimit = GetFloat(parameters, "clipLimit", 2.0f);
        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;

        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            int tilesX = (w + tileSize - 1) / tileSize;
            int tilesY = (h + tileSize - 1) / tileSize;

            // Build per-tile CDF lookup tables
            byte[,,] tileLut = new byte[tilesY, tilesX, 256];

            for (int ty = 0; ty < tilesY; ty++)
            {
                for (int tx = 0; tx < tilesX; tx++)
                {
                    int x0 = tx * tileSize, y0 = ty * tileSize;
                    int x1 = Math.Min(x0 + tileSize, w), y1 = Math.Min(y0 + tileSize, h);
                    int tilePixels = (x1 - x0) * (y1 - y0);

                    int[] hist = new int[256];
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            int off = (y * w + x) * bpp;
                            int lum = (int)(0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2]);
                            hist[Math.Clamp(lum, 0, 255)]++;
                        }

                    // Clip histogram
                    int clipCount = (int)(clipLimit * tilePixels / 256f);
                    int excess = 0;
                    for (int i = 0; i < 256; i++)
                    {
                        if (hist[i] > clipCount) { excess += hist[i] - clipCount; hist[i] = clipCount; }
                    }
                    int redistrib = excess / 256;
                    for (int i = 0; i < 256; i++) hist[i] += redistrib;

                    // Build CDF
                    int[] cdf = new int[256];
                    cdf[0] = hist[0];
                    for (int i = 1; i < 256; i++) cdf[i] = cdf[i - 1] + hist[i];

                    int cdfMin = 0;
                    for (int i = 0; i < 256; i++) if (cdf[i] > 0) { cdfMin = cdf[i]; break; }

                    float denom = Math.Max(tilePixels - cdfMin, 1);
                    for (int i = 0; i < 256; i++)
                        tileLut[ty, tx, i] = (byte)Math.Clamp((int)((cdf[i] - cdfMin) / denom * 255f), 0, 255);
                }
            }

            // Apply with bilinear interpolation between tiles
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int off = (y * w + x) * bpp;
                    int lum = (int)(0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2]);
                    lum = Math.Clamp(lum, 0, 255);

                    // Find surrounding tiles
                    float fx = (float)x / tileSize - 0.5f;
                    float fy = (float)y / tileSize - 0.5f;
                    int tx0 = Math.Clamp((int)fx, 0, tilesX - 1);
                    int ty0 = Math.Clamp((int)fy, 0, tilesY - 1);
                    int tx1 = Math.Min(tx0 + 1, tilesX - 1);
                    int ty1 = Math.Min(ty0 + 1, tilesY - 1);
                    float ax = fx - tx0; ax = Math.Clamp(ax, 0, 1);
                    float ay = fy - ty0; ay = Math.Clamp(ay, 0, 1);

                    float v00 = tileLut[ty0, tx0, lum];
                    float v10 = tileLut[ty0, tx1, lum];
                    float v01 = tileLut[ty1, tx0, lum];
                    float v11 = tileLut[ty1, tx1, lum];
                    float mapped = v00 * (1 - ax) * (1 - ay) + v10 * ax * (1 - ay) + v01 * (1 - ax) * ay + v11 * ax * ay;

                    float scale = lum > 0 ? mapped / lum : 1f;
                    dstPtr[off] = (byte)Math.Clamp((int)(srcPtr[off] * scale), 0, 255);
                    dstPtr[off + 1] = (byte)Math.Clamp((int)(srcPtr[off + 1] * scale), 0, 255);
                    dstPtr[off + 2] = (byte)Math.Clamp((int)(srcPtr[off + 2] * scale), 0, 255);
                    if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
                }
            }
        }
        return result;
    }

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { int i => i, float f => (int)f, double d => (int)d, string s when int.TryParse(s, out var pi) => pi, _ => def };
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}
