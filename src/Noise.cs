using System;

namespace WildFauna
{
    /// <summary>
    /// Managed 2D gradient noise (0..1, like Mathf.PerlinNoise) - thread-safe, so the procedural bodies and their
    /// textures can be computed on worker threads.
    /// </summary>
    internal static class Noise
    {
        private static readonly int[] Perm = Build();

        private static int[] Build()
        {
            var p = new int[512]; var b = new int[256]; var r = new Random(1337);
            for (int i = 0; i < 256; i++) b[i] = i;
            for (int i = 255; i > 0; i--) { int j = r.Next(i + 1); int t = b[i]; b[i] = b[j]; b[j] = t; }
            for (int i = 0; i < 512; i++) p[i] = b[i & 255];
            return p;
        }

        private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        private static float Grad(int h, float x, float y)
        {
            switch (h & 7)
            {
                case 0: return x + y; case 1: return -x + y; case 2: return x - y; case 3: return -x - y;
                case 4: return x; case 5: return -x; case 6: return y; default: return -y;
            }
        }

        internal static float Perlin(float x, float y)
        {
            float fx = (float)Math.Floor(x), fy = (float)Math.Floor(y);
            int xi = (int)fx & 255, yi = (int)fy & 255;
            float xf = x - fx, yf = y - fy, u = Fade(xf), v = Fade(yf);
            int aa = Perm[Perm[xi] + yi], ab = Perm[Perm[xi] + yi + 1], ba = Perm[Perm[xi + 1] + yi], bb = Perm[Perm[xi + 1] + yi + 1];
            float x1 = Grad(aa, xf, yf) + (Grad(ba, xf - 1f, yf) - Grad(aa, xf, yf)) * u;
            float x2 = Grad(ab, xf, yf - 1f) + (Grad(bb, xf - 1f, yf - 1f) - Grad(ab, xf, yf - 1f)) * u;
            float n = (x1 + (x2 - x1) * v) * 0.5f + 0.5f;
            return n < 0f ? 0f : n > 1f ? 1f : n;
        }
    }
}
