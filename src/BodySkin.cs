using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// One continuous skin for the procedural body: every thick part (trunk, head, legs, tail, extras) becomes a signed
    /// distance field (its sweep of superelliptic cross-sections), the parts are joined with a smooth union - thighs
    /// and shoulders flow into the flanks, the neck into the head - and the surface is polygonised with surface nets.
    /// Each vertex gets the UV of the part it belongs to (vertices are duplicated where a triangle needs another part's
    /// UV) and skin weights blended between the parts that shape it.
    /// </summary>
    internal static partial class BodyBuilder
    {
        /// <summary>Texture seam of every swept part: u = 0/1 along the belly midline (hidden).</summary>
        internal const float Seam = 1.5f * Mathf.PI;
        /// <summary>Atlas rectangles cover u in [-UMargin, 1 + UMargin] so triangles across the seam stay inside.</summary>
        internal const float UMargin = 0.08f;
        internal static bool DebugProbe, NoOcclusion;   // development switches (preview tool)

        private static bool _propsLogged;

        /// <summary>Once per session: the creature shader's properties (info log), to tune the fur material.</summary>
        private static void LogShaderProps(Material m)
        {
            try
            {
                var sh = m.shader; if (sh == null) return;
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < sh.GetPropertyCount(); i++)
                {
                    var t = sh.GetPropertyType(i); string n = sh.GetPropertyName(i);
                    if (t == UnityEngine.Rendering.ShaderPropertyType.Float || t == UnityEngine.Rendering.ShaderPropertyType.Range)
                        sb.Append(n).Append('=').Append(m.GetFloat(n).ToString("0.###")).Append(' ');
                    else sb.Append(n).Append(':').Append(t).Append(' ');
                }
                WildFaunaPlugin.Log.LogDebug($"shader {sh.name}: {sb}");
            }
            catch (Exception e) { WildFaunaPlugin.Log.LogDebug("shader props: " + e.Message); }
        }

        private class Field
        {
            public Part P;
            public float K;                                   // blend radius into what came before (root space)
            public Vector3[] C, T, A, B;
            public Prof[] Pr;
            public float[] S, F;
            public Vector3 Min, Max;
            public float Step;                                // arc length between stations
            public float CapStart, CapEnd;
            public bool CloseStart = true, CloseEnd = true;
            public bool ClipTop; public float TopY;
            public float[] Fluff;                             // radius factors (null = smooth)
        }

        private struct Hit { public float D, S, F, A, Ov; }   // Ov: how far beyond an end cap

        private static Field MakeField(Part p, float k, float step)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(p.Length / step) + 1, 12, 260);
            var f = new Field { P = p, K = k, Fluff = FluffTable(p), C = new Vector3[n], T = new Vector3[n], A = new Vector3[n], B = new Vector3[n], Pr = new Prof[n], S = new float[n], F = new float[n] };
            var mn = Vector3.positiveInfinity; var mx = Vector3.negativeInfinity;
            for (int i = 0; i < n; i++)
            {
                float fr = i / (float)(n - 1);
                float s = p.SAt(fr);
                p.Frame(s, out var T, out var A, out var B);
                var pr = p.ProfAt(s);
                f.C[i] = p.Center(s) + B * pr.Y; f.T[i] = T; f.A[i] = A; f.B[i] = B; f.Pr[i] = pr; f.S[i] = s; f.F[i] = fr;
                float r = Mathf.Max(pr.W, Mathf.Max(pr.Up, pr.Dn)) * (1f + 2f * p.Fluff) + k + step;
                mn = Vector3.Min(mn, f.C[i] - Vector3.one * r); mx = Vector3.Max(mx, f.C[i] + Vector3.one * r);
            }
            f.Min = mn; f.Max = mx; f.Step = p.Length / (n - 1);
            Prof a = f.Pr[0], b = f.Pr[n - 1];
            f.CapStart = Mathf.Max(1e-4f, Mathf.Min(a.W, Mathf.Min(a.Up, a.Dn)) * 0.9f);
            f.CapEnd = Mathf.Max(1e-4f, Mathf.Min(b.W, Mathf.Min(b.Up, b.Dn)) * 0.9f);
            return f;
        }

        // lumpy fur silhouette as a precomputed (angle x length) table of radius factors
        private const int FluffA = 32, FluffF = 24;
        private static float[] FluffTable(Part p)
        {
            if (p.Fluff <= 0f) return null;
            var t = new float[(FluffA + 1) * (FluffF + 1)];
            for (int j = 0; j <= FluffF; j++)
                for (int i = 0; i <= FluffA; i++)
                {
                    float ang = i / (float)FluffA * Mathf.PI * 2f, fr = j / (float)FluffF;
                    float nz = Noise.Perlin(Mathf.Cos(ang) * 1.1f + p.Seed * 0.37f, fr * 9f + Mathf.Sin(ang) * 1.1f + p.Seed * 0.11f) - 0.5f;
                    t[j * (FluffA + 1) + i] = 1f / (1f + nz * 2f * p.Fluff);
                }
            return t;
        }

        private static float FluffAt(Field f, float ang, float fr)
        {
            float x = Mathf.Repeat(ang / (Mathf.PI * 2f), 1f) * FluffA, y = Mathf.Clamp01(fr) * FluffF;
            int i = Mathf.Min(FluffA - 1, (int)x), j = Mathf.Min(FluffF - 1, (int)y);
            float tx = x - i, ty = y - j; var t = f.Fluff; int w = FluffA + 1;
            return Mathf.LerpUnclamped(Mathf.LerpUnclamped(t[j * w + i], t[j * w + i + 1], tx), Mathf.LerpUnclamped(t[(j + 1) * w + i], t[(j + 1) * w + i + 1], tx), ty);
        }

        /// <summary>Only the stations from arc fraction <paramref name="fMin"/> on, open at the cut.</summary>
        private static Field TrimField(Field f, float fMin)
        {
            int i0 = 0; while (i0 < f.F.Length - 2 && f.F[i0 + 1] < fMin) i0++;
            int n = f.F.Length - i0;
            var g = new Field { P = f.P, K = f.K, Fluff = f.Fluff, Step = f.Step, CapStart = f.CapStart, CapEnd = f.CapEnd, CloseStart = false, CloseEnd = f.CloseEnd,
                C = f.C.Skip(i0).ToArray(), T = f.T.Skip(i0).ToArray(), A = f.A.Skip(i0).ToArray(), B = f.B.Skip(i0).ToArray(),
                Pr = f.Pr.Skip(i0).ToArray(), S = f.S.Skip(i0).ToArray(), F = f.F.Skip(i0).ToArray() };
            var mn = Vector3.positiveInfinity; var mx = Vector3.negativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var pr = g.Pr[i]; float r = Mathf.Max(pr.W, Mathf.Max(pr.Up, pr.Dn)) * (1f + 2f * f.P.Fluff) + f.K;
                mn = Vector3.Min(mn, g.C[i] - Vector3.one * r); mx = Vector3.Max(mx, g.C[i] + Vector3.one * r);
            }
            g.Min = mn; g.Max = mx;
            return g;
        }

        private static bool InBox(Field f, Vector3 q) =>
            q.x >= f.Min.x && q.y >= f.Min.y && q.z >= f.Min.z && q.x <= f.Max.x && q.y <= f.Max.y && q.z <= f.Max.z;

        /// <summary>Signed distance (approximate, outside &gt; 0) of q to one part, with its sweep coordinates.</summary>
        private static Hit Query(Field f, Vector3 q, bool full = true)
        {
            int n = f.C.Length, best = 0; float bd = float.MaxValue;
            // nearest station: every 6th first, then the neighbourhood
            const int Stride = 6;
            for (int i = 0; i < n; i += Stride) { float d2 = (q - f.C[i]).sqrMagnitude; if (d2 < bd) { bd = d2; best = i; } }
            { float d2 = (q - f.C[n - 1]).sqrMagnitude; if (d2 < bd) { bd = d2; best = n - 1; } }
            int lo = Mathf.Max(0, best - Stride), hi = Mathf.Min(n - 1, best + Stride);
            for (int i = lo; i <= hi; i++) { float d2 = (q - f.C[i]).sqrMagnitude; if (d2 < bd) { bd = d2; best = i; } }
            // refine on the neighbouring segment
            int i0 = best, i1 = best; float t = 0f;
            float Proj(int a, int b) { var ab = f.C[b] - f.C[a]; float l = ab.sqrMagnitude; return l < 1e-12f ? 0f : Vector3.Dot(q - f.C[a], ab) / l; }
            if (best + 1 < n) { float tt = Proj(best, best + 1); if (tt > 0f) { i0 = best; i1 = best + 1; t = Mathf.Min(1f, tt); } }
            if (i0 == i1 && best > 0) { float tt = Proj(best - 1, best); if (tt < 1f) { i0 = best - 1; i1 = best; t = Mathf.Max(0f, tt); } }
            var h = Section(f, i0, i1, t, q, full, best == 0, best == n - 1, out float dt);
            float fold = h.Ov > 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(f.Step * 1.5f, f.Step * 5f, Mathf.Abs(dt)));
            if (fold <= 0f) return h;
            // the point does not lie in the plane of its nearest cross-section: the centre line bends sharply here and
            // neighbouring sections overlap - take the closest of the nearby section slabs instead
            float half = f.Step * 0.75f, bestD = float.MaxValue;
            Hit res = h;
            for (int i = Mathf.Max(0, best - 10); i <= Mathf.Min(n - 1, best + 10); i++)
            {
                var hs = Section(f, i, i, 0f, q, full, false, false, out float dti);
                float o = Mathf.Max(0f, Mathf.Abs(dti) - half);
                float ds = hs.D > 0f ? Mathf.Sqrt(hs.D * hs.D + o * o) : (o > 0f ? o : hs.D);
                if (ds < bestD) { bestD = ds; res = hs; }
            }
            // distance from the slabs, texture coordinates from the smooth main section (no jumps along the part)
            h.D = Mathf.Lerp(h.D, bestD, fold);   // blended in: the field (and its normals) stays continuous
            return h;
        }

        /// <summary>Distance to the cross-section interpolated between stations i0 and i1 (t), with end caps.</summary>
        private static Hit Section(Field f, int i0, int i1, float t, Vector3 q, bool full, bool atStart, bool atEnd, out float dt)
        {
            var c = Vector3.LerpUnclamped(f.C[i0], f.C[i1], t);
            var T = Vector3.LerpUnclamped(f.T[i0], f.T[i1], t).normalized;
            var A = Vector3.LerpUnclamped(f.A[i0], f.A[i1], t); A = (A - Vector3.Dot(A, T) * T).normalized;
            var B = Vector3.Cross(T, A);
            Prof pa = f.Pr[i0], pb = f.Pr[i1];
            float W = Mathf.LerpUnclamped(pa.W, pb.W, t), Up = Mathf.LerpUnclamped(pa.Up, pb.Up, t), Dn = Mathf.LerpUnclamped(pa.Dn, pb.Dn, t), Sq = Mathf.LerpUnclamped(pa.Sq, pb.Sq, t);
            float sAt = Mathf.LerpUnclamped(f.S[i0], f.S[i1], t), fAt = Mathf.LerpUnclamped(f.F[i0], f.F[i1], t);

            var dv = q - c;
            dt = Vector3.Dot(dv, T);
            float ov = 0f, cap = 1f;
            if (atStart && dt < 0f && f.CloseStart) { ov = -dt; cap = f.CapStart; }
            else if (atEnd && dt > 0f && f.CloseEnd) { ov = dt; cap = f.CapEnd; }
            if (ov > 0f) dt = 0f;
            float dx = Vector3.Dot(dv, A), dy = Vector3.Dot(dv, B);
            float H = dy >= 0f ? Up : Dn;
            W = Mathf.Max(W, 1e-5f); H = Mathf.Max(H, 1e-5f);
            float e = Mathf.Max(0.5f, Sq);
            float nx = Mathf.Abs(dx) / W, ny = Mathf.Abs(dy) / H;
            bool round = Mathf.Abs(e - 2f) < 0.01f;
            float rho = round ? Mathf.Sqrt(nx * nx + ny * ny) : Mathf.Pow(Mathf.Pow(nx, e) + Mathf.Pow(ny, e), 1f / e);
            float ang = 0f;
            if (full || f.Fluff != null)
            {
                // parametric angle as used by Part.Surface (cos/sin raised to 2/Sq)
                float ux = rho > 1e-6f ? nx / rho : 1f, uy = rho > 1e-6f ? ny / rho : 0f;
                ang = round ? Mathf.Atan2(dy / H, dx / W) : Mathf.Atan2(Mathf.Sign(dy) * Mathf.Pow(uy, e * 0.5f), Mathf.Sign(dx) * Mathf.Pow(ux, e * 0.5f));
                if (ang < 0f) ang += Mathf.PI * 2f;
            }
            if (f.Fluff != null) rho *= FluffAt(f, ang, fAt);
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float rmin = Mathf.Min(W, H);
            float radial = rho > 1e-6f ? r * (1f - 1f / rho) : -rmin;
            float d;
            if (ov > 0f)
            {
                // ellipsoidal end cap
                float k = ov / cap;
                if (k >= 1f) d = Mathf.Sqrt((ov - cap) * (ov - cap) + r * r);
                else
                {
                    float sc = Mathf.Sqrt(1f - k * k);
                    float rho2 = rho / Mathf.Max(0.02f, sc);
                    d = rho2 > 1e-6f ? r * (1f - 1f / rho2) : -(1f - k) * cap;
                    if (r < 1e-6f) d = ov - cap;
                    d = Mathf.Max(d, ov - cap);
                }
            }
            else d = radial;
            return new Hit { D = d, S = sAt, F = Mathf.Clamp01(fAt), A = ang, Ov = ov };
        }

        /// <summary>Distance fields for all thick parts; the trunk first (the others blend into it).</summary>
        private static Skin MakeSkin(List<Part> parts, Ctx x)
        {
            var plan = x.Plan; float U = x.U;
            if (x.Cell <= 0f)
            {
                float minR = float.MaxValue;
                foreach (var p in parts)
                    if (p.Kind == PartKind.FrontLeg || p.Kind == PartKind.HindLeg || p.Kind == PartKind.Tail)
                        foreach (var pr in p.P) if (pr.At > 0.05f || p.ByIndex) minR = Mathf.Min(minR, Mathf.Min(pr.W, (pr.Up + pr.Dn) * 0.5f) * U);
                if (minR == float.MaxValue) minR = 0.04f * U;
                x.Cell = Mathf.Clamp(minR * 0.7f, 0.02f * U, 0.03f * U) * plan.CellScale;
            }
            float step = x.Cell * 0.6f;
            var sk = new Skin { Size = U };
            foreach (var kind in new[] { PartKind.Body, PartKind.Head, PartKind.FrontLeg, PartKind.HindLeg, PartKind.Tail, PartKind.Extra })
                foreach (var p in parts.Where(q => q.Kind == kind))
                {
                    float k = kind == PartKind.Body ? 0f : kind == PartKind.Head ? plan.HeadBlend : kind == PartKind.Tail ? plan.TailBlend
                        : kind == PartKind.Extra ? plan.LegBlend : plan.LegBlend;
                    var fl = MakeField(p, k * U, step);
                    if ((kind == PartKind.FrontLeg || kind == PartKind.HindLeg) && sk.Fields.Count > 0 && p.N > 1)
                    {
                        // legs end at the trunk's centre line: a shoulder blade or hip joint above the back would poke out
                        var bf = sk.Fields[0]; int bi = 0; float bd = float.MaxValue;
                        for (int i = 0; i < bf.C.Length; i++) { float dd = (bf.C[i] - p.C[1]).sqrMagnitude; if (dd < bd) { bd = dd; bi = i; } }
                        fl.ClipTop = true; fl.TopY = bf.C[bi].y + plan.LegTop * U;
                    }
                    sk.Fields.Add(fl);
                    WildFaunaPlugin.Log.LogDebug($"field {p.Kind} {p.Side}: n={p.N} min={fl.Min} max={fl.Max} K={fl.K:0.000} top={(fl.ClipTop ? fl.TopY : float.NaN)}");
                }
            return sk;
        }

        private static Hit QueryClipped(Field f, Vector3 q, bool full = true)
        {
            var h = Query(f, q, full);
            if (f.ClipTop) h.D = Mathf.Max(h.D, q.y - f.TopY);
            return h;
        }

        private static float SMin(float a, float b, float k)
        {
            if (k <= 0f) return Mathf.Min(a, b);
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        private class Skin
        {
            public List<Field> Fields = new List<Field>();
            public bool Clip; public Vector3 ClipO, ClipN;   // keep dot(q - O, N) <= 0
            public float Size = 1f;                         // torso length (occlusion radius)

            public float Dist(Vector3 q)
            {
                float d = float.MaxValue;
                foreach (var f in Fields)
                {
                    if (!InBox(f, q)) continue;
                    float fd = QueryClipped(f, q, false).D;
                    d = d == float.MaxValue ? fd : SMin(d, fd, f.K);
                }
                if (d == float.MaxValue) d = 1e3f;
                if (Clip) d = Mathf.Max(d, Vector3.Dot(q - ClipO, ClipN));
                return d;
            }

            public Vector3 Grad(Vector3 q, float h)
            {
                var g = new Vector3(Dist(q + new Vector3(h, 0, 0)) - Dist(q - new Vector3(h, 0, 0)),
                                    Dist(q + new Vector3(0, h, 0)) - Dist(q - new Vector3(0, h, 0)),
                                    Dist(q + new Vector3(0, 0, h)) - Dist(q - new Vector3(0, 0, h)));
                return g.sqrMagnitude > 1e-20f ? g.normalized : Vector3.up;
            }
        }

        /// <summary>Polygonises the smooth union of <paramref name="fields"/> into <paramref name="m"/>.</summary>
        private static int SkinMesh(MeshData m, Skin sk, float h, bool weights, int target = 0)
        {
            var mn = Vector3.positiveInfinity; var mx = Vector3.negativeInfinity;
            foreach (var f in sk.Fields) { mn = Vector3.Min(mn, f.Min); mx = Vector3.Max(mx, f.Max); }
            mn -= Vector3.one * 2f * h; mx += Vector3.one * 2f * h;
            int nx = Mathf.CeilToInt((mx.x - mn.x) / h) + 1, ny = Mathf.CeilToInt((mx.y - mn.y) / h) + 1, nz = Mathf.CeilToInt((mx.z - mn.z) / h) + 1;
            // coarse pass every 4th point, fine values only near the surface
            var sw = System.Diagnostics.Stopwatch.StartNew();
            const int Co = 4;
            int cx = (nx + Co - 1) / Co + 1, cy = (ny + Co - 1) / Co + 1, cz = (nz + Co - 1) / Co + 1;
            var coarse = new float[cx * cy * cz];
            Vector3 P(int i, int j, int k) => mn + new Vector3(i * h, j * h, k * h);
            // the distance field is plain managed math on our own arrays: evaluate it on all cores
            System.Threading.Tasks.Parallel.For(0, cz, k =>
            {
                for (int j = 0; j < cy; j++) for (int i = 0; i < cx; i++)
                    coarse[(k * cy + j) * cx + i] = sk.Dist(mn + new Vector3(i * Co * h, j * Co * h, k * Co * h));
            });
            var g = new float[nx * ny * nz];
            var need = new bool[g.Length];
            for (int i = 0; i < g.Length; i++) g[i] = 1e3f;
            float band = Co * h * 1.5f;
            for (int k = 0; k < cz - 1; k++) for (int j = 0; j < cy - 1; j++) for (int i = 0; i < cx - 1; i++)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int c = 0; c < 8; c++)
                {
                    float v = coarse[((k + (c >> 2 & 1)) * cy + j + (c >> 1 & 1)) * cx + i + (c & 1)];
                    lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
                }
                bool near = (lo <= 0f && hi >= 0f) || Mathf.Min(Mathf.Abs(lo), Mathf.Abs(hi)) < band;
                for (int kk = 0; kk <= Co; kk++) for (int jj = 0; jj <= Co; jj++) for (int ii = 0; ii <= Co; ii++)
                {
                    int fi = i * Co + ii, fj = j * Co + jj, fk = k * Co + kk;
                    if (fi >= nx || fj >= ny || fk >= nz) continue;
                    int gi = (fk * ny + fj) * nx + fi;
                    if (near) need[gi] = true;
                    else if (!need[gi]) g[gi] = lo > 0f ? lo : hi;   // whole coarse cell on one side of the surface
                }
            }
            System.Threading.Tasks.Parallel.For(0, nz, k =>
            {
                for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++)
                {
                    int gi = (k * ny + j) * nx + i;
                    if (need[gi]) g[gi] = sk.Dist(mn + new Vector3(i * h, j * h, k * h));
                }
            });
            float G(int i, int j, int k) => g[(k * ny + j) * nx + i];

            long tGrid = sw.ElapsedMilliseconds; sw.Restart();
            // one vertex per cell with a sign change
            var cellV = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            for (int k = 0; k < nz - 1; k++) for (int j = 0; j < ny - 1; j++) for (int i = 0; i < nx - 1; i++)
            {
                int inside = 0;
                for (int c = 0; c < 8; c++) if (G(i + (c & 1), j + (c >> 1 & 1), k + (c >> 2 & 1)) < 0f) inside++;
                if (inside == 0 || inside == 8) continue;
                var acc = Vector3.zero; int cnt = 0;
                for (int c = 0; c < 8; c++)
                    for (int ax = 0; ax < 3; ax++)
                    {
                        if ((c >> ax & 1) != 0) continue;
                        int c2 = c | (1 << ax);
                        int ai = i + (c & 1), aj = j + (c >> 1 & 1), ak = k + (c >> 2 & 1);
                        int bi = i + (c2 & 1), bj = j + (c2 >> 1 & 1), bk = k + (c2 >> 2 & 1);
                        float va = G(ai, aj, ak), vb = G(bi, bj, bk);
                        if ((va < 0f) == (vb < 0f)) continue;
                        float tt = va / (va - vb);
                        acc += Vector3.LerpUnclamped(P(ai, aj, ak), P(bi, bj, bk), tt); cnt++;
                    }
                var v = acc / Mathf.Max(1, cnt);
                cellV[(k * (ny - 1) + j) * (nx - 1) + i] = verts.Count;
                verts.Add(v);
            }

            // raw triangles of the net (two per sign-changing grid edge), facing outwards
            long tVerts = sw.ElapsedMilliseconds; sw.Restart();
            var tris = new List<int>();
            int CI(int i, int j, int k) => (k * (ny - 1) + j) * (nx - 1) + i;
            void Quad(int c0, int c1, int c2, int c3, Vector3 outward)
            {
                if (!cellV.TryGetValue(c0, out var a) || !cellV.TryGetValue(c1, out var b) || !cellV.TryGetValue(c2, out var c) || !cellV.TryGetValue(c3, out var d)) return;
                bool ok = Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), outward) >= 0f;
                if (ok) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d); }
                else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c); }
            }
            for (int k = 1; k < nz - 1; k++) for (int j = 1; j < ny - 1; j++) for (int i = 0; i < nx - 1; i++)
            {
                float a = G(i, j, k), b = G(i + 1, j, k);
                if ((a < 0f) != (b < 0f)) Quad(CI(i, j - 1, k - 1), CI(i, j, k - 1), CI(i, j, k), CI(i, j - 1, k), a < 0f ? Vector3.right : Vector3.left);
            }
            for (int k = 1; k < nz - 1; k++) for (int j = 0; j < ny - 1; j++) for (int i = 1; i < nx - 1; i++)
            {
                float a = G(i, j, k), b = G(i, j + 1, k);
                if ((a < 0f) != (b < 0f)) Quad(CI(i - 1, j, k - 1), CI(i, j, k - 1), CI(i, j, k), CI(i - 1, j, k), a < 0f ? Vector3.up : Vector3.down);
            }
            for (int k = 0; k < nz - 1; k++) for (int j = 1; j < ny - 1; j++) for (int i = 1; i < nx - 1; i++)
            {
                float a = G(i, j, k), b = G(i, j, k + 1);
                if ((a < 0f) != (b < 0f)) Quad(CI(i - 1, j - 1, k), CI(i, j - 1, k), CI(i, j, k), CI(i - 1, j, k), a < 0f ? Vector3.forward : Vector3.back);
            }
            int raw = verts.Count;
            if (target > 0 && verts.Count > target) tris = Decimate(verts, tris, target);

            long tDec = sw.ElapsedMilliseconds; sw.Restart();
            // per-vertex attributes (only vertices still used)
            var used = new bool[verts.Count];
            foreach (var t in tris) used[t] = true;
            // pull the remaining vertices onto the exact surface
            System.Threading.Tasks.Parallel.For(0, verts.Count, vi =>
            {
                if (!used[vi]) return;
                var v = verts[vi];
                for (int it = 0; it < 2; it++) { float d = sk.Dist(v); v -= sk.Grad(v, h * 0.25f) * Mathf.Clamp(d, -h, h); }
                verts[vi] = v;
            });
            var nrm = new Vector3[verts.Count];
            var hits = new List<(int field, Hit hit)>[verts.Count];
            var wts = new List<(int, float)>[verts.Count];
            var owner = new int[verts.Count];
            System.Threading.Tasks.Parallel.For(0, verts.Count, vi =>
            {
                if (!used[vi]) return;
                var q = verts[vi];
                nrm[vi] = sk.Grad(q, h * 0.35f);
                var list = new List<(int, Hit)>();
                float dmin = float.MaxValue, bestScore = float.MaxValue; int own = 0;
                for (int fi = 0; fi < sk.Fields.Count; fi++)
                {
                    var f = sk.Fields[fi];
                    if (!InBox(f, q)) continue;
                    var hit = QueryClipped(f, q);
                    list.Add((fi, hit));
                    if (hit.D < dmin) dmin = hit.D;
                    // the texture owner: nearest part, but not one the point lies beyond the end of (neck vs. head)
                    float score = hit.D + 1.5f * hit.Ov + (fi == 0 ? 0f : 0.45f * f.K);   // blended joints belong to the trunk
                    if (score < bestScore) { bestScore = score; own = fi; }
                }
                if (list.Count == 0) { var hit = Query(sk.Fields[0], q); list.Add((0, hit)); dmin = hit.D; own = 0; }
                hits[vi] = list; owner[vi] = own;
                if (weights)
                {
                    var w = new List<(int, float)>();
                    foreach (var (fi, hit) in list)
                    {
                        var f = sk.Fields[fi];
                        float k = Mathf.Max(f.K, sk.Fields[own].K, h * 2f);
                        float share = 1f - Mathf.SmoothStep(0f, 1f, (hit.D - dmin) / k);
                        if (share <= 0.01f) continue;
                        foreach (var (b, bw) in WeightsAt(f.P, hit.S, hit.A, q)) w.Add((b, bw * share));
                    }
                    wts[vi] = w;
                }
            });

            Hit HitFor(int vi, int fi)
            {
                foreach (var (f, hit) in hits[vi]) if (f == fi) return hit;
                var hh = Query(sk.Fields[fi], verts[vi]);
                hits[vi].Add((fi, hh));
                return hh;
            }

            // ambient occlusion from the distance field (folds at armpits, groin, under the jaw)
            var occ = new float[verts.Count];
            for (int i = 0; i < occ.Length; i++) occ[i] = -1f;
            float Occ(int vi)
            {
                if (occ[vi] >= 0f) return occ[vi];
                float o = 0f, sca = 1f, step = Mathf.Max(h, sk.Size * 0.02f);
                for (int i = 1; i <= 4; i++)
                {
                    float hr = step * i;
                    float dd = sk.Dist(verts[vi] + nrm[vi] * hr);
                    o += Mathf.Max(0f, hr - dd) / hr * sca;
                    sca *= 0.75f;
                }
                return occ[vi] = Mathf.Max(0.7f, 1f - o * 0.35f);
            }

            var outIdx = new Dictionary<long, int>();
            int Emit(int vi, int fi, float u)
            {
                long key = ((long)vi << 20) ^ ((long)fi << 2) ^ (u > 1f ? 1 : 0);
                if (outIdx.TryGetValue(key, out var o)) return o;
                var hit = HitFor(vi, fi);
                var f = sk.Fields[fi];
                o = m.Add(verts[vi], nrm[vi], UVOf(f.P, hit.F, u), weights ? wts[vi] : new List<(int, float)> { (0, 1f) });
                m.Occ[o] = Occ(vi);
                outIdx[key] = o;
                return o;
            }

            float U(int vi, int fi) => Mathf.Repeat((HitFor(vi, fi).A - Seam) / (Mathf.PI * 2f), 1f);

            for (int t = 0; t < tris.Count; t += 3)
            {
                int x0 = tris[t], x1 = tris[t + 1], x2 = tris[t + 2];
                // the triangle takes the part of the majority of its corners
                int f0 = owner[x0], f1 = owner[x1], f2 = owner[x2];
                int fi = f1 == f2 ? f1 : f0;
                float u0 = U(x0, fi), u1 = U(x1, fi), u2 = U(x2, fi);
                float umax = Mathf.Max(u0, Mathf.Max(u1, u2)), umin = Mathf.Min(u0, Mathf.Min(u1, u2));
                if (umax - umin > 0.5f) { if (u0 < 0.5f) u0 += 1f; if (u1 < 0.5f) u1 += 1f; if (u2 < 0.5f) u2 += 1f; }
                int o0 = Emit(x0, fi, u0), o1 = Emit(x1, fi, u1), o2 = Emit(x2, fi, u2);
                m.Tri(o0, o1, o2, nrm[x0] + nrm[x1] + nrm[x2]);   // projection can tip thin triangles over: face them outwards
            }
            WildFaunaPlugin.Log.LogDebug($"  skin timing: grid {tGrid} ms, verts {tVerts} ms, tris+decimate {tDec} ms, attributes {sw.ElapsedMilliseconds} ms");
            return raw;
        }

        // ------------------------------------------------------------------ decimation

        /// <summary>
        /// Quadric-error half-edge collapse down to about <paramref name="target"/> vertices. Vertices only ever move
        /// onto a neighbour (no new positions), so they stay exactly on the skin; flips and non-manifold collapses are
        /// refused. Returns the new triangle list (indices into the unchanged vertex list).
        /// </summary>
        private static List<int> Decimate(List<Vector3> V, List<int> T, int target)
        {
            int nv = V.Count, nt = T.Count / 3;
            var tri = T.ToArray();
            var triAlive = new bool[nt];
            var vt = new List<int>[nv];
            for (int i = 0; i < nv; i++) vt[i] = new List<int>(6);
            var Q = new double[nv * 10];
            for (int t = 0; t < nt; t++)
            {
                triAlive[t] = true;
                int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2];
                vt[a].Add(t); vt[b].Add(t); vt[c].Add(t);
                var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                double area = n.magnitude; if (area < 1e-12) continue;
                double nx = n.x / area, ny = n.y / area, nz = n.z / area, d = -(nx * V[a].x + ny * V[a].y + nz * V[a].z);
                double w = area;
                for (int s = 0; s < 3; s++)
                {
                    int o = tri[t * 3 + s] * 10;
                    Q[o] += w * nx * nx; Q[o + 1] += w * nx * ny; Q[o + 2] += w * nx * nz; Q[o + 3] += w * nx * d;
                    Q[o + 4] += w * ny * ny; Q[o + 5] += w * ny * nz; Q[o + 6] += w * ny * d;
                    Q[o + 7] += w * nz * nz; Q[o + 8] += w * nz * d; Q[o + 9] += w * d * d;
                }
            }
            var alive = new bool[nv]; int aliveCount = 0;
            for (int i = 0; i < nv; i++) if (vt[i].Count > 0) { alive[i] = true; aliveCount++; }
            var stamp = new int[nv];

            double Cost(int from, int to)
            {
                var p = V[to]; double x = p.x, y = p.y, z = p.z;
                int a = from * 10, b = to * 10;
                double q0 = Q[a] + Q[b], q1 = Q[a + 1] + Q[b + 1], q2 = Q[a + 2] + Q[b + 2], q3 = Q[a + 3] + Q[b + 3], q4 = Q[a + 4] + Q[b + 4],
                       q5 = Q[a + 5] + Q[b + 5], q6 = Q[a + 6] + Q[b + 6], q7 = Q[a + 7] + Q[b + 7], q8 = Q[a + 8] + Q[b + 8], q9 = Q[a + 9] + Q[b + 9];
                return q0 * x * x + 2 * q1 * x * y + 2 * q2 * x * z + 2 * q3 * x + q4 * y * y + 2 * q5 * y * z + 2 * q6 * y + q7 * z * z + 2 * q8 * z + q9;
            }

            var heap = new Heap();
            var mark = new int[nv]; int gen = 0;
            void PushEdges(int v, bool once)
            {
                gen++;
                foreach (int t in vt[v])
                {
                    if (!triAlive[t]) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int o = tri[t * 3 + k];
                        if (o == v || mark[o] == gen) continue;
                        mark[o] = gen;
                        if (once && o < v) continue;
                        // a small length term keeps flat regions evenly spaced
                        double len = (V[v] - V[o]).sqrMagnitude * 1e-3;
                        heap.Push(Cost(v, o) + len, v, o, stamp[v], stamp[o]);
                        heap.Push(Cost(o, v) + len, o, v, stamp[o], stamp[v]);
                    }
                }
            }
            for (int v = 0; v < nv; v++) if (alive[v]) PushEdges(v, true);

            var nbList = new List<int>(16);
            var markB = new int[nv]; int genB = 0;
            while (aliveCount > target && heap.Count > 0)
            {
                var (cost, from, to, sf, st) = heap.Pop();
                if (!alive[from] || !alive[to] || stamp[from] != sf || stamp[to] != st) continue;
                // edge still there? link condition (exactly two shared neighbours)
                gen++; nbList.Clear(); bool adjacent = false;
                foreach (int t in vt[from]) if (triAlive[t]) for (int k = 0; k < 3; k++) { int o = tri[t * 3 + k]; if (o != from && mark[o] != gen) { mark[o] = gen; nbList.Add(o); } if (o == to) adjacent = true; }
                if (!adjacent) continue;
                genB++; int shared = 0;
                foreach (int t in vt[to]) if (triAlive[t]) for (int k = 0; k < 3; k++) { int o = tri[t * 3 + k]; if (o != to && markB[o] != genB) { markB[o] = genB; if (mark[o] == gen) shared++; } }
                if (shared != 2) continue;
                // no flipped or needle triangles
                bool bad = false;
                foreach (int t in vt[from])
                {
                    if (!triAlive[t]) continue;
                    int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2];
                    if (a == to || b == to || c == to) continue;
                    var pa = V[a]; var pb = V[b]; var pc = V[c];
                    var n0 = Vector3.Cross(pb - pa, pc - pa);
                    if (a == from) pa = V[to];
                    if (b == from) pb = V[to];
                    if (c == from) pc = V[to];
                    var n1 = Vector3.Cross(pb - pa, pc - pa);
                    if (Vector3.Dot(n0, n1) <= 0.25f * n0.magnitude * n1.magnitude) { bad = true; break; }
                    // keep triangles reasonably shaped
                    float e = Mathf.Max((pb - pa).sqrMagnitude, Mathf.Max((pc - pb).sqrMagnitude, (pa - pc).sqrMagnitude));
                    if (n1.magnitude < 0.08f * e) { bad = true; break; }
                }
                if (bad) continue;
                // collapse from -> to
                foreach (int t in vt[from])
                {
                    if (!triAlive[t]) continue;
                    int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2];
                    if (a == to || b == to || c == to) { triAlive[t] = false; continue; }
                    for (int k = 0; k < 3; k++) if (tri[t * 3 + k] == from) tri[t * 3 + k] = to;
                    vt[to].Add(t);
                }
                for (int k = 0; k < 10; k++) Q[to * 10 + k] += Q[from * 10 + k];
                alive[from] = false; aliveCount--;
                vt[to].RemoveAll(t => !triAlive[t]);
                stamp[to]++;
                PushEdges(to, false);
            }
            var res = new List<int>(nt * 3);
            for (int t = 0; t < nt; t++) if (triAlive[t]) { res.Add(tri[t * 3]); res.Add(tri[t * 3 + 1]); res.Add(tri[t * 3 + 2]); }
            return res;
        }

        /// <summary>Binary min-heap of collapse candidates.</summary>
        private class Heap
        {
            private readonly List<(double c, int f, int t, int sf, int st)> _a = new List<(double, int, int, int, int)>();
            public int Count => _a.Count;
            public void Push(double c, int f, int t, int sf, int st)
            {
                _a.Add((c, f, t, sf, st)); int i = _a.Count - 1;
                while (i > 0) { int p = (i - 1) / 2; if (_a[p].c <= _a[i].c) break; var tmp = _a[p]; _a[p] = _a[i]; _a[i] = tmp; i = p; }
            }
            public (double, int, int, int, int) Pop()
            {
                var top = _a[0]; int last = _a.Count - 1; _a[0] = _a[last]; _a.RemoveAt(last);
                int i = 0, n = _a.Count;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < n && _a[l].c < _a[m].c) m = l;
                    if (r < n && _a[r].c < _a[m].c) m = r;
                    if (m == i) break;
                    var tmp = _a[m]; _a[m] = _a[i]; _a[i] = tmp; i = m;
                }
                return top;
            }
        }
    }
}
