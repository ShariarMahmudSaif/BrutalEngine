using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Non-Local Means Denoising — cleans up grainy high-ISO photos
/// taken in low-light maintenance tunnels.
/// Searches surrounding patches for similar structure and averages them.
/// Parameters: "strength" (float, 10), "searchWindow" (int, 11), "patchSize" (int, 5)
/// </summary>
public sealed class NlMeansDenoiseFilter : IImageFilter
{
    public string Name => "NLMeansDenoise";
    public string Category => "Visibility";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float strength = GetFloat(parameters, "strength", 10f);
        int searchWindow = GetInt(parameters, "searchWindow", 11);
        int patchSize = GetInt(parameters, "patchSize", 5);
        float h2 = strength * strength;

        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;
        int halfSearch = searchWindow / 2;
        int halfPatch = patchSize / 2;

        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sumR = 0, sumG = 0, sumB = 0, sumWeight = 0;

                    for (int dy = -halfSearch; dy <= halfSearch; dy++)
                    {
                        for (int dx = -halfSearch; dx <= halfSearch; dx++)
                        {
                            int ny = y + dy, nx = x + dx;
                            if (ny < 0 || ny >= h || nx < 0 || nx >= w) continue;

                            // Compute patch distance
                            float dist = 0;
                            int patchCount = 0;
                            for (int py = -halfPatch; py <= halfPatch; py++)
                            {
                                for (int px = -halfPatch; px <= halfPatch; px++)
                                {
                                    int sy = y + py, sx = x + px;
                                    int ty = ny + py, tx = nx + px;
                                    if (sy < 0 || sy >= h || sx < 0 || sx >= w) continue;
                                    if (ty < 0 || ty >= h || tx < 0 || tx >= w) continue;

                                    int sOff = (sy * w + sx) * bpp;
                                    int tOff = (ty * w + tx) * bpp;
                                    float dr = srcPtr[sOff] - srcPtr[tOff];
                                    float dg = srcPtr[sOff + 1] - srcPtr[tOff + 1];
                                    float db = srcPtr[sOff + 2] - srcPtr[tOff + 2];
                                    dist += dr * dr + dg * dg + db * db;
                                    patchCount++;
                                }
                            }
                            dist /= Math.Max(patchCount * 3, 1);

                            float weight = MathF.Exp(-dist / h2);
                            int nOff = (ny * w + nx) * bpp;
                            sumR += weight * srcPtr[nOff];
                            sumG += weight * srcPtr[nOff + 1];
                            sumB += weight * srcPtr[nOff + 2];
                            sumWeight += weight;
                        }
                    }

                    int off = (y * w + x) * bpp;
                    sumWeight = Math.Max(sumWeight, 1e-6f);
                    dstPtr[off] = (byte)Math.Clamp((int)(sumR / sumWeight), 0, 255);
                    dstPtr[off + 1] = (byte)Math.Clamp((int)(sumG / sumWeight), 0, 255);
                    dstPtr[off + 2] = (byte)Math.Clamp((int)(sumB / sumWeight), 0, 255);
                    if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
                }
            }
        }
        return result;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { int i => i, float f => (int)f, double d => (int)d, string s when int.TryParse(s, out var pi) => pi, _ => def };
    }
}
