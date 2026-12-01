using System;
using System.Collections.Generic;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Procedural coat painter. Builds a brand-new albedo texture for a creature: the colours and patterns come from a
    /// <see cref="Coat"/>, only the luminance (fur strokes, shading) of the vanilla texture is kept as detail.
    ///
    /// For readable meshes the painter skins every vertex into the prefab's rest pose, derives anatomical regions
    /// (belly, chest, muzzle, lower legs, ears, tail, back) from bone weights, positions and normals, and rasterises the
    /// triangles in UV space so patterns (socks, masks, tail rings, spots, stripes) land on the right body part.
    /// Non-readable meshes get a uniform recolour.
    /// </summary>
    internal static class CoatPainter
    {
        private static readonly Dictionary<Texture, Texture2D> Readables = new Dictionary<Texture, Texture2D>();
        private const int MaxSize = 1024;

        // ------------------------------------------------------------------ texture helpers

        /// <summary>CPU-readable copy of any (also compressed / non-readable) texture, scaled down to MaxSize.</summary>
        internal static Texture2D Readable(Texture src, int maxSize = MaxSize)
        {
            if (src == null) return null;
            if (Readables.TryGetValue(src, out var cached) && cached != null && cached.width <= maxSize) return cached;
            int w = src.width, h = src.height;
            while (w > maxSize || h > maxSize) { w /= 2; h /= 2; }
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Readables[src] = tex;
            return tex;
        }

        /// <summary>Frees the CPU copies of vanilla textures once all prefabs are painted.</summary>
        internal static void ClearCache()
        {
            foreach (var t in Readables.Values) if (t != null) UnityEngine.Object.Destroy(t);
            Readables.Clear();
        }

        /// <summary>
        /// Valheim's own albedo textures are authored dark (strong sun and ambient light): real-world coat colours
        /// look washed out next to vanilla animals. Every generated texture is scaled by this factor (calibrated
        /// against the vanilla deer, boar and hare in the same light).
        /// </summary>
        internal static float Albedo = 0.6f;

        internal static Texture2D Finish(Color32[] px, int w, int h, string name, bool albedo = true)
        {
            if (albedo && Albedo != 1f)
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    px[i] = new Color32((byte)(c.r * Albedo), (byte)(c.g * Albedo), (byte)(c.b * Albedo), c.a);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = name, wrapMode = TextureWrapMode.Repeat };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            if (w % 4 == 0 && h % 4 == 0) tex.Compress(true);
            tex.Apply(false, true);
            return tex;
        }

        internal static float Lum(Color32 c) => (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;

        /// <summary>Uniform recolour: target colour with the source's relative brightness as detail.</summary>
        internal static Texture2D Recolor(Texture src, Color target, float detail, string name, int maxSize = MaxSize)
        {
            var r = Readable(src, maxSize);
            if (r == null) return null;
            var px = r.GetPixels32();
            // reference brightness = 65th percentile, not the mean: textures such as Bjørn's have large dark unused
            // areas between the UV islands, and normalising by the mean would make the actual fur far too bright
            var hist = new int[256]; int n = 0;
            foreach (var p in px) { if (p.a > 8) { hist[Mathf.Clamp((int)(Lum(p) * 255f), 0, 255)]++; n++; } }
            float avg = 0.5f;
            if (n > 0)
            {
                int want = (int)(n * 0.65f), acc = 0;
                for (int b = 0; b < 256; b++) { acc += hist[b]; if (acc >= want) { avg = b / 255f; break; } }
            }
            if (avg < 0.02f) avg = 0.02f;
            var outPx = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                float f = Mathf.Clamp(Mathf.Lerp(1f, Lum(px[i]) / avg, detail), 0.25f, 1.8f);
                var c = target * f;
                outPx[i] = new Color32(B(c.r), B(c.g), B(c.b), px[i].a);
            }
            return Finish(outPx, r.width, r.height, name);
        }

        private static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        /// <summary>
        /// Colour-ramp recolour for non-readable meshes: the vanilla texture's large-scale brightness (blurred, so
        /// spots and other small markings disappear) picks a colour on the Dark → Base → Light ramp of the coat;
        /// only a little of the fine fur structure survives, plus procedural agouti ticking. The result no longer
        /// shows the vanilla creature's markings.
        /// </summary>
        internal static Texture2D GradientRecolor(Texture src, Coat coat, string name, int maxSize = MaxSize)
        {
            var r = Readable(src, maxSize);
            if (r == null) return null;
            int w = r.width, h = r.height;
            var px = r.GetPixels32();
            var lum = new float[px.Length];
            var hist = new int[256]; int n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                lum[i] = Lum(px[i]);
                if (px[i].a > 8) { hist[Mathf.Clamp((int)(lum[i] * 255f), 0, 255)]++; n++; }
            }
            float Pct(float q)
            {
                int want = (int)(n * q), acc = 0;
                for (int b = 0; b < 256; b++) { acc += hist[b]; if (acc >= want) return b / 255f; }
                return 1f;
            }
            float p05 = Pct(0.05f), p15 = Pct(0.15f), p95 = Pct(0.95f);
            var mask = new float[px.Length];
            for (int i = 0; i < px.Length; i++) mask[i] = px[i].a > 8 && lum[i] >= p05 ? 1f : 0f;

            int rad = Mathf.Max(2, w / 36);
            var blur = MaskedBlur(lum, mask, w, h, rad);
            blur = MaskedBlur(blur, mask, w, h, rad);

            var outPx = new Color32[px.Length];
            float hfWeight = Mathf.Clamp01(coat.Detail) * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float t = Mathf.Lerp(0.55f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(p15, p95, blur[i])), coat.Contrast);
                    var col = t < 0.55f ? Color.Lerp(coat.Dark, coat.Base, t / 0.55f) : Color.Lerp(coat.Base, coat.Light, (t - 0.55f) / 0.45f);
                    float hf = Mathf.Clamp(lum[i] / Mathf.Max(0.02f, blur[i]), 0.8f, 1.2f);
                    float tick = Hash(x / 2, y / 2) * 0.6f + Hash(x, y) * 0.4f;   // softer grain on small textures
                    float f = Mathf.Lerp(1f, hf, hfWeight) * (1f + (tick - 0.5f) * 0.09f);   // agouti ticking
                    var c = col * f;
                    outPx[i] = new Color32(B(c.r), B(c.g), B(c.b), px[i].a);
                }
            return Finish(outPx, w, h, name);
        }

        private static float[] MaskedBlur(float[] src, float[] mask, int w, int h, int rad)
        {
            var tmp = new float[src.Length]; var dst = new float[src.Length];
            for (int y = 0; y < h; y++)          // horizontal
            {
                float s = 0f, m = 0f;
                for (int x = -rad; x <= rad; x++) { int xi = Mathf.Clamp(x, 0, w - 1); s += src[y * w + xi] * mask[y * w + xi]; m += mask[y * w + xi]; }
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    tmp[i] = m > 0.5f ? s / m : src[i];
                    int xo = Mathf.Clamp(x - rad, 0, w - 1), xn = Mathf.Clamp(x + rad + 1, 0, w - 1);
                    s += src[y * w + xn] * mask[y * w + xn] - src[y * w + xo] * mask[y * w + xo];
                    m += mask[y * w + xn] - mask[y * w + xo];
                }
            }
            for (int x = 0; x < w; x++)          // vertical
            {
                float s = 0f, m = 0f;
                for (int y = -rad; y <= rad; y++) { int yi = Mathf.Clamp(y, 0, h - 1); s += tmp[yi * w + x] * mask[yi * w + x]; m += mask[yi * w + x]; }
                for (int y = 0; y < h; y++)
                {
                    int i = y * w + x;
                    dst[i] = m > 0.5f ? s / m : tmp[i];
                    int yo = Mathf.Clamp(y - rad, 0, h - 1), yn = Mathf.Clamp(y + rad + 1, 0, h - 1);
                    s += tmp[yn * w + x] * mask[yn * w + x] - tmp[yo * w + x] * mask[yo * w + x];
                    m += mask[yn * w + x] - mask[yo * w + x];
                }
            }
            return dst;
        }

        private static float Hash(int x, int y)
        {
            uint hsh = (uint)(x * 374761393 + y * 668265263);
            hsh = (hsh ^ (hsh >> 13)) * 1274126177u;
            return ((hsh ^ (hsh >> 16)) & 0xFFFF) / 65535f;
        }

        // ------------------------------------------------------------------ creature painting

        private enum Grp { Torso, Neck, Head, Ear, UpperLeg, LowerLeg, Tail, Other }

        private static Grp GroupOf(string bone)
        {
            string b = bone.ToLowerInvariant();
            if (b.Contains("tail")) return Grp.Tail;
            if (b.Contains("ear")) return Grp.Ear;
            if (b.Contains("head") || b.Contains("jaw") || b.Contains("eye") || b.Contains("cheek") || b.Contains("tongue") ||
                b.Contains("nose")) return Grp.Head;
            if (b.Contains("neck")) return Grp.Neck;
            if (b.Contains("calf") || b.Contains("horselink") || b.Contains("foot") || b.Contains("toe") || b.Contains("forearm") ||
                b.Contains("hand") || b.Contains("finger") || b.Contains("lowerleg")) return Grp.LowerLeg;
            if (b.Contains("thigh") || b.Contains("upperarm") || b.Contains("upperleg") || b.Contains("shoulder") ||
                b.Contains("clavicle")) return Grp.UpperLeg;
            if (b.Contains("spine") || b.Contains("pelvis") || b.Contains("hip") || b.Contains("chest") || b.Contains("abdomen") ||
                b.Contains("breast") || b == "cg" || b.Contains("cog") || b.Contains("root")) return Grp.Torso;
            return Grp.Other;
        }

        private struct VData
        {
            public Vector3 P, N;          // rest pose, root space (x right, y up, z forward)
            public float Torso, Neck, Head, Ear, Low, Tail, TailT;
        }

        /// <summary>
        /// Paints a new texture for <paramref name="smr"/>'s material slot <paramref name="slot"/>.
        /// <paramref name="root"/> is the creature's root (defines up/forward).
        /// </summary>
        internal static Texture2D PaintCreature(SkinnedMeshRenderer smr, int slot, Material mat, Coat coat, Transform root, string name)
        {
            var src = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : mat.mainTexture;
            var mesh = smr.sharedMesh;
            if (src == null) return null;
            if (mesh == null || !mesh.isReadable)
                return coat.Gradient ? GradientRecolor(src, coat, name) : Recolor(src, coat.Base, coat.Detail, name);

            var readable = Readable(src);
            int w = readable.width, h = readable.height;
            var orig = readable.GetPixels32();

            // ---- skin vertices into the rest pose (root space)
            var verts = mesh.vertices; var norms = mesh.normals; var uvs = mesh.uv; var bw = mesh.boneWeights;
            var bind = mesh.bindposes; var bones = smr.bones;
            if (uvs == null || uvs.Length != verts.Length || bw == null || bw.Length != verts.Length || bones == null || bones.Length == 0)
                return Recolor(src, coat.Base, coat.Detail, name);

            var rootInv = root.worldToLocalMatrix;
            var skin = new Matrix4x4[bones.Length];
            var grp = new Grp[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                skin[i] = bones[i] != null && i < bind.Length ? rootInv * bones[i].localToWorldMatrix * bind[i] : Matrix4x4.identity;
                grp[i] = bones[i] != null ? GroupOf(bones[i].name) : Grp.Other;
            }

            // tail chain (ordered by hierarchy depth) for the along-tail parameter
            var tailPts = new List<Vector3>();
            Transform tailStart = null;
            foreach (var b in bones) if (b != null && grp[Array.IndexOf(bones, b)] == Grp.Tail &&
                                         (tailStart == null || Depth(b) < Depth(tailStart))) tailStart = b;
            for (var t = tailStart; t != null;)
            {
                tailPts.Add(rootInv.MultiplyPoint3x4(t.position));
                Transform next = null;
                foreach (Transform ch in t) if (ch.name.ToLowerInvariant().Contains("tail")) { next = ch; break; }
                t = next;
            }

            Vector3 eyePos = Vector3.zero; int eyes = 0;
            foreach (var b in root.GetComponentsInChildren<Transform>(true))
                if (b.name == "Eye L" || b.name == "Eye R") { eyePos += rootInv.MultiplyPoint3x4(b.position); eyes++; }
            bool haveEyes = eyes > 0;
            if (haveEyes) eyePos /= eyes;

            var vd = new VData[verts.Length];
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            float headMaxFwd = float.NegativeInfinity, headMinFwd = float.PositiveInfinity, headMaxUp = float.NegativeInfinity, headMinUp = float.PositiveInfinity;
            double torsoY = 0, torsoW = 0;
            for (int v = 0; v < verts.Length; v++)
            {
                var wgt = bw[v];
                var p = Vector3.zero; var nn = Vector3.zero;
                Acc(ref p, ref nn, skin, wgt.boneIndex0, wgt.weight0, verts[v], norms, v);
                Acc(ref p, ref nn, skin, wgt.boneIndex1, wgt.weight1, verts[v], norms, v);
                Acc(ref p, ref nn, skin, wgt.boneIndex2, wgt.weight2, verts[v], norms, v);
                Acc(ref p, ref nn, skin, wgt.boneIndex3, wgt.weight3, verts[v], norms, v);
                var d = new VData { P = p, N = nn.sqrMagnitude > 1e-8f ? nn.normalized : Vector3.up };
                AddGroup(ref d, grp, wgt.boneIndex0, wgt.weight0);
                AddGroup(ref d, grp, wgt.boneIndex1, wgt.weight1);
                AddGroup(ref d, grp, wgt.boneIndex2, wgt.weight2);
                AddGroup(ref d, grp, wgt.boneIndex3, wgt.weight3);
                d.TailT = TailParam(p, tailPts);
                vd[v] = d;
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                if (d.Head > 0.5f) { headMaxFwd = Mathf.Max(headMaxFwd, p.z); headMinFwd = Mathf.Min(headMinFwd, p.z); headMaxUp = Mathf.Max(headMaxUp, p.y); headMinUp = Mathf.Min(headMinUp, p.y); }
                if (d.Torso > 0.5f) { torsoY += p.y; torsoW += 1; }
            }
            var size = max - min;
            float bodyLen = Mathf.Max(size.z, 0.01f);
            float torsoCenterY = torsoW > 0 ? (float)(torsoY / torsoW) : (min.y + max.y) * 0.5f;
            float headLen = Mathf.Max(headMaxFwd - headMinFwd, 0.01f);
            float headH = Mathf.Max(headMaxUp - headMinUp, 0.01f);
            if (!haveEyes) eyePos = new Vector3(0f, headMinUp + headH * 0.62f, headMinFwd + headLen * 0.55f);

            // ---- rasterise triangles of this submesh
            var tris = mesh.GetTriangles(Mathf.Clamp(slot, 0, mesh.subMeshCount - 1));
            var outPx = new Color32[orig.Length];
            var covered = new bool[orig.Length];
            double lumSum = 0; int lumN = 0;
            var ctx = new Ctx
            {
                Coat = coat, BodyLen = bodyLen, TorsoY = torsoCenterY, HeadMinFwd = headMinFwd, HeadLen = headLen,
                HeadMinUp = headMinUp, HeadH = headH, Eye = eyePos
            };
            // average luminance first (only covered texels count)
            for (int pass = 0; pass < 2; pass++)
            {
                float avg = lumN > 0 ? Mathf.Max(0.03f, (float)(lumSum / lumN)) : 0.5f;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    Vector2 a = Wrap(uvs[i0]), b = Wrap(uvs[i1]), c = Wrap(uvs[i2]);
                    a.x *= w; a.y *= h; b.x *= w; b.y *= h; c.x *= w; c.y *= h;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))) - 1);
                    int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1);
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))) - 1);
                    int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1);
                    float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                    if (Mathf.Abs(area) < 1e-6f) continue;
                    // allow ~1 px outside the triangle so seams get covered
                    float tol = 1.2f / Mathf.Sqrt(Mathf.Abs(area));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float w0 = ((b.x - px) * (c.y - py) - (c.x - px) * (b.y - py)) / area;
                            float w1 = ((c.x - px) * (a.y - py) - (a.x - px) * (c.y - py)) / area;
                            float w2 = 1f - w0 - w1;
                            if (w0 < -tol || w1 < -tol || w2 < -tol) continue;
                            int idx = y * w + x;
                            bool inside = w0 >= 0f && w1 >= 0f && w2 >= 0f;
                            if (pass == 0)
                            {
                                if (inside) { lumSum += Lum(orig[idx]); lumN++; }
                                continue;
                            }
                            if (covered[idx] && !inside) continue;
                            w0 = Mathf.Clamp01(w0); w1 = Mathf.Clamp01(w1); w2 = Mathf.Clamp01(w2);
                            float s = w0 + w1 + w2; w0 /= s; w1 /= s; w2 /= s;
                            var d = Lerp3(vd[i0], vd[i1], vd[i2], w0, w1, w2);
                            var col = Evaluate(ref ctx, d);
                            float f = Mathf.Clamp(Mathf.Lerp(1f, Lum(orig[idx]) / avg, coat.Detail), 0.3f, 1.7f);
                            col *= f;
                            outPx[idx] = new Color32(B(col.r), B(col.g), B(col.b), orig[idx].a);
                            covered[idx] = true;
                        }
                }
            }
            // ---- uncovered texels: uniform base colour (they are not visible on this mesh anyway)
            float avgL = lumN > 0 ? Mathf.Max(0.03f, (float)(lumSum / lumN)) : 0.5f;
            for (int i = 0; i < outPx.Length; i++)
            {
                if (covered[i]) continue;
                float f = Mathf.Clamp(Mathf.Lerp(1f, Lum(orig[i]) / avgL, coat.Detail), 0.3f, 1.7f);
                var col = coat.Base * f;
                outPx[i] = new Color32(B(col.r), B(col.g), B(col.b), orig[i].a);
            }
            return Finish(outPx, w, h, name);
        }

        private static int Depth(Transform t) { int d = 0; while (t.parent != null) { t = t.parent; d++; } return d; }

        private static Vector2 Wrap(Vector2 uv) => new Vector2(uv.x - Mathf.Floor(uv.x), uv.y - Mathf.Floor(uv.y));

        private static void Acc(ref Vector3 p, ref Vector3 n, Matrix4x4[] skin, int bi, float w, Vector3 v, Vector3[] norms, int vi)
        {
            if (w <= 0f || bi < 0 || bi >= skin.Length) return;
            p += skin[bi].MultiplyPoint3x4(v) * w;
            if (norms != null && vi < norms.Length) n += skin[bi].MultiplyVector(norms[vi]) * w;
        }

        private static void AddGroup(ref VData d, Grp[] grp, int bi, float w)
        {
            if (w <= 0f || bi < 0 || bi >= grp.Length) return;
            switch (grp[bi])
            {
                case Grp.Torso: case Grp.UpperLeg: case Grp.Other: d.Torso += w; break;
                case Grp.Neck: d.Neck += w; break;
                case Grp.Head: d.Head += w; break;
                case Grp.Ear: d.Ear += w; d.Head += w * 0.3f; break;
                case Grp.LowerLeg: d.Low += w; break;
                case Grp.Tail: d.Tail += w; break;
            }
        }

        private static float TailParam(Vector3 p, List<Vector3> pts)
        {
            if (pts.Count < 2) return 0f;
            float total = 0f; for (int i = 1; i < pts.Count; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
            // extend the last segment a bit: the tip of the mesh lies beyond the last bone
            total *= 1.25f;
            float best = float.MaxValue, bestT = 0f, acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                if (i == pts.Count - 1) b = a + (b - a) * 2f;
                var ab = b - a; float len = ab.magnitude; if (len < 1e-5f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len));
                float dist = (a + ab * t - p).sqrMagnitude;
                if (dist < best) { best = dist; bestT = (acc + t * len) / total; }
                acc += Vector3.Distance(pts[i - 1], pts[i]);
            }
            return Mathf.Clamp01(bestT);
        }

        private static VData Lerp3(VData a, VData b, VData c, float u, float v, float w) => new VData
        {
            P = a.P * u + b.P * v + c.P * w,
            N = (a.N * u + b.N * v + c.N * w).normalized,
            Torso = a.Torso * u + b.Torso * v + c.Torso * w,
            Neck = a.Neck * u + b.Neck * v + c.Neck * w,
            Head = a.Head * u + b.Head * v + c.Head * w,
            Ear = a.Ear * u + b.Ear * v + c.Ear * w,
            Low = a.Low * u + b.Low * v + c.Low * w,
            Tail = a.Tail * u + b.Tail * v + c.Tail * w,
            TailT = a.TailT * u + b.TailT * v + c.TailT * w,
        };

        private struct Ctx
        {
            public Coat Coat; public float BodyLen, TorsoY, HeadMinFwd, HeadLen, HeadMinUp, HeadH; public Vector3 Eye;
        }

        private static float S(float e0, float e1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(e0, e1, x));

        private static Color Apply(Color col, Coat c, float strength, float mask, bool lightByDefault)
        {
            if (strength == 0f || mask <= 0f) return col;
            var target = (strength > 0f) == lightByDefault ? c.Light : c.Dark;
            return Color.Lerp(col, target, Mathf.Clamp01(Mathf.Abs(strength) * mask));
        }

        private static Color Evaluate(ref Ctx x, VData d)
        {
            var c = x.Coat;
            var col = c.Base;
            float torso = Mathf.Clamp01(d.Torso + d.Neck * 0.5f);
            float ny = d.N.y;

            // back saddle (dark by default)
            col = Apply(col, c, c.Saddle, Mathf.Clamp01(d.Torso + d.Neck) * S(0.25f, 0.8f, ny), false);
            // stripes running lengthwise (young boars)
            if (c.Stripes != 0f)
            {
                float ang = Mathf.Atan2(d.P.x, d.P.y - x.TorsoY);
                float band = Mathf.SmoothStep(0f, 1f, Mathf.Abs(Mathf.Sin(ang * 4.5f)) * 1.6f - 0.4f);
                col = Apply(col, c, c.Stripes, torso * band * S(-0.6f, 0.1f, ny), true);
            }
            // belly / underside
            col = Apply(col, c, c.Belly, (Mathf.Clamp01(d.Torso) + d.Low * 0.15f) * S(-0.1f, -0.65f, ny), true);
            // chest / throat
            col = Apply(col, c, c.Chest, Mathf.Clamp01(d.Neck + d.Head * 0.4f) * S(0.05f, -0.55f, ny), true);
            // lower legs
            col = Apply(col, c, c.Legs, d.Low, false);
            col = Apply(col, c, c.LegsLight, d.Low * 0.9f + d.Torso * S(-0.35f, -0.8f, ny) * 0.2f, true);
            // muzzle: front part of the head, lower half
            float fwd = (d.P.z - x.HeadMinFwd) / x.HeadLen;
            float up = (d.P.y - x.HeadMinUp) / x.HeadH;
            float muzzle = Mathf.Clamp01(d.Head - d.Ear) * S(0.45f, 0.75f, fwd) * (1f - S(0.35f, 0.65f, up) * S(0.3f, 0.8f, ny));
            col = Apply(col, c, c.Muzzle, muzzle, true);
            // ears
            col = Apply(col, c, c.EarTips, d.Ear, false);
            // eye mask: band across the eyes
            if (c.Mask != 0f)
            {
                float dy = Mathf.Abs(d.P.y - x.Eye.y) / (x.HeadH * 0.2f);
                float dz = Mathf.Abs(d.P.z - (x.Eye.z + x.HeadLen * 0.05f)) / (x.HeadLen * 0.22f);
                float m = Mathf.Clamp01(d.Head - d.Ear) * (1f - S(0.7f, 1.1f, Mathf.Sqrt(dy * dy + dz * dz)));
                col = Apply(col, c, c.Mask, m, false);
            }
            // tail tip and rings
            col = Apply(col, c, c.TailTip, d.Tail * S(0.62f, 0.8f, d.TailT), true);
            if (c.TailRings != 0f)
            {
                float ring = S(0.15f, 0.3f, Mathf.Abs(Mathf.Sin(d.TailT * Mathf.PI * 5.5f))) ;
                col = Apply(col, c, c.TailRings, d.Tail * Mathf.Max(ring, S(0.85f, 0.95f, d.TailT)), false);
            }
            // spots (fawns): light dots on back and flanks
            if (c.Spots != 0f)
            {
                float cell = x.BodyLen * 0.055f;
                var q = d.P / cell;
                var cellId = new Vector3(Mathf.Floor(q.x), Mathf.Floor(q.y), Mathf.Floor(q.z));
                var centre = cellId + new Vector3(Hash(cellId, 1), Hash(cellId, 2), Hash(cellId, 3)) * 0.6f + Vector3.one * 0.2f;
                float dist = (q - centre).magnitude;
                float spot = (1f - S(0.22f, 0.32f, dist)) * (Hash(cellId, 4) > 0.35f ? 1f : 0f);
                col = Apply(col, c, c.Spots, Mathf.Clamp01(d.Torso) * S(-0.1f, 0.35f, ny) * spot, true);
            }
            return col;
        }

        private static float Hash(Vector3 p, int k)
        {
            float h = Mathf.Sin(p.x * 127.1f + p.y * 311.7f + p.z * 74.7f + k * 19.19f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }
    }
}
