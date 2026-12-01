using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace WildFauna.Preview
{
    /// <summary>Tiny software rasteriser: textured, lit triangles with a z-buffer, 3x supersampled, PNG output.</summary>
    internal class Image
    {
        public readonly int W, H;
        public readonly float[] R, G, B, Z;
        public Image(int w, int h, Color bgTop, Color bgBottom)
        {
            W = w; H = h; R = new float[w * h]; G = new float[w * h]; B = new float[w * h]; Z = new float[w * h];
            for (int y = 0; y < h; y++)
            {
                var c = Color.Lerp(bgTop, bgBottom, y / (float)h);
                for (int x = 0; x < w; x++) { int i = y * w + x; R[i] = c.r; G[i] = c.g; B[i] = c.b; Z[i] = float.MaxValue; }
            }
        }

        public void Save(string path, int down)
        {
            int w = W / down, h = H / down;
            var raw = new byte[h * (w * 3 + 1)];
            for (int y = 0; y < h; y++)
            {
                raw[y * (w * 3 + 1)] = 0;
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int dy = 0; dy < down; dy++)
                        for (int dx = 0; dx < down; dx++) { int i = (y * down + dy) * W + x * down + dx; r += R[i]; g += G[i]; b += B[i]; }
                    float n = down * down;
                    int o = y * (w * 3 + 1) + 1 + x * 3;
                    raw[o] = Gamma(r / n); raw[o + 1] = Gamma(g / n); raw[o + 2] = Gamma(b / n);
                }
            }
            Png.Write(path, w, h, raw);
        }

        private static byte Gamma(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(Mathf.Clamp01(v), 1f / 2.2f) * 255f), 0, 255);
    }

    internal class Camera
    {
        public Vector3 Pos, Fwd, Right, Up;
        public float Fov = 30f;
        public int W, H;
        public static Camera Look(Vector3 from, Vector3 at, int w, int h, float fov)
        {
            var c = new Camera { Pos = from, Fwd = (at - from).normalized, W = w, H = h, Fov = fov };
            c.Right = Vector3.Cross(Vector3.up, c.Fwd).normalized;
            c.Up = Vector3.Cross(c.Fwd, c.Right);
            return c;
        }
        /// <summary>Screen x, y (pixels, y down) and view depth.</summary>
        public Vector3 Project(Vector3 p)
        {
            var d = p - Pos;
            float z = Vector3.Dot(d, Fwd);
            float f = H * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            return new Vector3(W * 0.5f + Vector3.Dot(d, Right) * f / z, H * 0.5f - Vector3.Dot(d, Up) * f / z, z);
        }
    }

    internal class Lighting
    {
        public Vector3 SunDir = new Vector3(-0.45f, 0.75f, 0.35f).normalized;   // towards the sun
        public Color Sun = new Color(1.05f, 0.98f, 0.88f);
        public Color Sky = new Color(0.42f, 0.46f, 0.52f), Ground = new Color(0.2f, 0.19f, 0.17f);
        public float Exposure = 1.0f;
        public Color Shade(Vector3 n, Color albedo)
        {
            float ndl = Mathf.Max(0f, Vector3.Dot(n, SunDir));
            float hemi = n.y * 0.5f + 0.5f;
            var amb = Color.Lerp(Ground, Sky, hemi);
            var c = albedo * (Sun * ndl + amb) * Exposure;
            return c;
        }
    }

    internal static class Raster
    {
        internal class Model
        {
            public Vector3[] V, N; public Vector2[] UV; public int[] T; public Texture2D Tex; public Color Flat = Color.white;
        }

        // the creature shader renders with Cull Off; WF_CULL=1 shows back-facing triangles as holes (winding check)
        public static bool Cull = Environment.GetEnvironmentVariable("WF_CULL") == "1";
        public static void Draw(Image img, Camera cam, Lighting light, Model m, float shadowY = float.NaN)
        {
            var sv = new Vector3[m.V.Length];
            for (int i = 0; i < m.V.Length; i++) sv[i] = cam.Project(m.V[i]);
            for (int t = 0; t < m.T.Length; t += 3)
            {
                int a = m.T[t], b = m.T[t + 1], c = m.T[t + 2];
                // back-face culling like the game (front = cross(b - a, c - a) towards the viewer)
                if (Cull && Vector3.Dot(Vector3.Cross(m.V[b] - m.V[a], m.V[c] - m.V[a]), cam.Pos - m.V[a]) < 0f) continue;
                Tri(img, cam, light, m, sv[a], sv[b], sv[c], a, b, c);
            }
        }

        private static void Tri(Image img, Camera cam, Lighting light, Model m, Vector3 p0, Vector3 p1, Vector3 p2, int i0, int i1, int i2)
        {
            if (p0.z <= 0.01f || p1.z <= 0.01f || p2.z <= 0.01f) return;
            float area = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(area) < 1e-8f) return;
            // two-sided (ear shells): draw both orientations, flip the normal for back faces
            bool back = area > 0f;   // y down: clockwise in screen = front in Unity convention
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(p0.x, Math.Min(p1.x, p2.x))));
            int maxX = Math.Min(img.W - 1, (int)Math.Ceiling(Math.Max(p0.x, Math.Max(p1.x, p2.x))));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(p0.y, Math.Min(p1.y, p2.y))));
            int maxY = Math.Min(img.H - 1, (int)Math.Ceiling(Math.Max(p0.y, Math.Max(p1.y, p2.y))));
            if (minX > maxX || minY > maxY) return;
            float iz0 = 1f / p0.z, iz1 = 1f / p1.z, iz2 = 1f / p2.z;
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((p1.x - px) * (p2.y - py) - (p2.x - px) * (p1.y - py)) / area;
                    float w1 = ((p2.x - px) * (p0.y - py) - (p0.x - px) * (p2.y - py)) / area;
                    float w2 = 1f - w0 - w1;
                    if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                    // perspective-correct interpolation
                    float iz = w0 * iz0 + w1 * iz1 + w2 * iz2; float z = 1f / iz;
                    int idx = y * img.W + x;
                    if (z >= img.Z[idx]) continue;
                    float a0 = w0 * iz0 * z, a1 = w1 * iz1 * z, a2 = w2 * iz2 * z;
                    var n = (m.N[i0] * a0 + m.N[i1] * a1 + m.N[i2] * a2).normalized;
                    var wp = m.V[i0] * a0 + m.V[i1] * a1 + m.V[i2] * a2;
                    if (Vector3.Dot(n, cam.Pos - wp) < 0f) n = -n;   // seen from inside (thin shells)
                    Color albedo = m.Flat;
                    if (m.Tex != null)
                    {
                        var uv = m.UV[i0] * a0 + m.UV[i1] * a1 + m.UV[i2] * a2;
                        albedo = Sample(m.Tex, uv);
                        if (albedo.a < 0.5f) continue;   // alpha cutout like the creature shader
                    }
                    var col = light.Shade(n, albedo);
                    img.Z[idx] = z; img.R[idx] = col.r; img.G[idx] = col.g; img.B[idx] = col.b;
                }
        }

        private static Color Sample(Texture2D t, Vector2 uv)
        {
            float fx = uv.x * t.width - 0.5f, fy = uv.y * t.height - 0.5f;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy); float tx = fx - x0, ty = fy - y0;
            Color P(int x, int y) => t.Pixels[Mathf.Clamp(y, 0, t.height - 1) * t.width + Mathf.Clamp(x, 0, t.width - 1)];
            var c = Color.Lerp(Color.Lerp(P(x0, y0), P(x0 + 1, y0), tx), Color.Lerp(P(x0, y0 + 1), P(x0 + 1, y0 + 1), tx), ty);
            // texture is sRGB: to linear
            return new Color(Mathf.Pow(c.r, 2.2f), Mathf.Pow(c.g, 2.2f), Mathf.Pow(c.b, 2.2f), c.a);
        }

        /// <summary>Soft contact shadow on the ground plane: darkens background pixels under the model.</summary>
        public static void GroundShadow(Image img, Camera cam, Model m, float groundY, Vector3 lightDir)
        {
            var mask = new float[img.W * img.H];
            for (int t = 0; t < m.T.Length; t += 3)
            {
                var q = new Vector3[3];
                for (int k = 0; k < 3; k++)
                {
                    var v = m.V[m.T[t + k]];
                    float h = v.y - groundY;
                    var g = new Vector3(v.x - lightDir.x / Mathf.Max(0.2f, lightDir.y) * h, groundY, v.z - lightDir.z / Mathf.Max(0.2f, lightDir.y) * h);
                    q[k] = cam.Project(g);
                }
                Fill(mask, img.W, img.H, q[0], q[1], q[2]);
            }
            // blur a little and apply where nothing is drawn
            var blurred = Blur(mask, img.W, img.H, Math.Max(1, img.W / 300));
            for (int i = 0; i < mask.Length; i++)
                if (img.Z[i] == float.MaxValue)
                {
                    float k = 1f - 0.55f * Mathf.Clamp01(blurred[i]);
                    img.R[i] *= k; img.G[i] *= k; img.B[i] *= k;
                }
        }

        private static void Fill(float[] mask, int W, int H, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            float area = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(area) < 1e-8f) return;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(p0.x, Math.Min(p1.x, p2.x)))), maxX = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(p0.x, Math.Max(p1.x, p2.x))));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(p0.y, Math.Min(p1.y, p2.y)))), maxY = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(p0.y, Math.Max(p1.y, p2.y))));
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((p1.x - px) * (p2.y - py) - (p2.x - px) * (p1.y - py)) / area;
                    float w1 = ((p2.x - px) * (p0.y - py) - (p0.x - px) * (p2.y - py)) / area;
                    if (w0 < 0f || w1 < 0f || 1f - w0 - w1 < 0f) continue;
                    mask[y * W + x] = 1f;
                }
        }

        private static float[] Blur(float[] src, int W, int H, int r)
        {
            var tmp = new float[src.Length]; var dst = new float[src.Length];
            for (int y = 0; y < H; y++)
            {
                float acc = 0; int n = 0;
                for (int x = -r; x < W; x++)
                {
                    if (x + r < W) { acc += src[y * W + x + r]; n++; }
                    if (x - r - 1 >= 0) { acc -= src[y * W + x - r - 1]; n--; }
                    if (x >= 0) tmp[y * W + x] = acc / Math.Max(1, n);
                }
            }
            for (int x = 0; x < W; x++)
            {
                float acc = 0; int n = 0;
                for (int y = -r; y < H; y++)
                {
                    if (y + r < H) { acc += tmp[(y + r) * W + x]; n++; }
                    if (y - r - 1 >= 0) { acc -= tmp[(y - r - 1) * W + x]; n--; }
                    if (y >= 0) dst[y * W + x] = acc / Math.Max(1, n);
                }
            }
            return dst;
        }
    }

    internal static class Png
    {
        public static void Write(string path, int w, int h, byte[] raw)
        {
            using var fs = File.Create(path);
            fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var ihdr = new byte[13];
            BE(ihdr, 0, w); BE(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 2; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
            Chunk(fs, "IHDR", ihdr);
            using (var ms = new MemoryStream())
            {
                using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true)) z.Write(raw);
                Chunk(fs, "IDAT", ms.ToArray());
            }
            Chunk(fs, "IEND", new byte[0]);
        }
        private static void BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }
        private static void Chunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4]; BE(len, 0, data.Length); s.Write(len);
            var td = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) td[i] = (byte)type[i];
            Buffer.BlockCopy(data, 0, td, 4, data.Length);
            s.Write(td);
            var crc = new byte[4]; BE(crc, 0, (int)Crc(td)); s.Write(crc);
        }
        private static uint[] _table;
        private static uint Crc(byte[] d)
        {
            if (_table == null)
            {
                _table = new uint[256];
                for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; _table[n] = c; }
            }
            uint crc = 0xFFFFFFFFu;
            foreach (var b in d) crc = _table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }
    }
}
