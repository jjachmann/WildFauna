using System.Collections.Generic;
using UnityEngine;

namespace WildFauna
{
    /// <summary>Procedurally generated body parts: palmate moose antlers and bushy squirrel tails.</summary>
    internal static class Parts
    {
        // ------------------------------------------------------------------ mesh builder

        private class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public int Add(Vector3 v, Vector2 uv) { V.Add(v); UV.Add(uv); return V.Count - 1; }
            public void Tri(int a, int b, int c, bool flip) { if (flip) { T.Add(a); T.Add(c); T.Add(b); } else { T.Add(a); T.Add(b); T.Add(c); } }
            /// <summary>Builds a double-sided mesh (every face also exists reversed with its own normals), so the
            /// winding of the procedural geometry never decides visibility.</summary>
            public Mesh Build(string name)
            {
                var tmp = new Mesh();
                tmp.SetVertices(V); tmp.SetTriangles(T, 0); tmp.RecalculateNormals();
                var n = tmp.normals;
                Object.Destroy(tmp);
                int count = V.Count;
                var verts = new List<Vector3>(V); verts.AddRange(V);
                var uvs = new List<Vector2>(UV); uvs.AddRange(UV);
                var norms = new List<Vector3>(n); foreach (var x in n) norms.Add(-x);
                var tris = new List<int>(T);
                for (int i = 0; i + 2 < T.Count; i += 3) { tris.Add(T[i] + count); tris.Add(T[i + 2] + count); tris.Add(T[i + 1] + count); }
                var m = new Mesh { name = name };
                m.SetVertices(verts); m.SetUVs(0, uvs); m.SetNormals(norms); m.SetTriangles(tris, 0);
                m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }

        // ------------------------------------------------------------------ palmate antlers

        /// <summary>
        /// One antler (left side when <paramref name="mirror"/> is false) in a frame where +x points outwards,
        /// +y up and +z forward. Units: metres for a head of ~0.5 m; scaled by the caller.
        /// </summary>
        internal static Mesh PalmateAntler(bool mirror, int seed)
        {
            var mb = new MB();
            var rnd = new System.Random(seed);
            float sx = mirror ? -1f : 1f;

            // beam: short tapered cylinder from the skull outwards
            var beamA = new Vector3(0f, 0f, 0f);
            var beamB = new Vector3(0.19f, 0.08f, -0.03f);
            Tube(mb, beamA, beamB, 0.045f, 0.035f, 8, 0f, 0.15f, mirror);

            // palm: star-shaped plate around C with tines on the upper/outer rim, slightly cupped forwards
            var C = new Vector3(0.37f, 0.24f, -0.02f);
            var axU = new Vector3(0.82f, 0.57f, 0f).normalized;     // outward-up (~35°)
            var axV = new Vector3(-0.6f, 0.78f, -0.1f).normalized;  // up-inward, slightly back
            var normal = Vector3.Cross(axU, axV).normalized;
            const int n = 72;
            var rim = new Vector2[n];
            float[] tineAng = { 20f, 45f, 68f, 90f, 110f, 132f, 152f, 172f };
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * 360f;
                // base outline: an elongated, flattened ellipse
                float rad = a * Mathf.Deg2Rad;
                float r = 1f / Mathf.Sqrt(Mathf.Pow(Mathf.Cos(rad) / 0.26f, 2) + Mathf.Pow(Mathf.Sin(rad) / 0.15f, 2));
                // tines along the upper rim (angles 10..180)
                foreach (var ta in tineAng)
                {
                    float d = Mathf.DeltaAngle(a, ta + (float)(rnd.NextDouble() * 4 - 2));
                    float tine = Mathf.Max(0f, 1f - Mathf.Abs(d) / 9f);
                    r += tine * tine * (0.07f + 0.03f * Mathf.Sin(ta));
                }
                // lower inner edge is drawn in towards the beam
                if (a > 200f && a < 300f) r *= 0.82f;
                rim[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r;
            }
            const float th = 0.022f;
            Vector3 P(Vector2 q, float side)
            {
                float cup = q.sqrMagnitude * 0.9f;               // cupped: rim bends forward
                return C + axU * q.x + axV * q.y + normal * (side * th + cup);
            }
            Vector2 U(Vector2 q) => new Vector2(0.5f + q.x * 1.4f, 0.5f + q.y * 1.4f);
            int cf = mb.Add(P(Vector2.zero, 1f), U(Vector2.zero));
            int cb = mb.Add(P(Vector2.zero, -1f), U(Vector2.zero));
            var front = new int[n]; var back = new int[n];
            for (int i = 0; i < n; i++)
            {
                front[i] = mb.Add(P(rim[i], 1f), U(rim[i]));
                back[i] = mb.Add(P(rim[i], -1f), U(rim[i]));
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                mb.Tri(cf, front[i], front[j], mirror);
                mb.Tri(cb, back[j], back[i], mirror);
                mb.Tri(front[i], back[i], back[j], mirror);
                mb.Tri(front[i], back[j], front[j], mirror);
            }
            // brow tine pointing forwards from the beam
            Tube(mb, beamB + new Vector3(-0.02f, 0f, 0f), beamB + new Vector3(0.05f, 0.09f, 0.16f), 0.025f, 0.006f, 6, 0.2f, 0.4f, mirror);

            if (mirror)
                for (int i = 0; i < mb.V.Count; i++) { var v = mb.V[i]; v.x *= -1f; mb.V[i] = v; }
            return mb.Build(mirror ? "WF_AntlerR" : "WF_AntlerL");
        }

        private static void Tube(MB mb, Vector3 a, Vector3 b, float ra, float rb, int sides, float v0, float v1, bool mirror)
        {
            var dir = (b - a).normalized;
            var side = Vector3.Cross(dir, Vector3.forward); if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, Vector3.up);
            side.Normalize(); var up = Vector3.Cross(side, dir);
            int baseA = mb.V.Count;
            for (int ring = 0; ring < 2; ring++)
            {
                var c = ring == 0 ? a : b; float r = ring == 0 ? ra : rb;
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    mb.Add(c + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * r, new Vector2(s / (float)sides, ring == 0 ? v0 : v1));
                }
            }
            for (int s = 0; s < sides; s++)
            {
                int i0 = baseA + s, i1 = baseA + s + 1, j0 = baseA + sides + 1 + s, j1 = j0 + 1;
                mb.Tri(i0, j0, i1, !mirror);
                mb.Tri(i1, j0, j1, !mirror);
            }
            int tip = mb.Add(b + dir * rb, new Vector2(0.5f, v1));
            for (int s = 0; s < sides; s++) mb.Tri(baseA + sides + 1 + s, tip, baseA + sides + 2 + s, !mirror);
        }

        internal static Texture2D AntlerTexture()
        {
            const int S = 128;
            var px = new Color32[S * S];
            var dark = new Color(0.36f, 0.29f, 0.22f); var light = new Color(0.86f, 0.8f, 0.68f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float d = Mathf.Clamp01(new Vector2(u - 0.5f, v - 0.5f).magnitude * 1.6f);
                    float grain = Mathf.PerlinNoise(u * 40f, v * 6f) * 0.5f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.5f;
                    var c = Color.Lerp(dark, light, Mathf.Clamp01(0.35f + d * 0.6f + (grain - 0.5f) * 0.35f));
                    px[y * S + x] = c;
                }
            return CoatPainter.Finish(px, S, S, "WF_AntlerTex");
        }

        // ------------------------------------------------------------------ bushy tail

        /// <summary>Curled bushy tail; frame: +y up, -z backwards (away from the body). Length ~1 m, scaled by caller.</summary>
        /// <summary>
        /// Ear tuft of a red squirrel: a fan of thin tapered hair strands growing upwards from the ear tip
        /// (+y up, +x outwards for the left ear). Unit length ~1, scaled by the caller.
        /// </summary>
        internal static Mesh EarTuft(bool mirror, int seed)
        {
            var mb = new MB();
            var rnd = new System.Random(seed);
            const int strands = 7;
            for (int i = 0; i < strands; i++)
            {
                float f = i / (float)(strands - 1) - 0.5f;                   // -0.5 .. 0.5 across the fan
                var a = new Vector3(f * 0.08f, 0f, (float)(rnd.NextDouble() - 0.5) * 0.04f);
                float len = 0.75f + 0.25f * (1f - Mathf.Abs(f) * 2f) + (float)rnd.NextDouble() * 0.1f;
                var b = new Vector3(f * 0.32f + 0.06f, len, -0.06f - (float)rnd.NextDouble() * 0.06f);
                Tube(mb, a, b, 0.045f, 0.004f, 5, 0f, 1f, mirror);
            }
            if (mirror)
                for (int i = 0; i < mb.V.Count; i++) { var v = mb.V[i]; v.x *= -1f; mb.V[i] = v; }
            return mb.Build(mirror ? "WF_EarTuftR" : "WF_EarTuftL");
        }

        internal static Mesh BushyTail(int seed)
        {
            var mb = new MB();
            var rnd = new System.Random(seed);
            // spine of the tail in the body's (z, y) plane: a tall plume rising behind the back, the tip curling forward
            // (red squirrel at rest). TailPose tips it back towards horizontal when the animal runs.
            var ctrl = new[]
            {
                new Vector2(0f, 0f), new Vector2(-0.13f, 0.07f), new Vector2(-0.22f, 0.3f), new Vector2(-0.22f, 0.58f),
                new Vector2(-0.14f, 0.84f), new Vector2(-0.02f, 0.98f), new Vector2(0.08f, 1f)
            };
            const int segs = 32, sides = 14;
            var rings = new List<int[]>();
            var axis = new List<(Vector3 p, Vector3 up, float r)>();
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                var p2 = CatmullChain(ctrl, t);
                var p2n = CatmullChain(ctrl, Mathf.Min(1f, t + 0.01f));
                var p = new Vector3(0f, p2.y, p2.x);
                var tan = (new Vector3(0f, p2n.y, p2n.x) - p); if (tan.sqrMagnitude < 1e-8f) tan = p - prev; tan.Normalize();
                var side = Vector3.right; var up = Vector3.Cross(tan, side).normalized;
                // thin at the root, a wide plume over most of the length, rounded tip
                float r = 0.21f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.9f + 0.08f)), 0.45f) * (0.3f + 0.7f * Mathf.Clamp01(t * 3.5f));
                var ring = new int[sides + 1];
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float fluff = 1f + 0.14f * (float)(rnd.NextDouble() - 0.5) + 0.09f * Mathf.Sin(a * 3f + t * 19f);
                    // flat plume: wide in the side view, narrow seen from behind
                    var off = (side * Mathf.Cos(a) * 0.5f + up * Mathf.Sin(a)) * r * fluff;
                    ring[s] = mb.Add(p + off, new Vector2(s / (float)sides, t));
                }
                rings.Add(ring);
                axis.Add((p, up, r));
                prev = p;
            }
            for (int i = 0; i < segs; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = rings[i][s], b = rings[i][s + 1], c = rings[i + 1][s], d = rings[i + 1][s + 1];
                    mb.Tri(a, c, b, false); mb.Tri(b, c, d, false);
                }
            // wispy fringe: fine hair strands along both edges of the plume, swept towards the tip
            for (int k = 0; k < 70; k++)
            {
                int i = 3 + rnd.Next(segs - 3);
                var (p, up, r) = axis[i];
                var tipDir = (axis[Mathf.Min(segs, i + 2)].p - p).normalized;
                float sgn = rnd.NextDouble() < 0.5 ? -1f : 1f;
                var lateral = Vector3.right * (float)(rnd.NextDouble() - 0.5) * 0.5f;
                var root = p + up * sgn * r * 0.85f + lateral * r;
                var dir = (up * sgn + tipDir * 0.9f + lateral).normalized;
                float len = r * (0.45f + 0.5f * (float)rnd.NextDouble());
                Tube(mb, root, root + dir * len, r * 0.09f, r * 0.012f, 4, 0f, 1f, false);
            }
            return mb.Build("WF_BushyTail");
        }

        private static Vector2 CatmullChain(Vector2[] p, float t)
        {
            int n = p.Length - 1;
            float f = Mathf.Clamp01(t) * n;
            int i = Mathf.Min(n - 1, Mathf.FloorToInt(f));
            float u = f - i;
            var p0 = p[Mathf.Max(0, i - 1)]; var p1 = p[i]; var p2 = p[i + 1]; var p3 = p[Mathf.Min(n, i + 2)];
            return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
        }

        internal static Texture2D FurTexture(Coat coat, string name)
        {
            const int S = 128;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S;
                    float streak = Mathf.PerlinNoise(u * 48f, v * 4f);
                    float under = Mathf.Abs(Mathf.Sin(u * Mathf.PI));          // underside of the tube is lighter
                    var c = Color.Lerp(coat.Base, coat.Light, 0.25f * (1f - under));
                    c = Color.Lerp(c, coat.Dark, Mathf.Clamp01((0.55f - streak) * 1.2f) * 0.5f);
                    c *= 0.85f + streak * 0.3f;
                    c.a = 1f;
                    px[y * S + x] = c;
                }
            return CoatPainter.Finish(px, S, S, name);
        }

        // ------------------------------------------------------------------ attaching

        /// <summary>
        /// Places a mesh under <paramref name="parent"/> with the given world-space pose, so that mesh x/y/z follow the
        /// creature root's right/up/forward. Scale is a world size factor.
        /// </summary>
        internal static GameObject Attach(string name, Transform parent, Transform root, Vector3 worldPos, float worldScale,
            Mesh mesh, Material mat, Quaternion extraRot)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetPositionAndRotation(worldPos, root.rotation * extraRot);
            go.transform.localScale = Vector3.one * worldScale;
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        /// <summary>
        /// Makes a creature material matte fur: no emission, no metal, no gloss map (Bjørn is fully metallic with a
        /// grey emission, the hare's material is very glossy through its gloss map).
        /// </summary>
        internal static void Matte(Material nm)
        {
            if (nm.HasProperty("_EmissionColor"))
            {
                nm.SetColor("_EmissionColor", Color.black);
                if (nm.HasProperty("_EmissionMap")) nm.SetTexture("_EmissionMap", null);
                nm.DisableKeyword("_EMISSION");
            }
            if (nm.HasProperty("_Glossiness")) nm.SetFloat("_Glossiness", Mathf.Min(nm.GetFloat("_Glossiness"), 0.22f));
            if (nm.HasProperty("_Metallic")) nm.SetFloat("_Metallic", 0f);
            if (nm.HasProperty("_MetallicGlossMap")) nm.SetTexture("_MetallicGlossMap", Texture2D.blackTexture);
            if (nm.HasProperty("_UseGlossmap")) nm.SetFloat("_UseGlossmap", 0f);
            if (nm.HasProperty("_MetalGloss")) nm.SetFloat("_MetalGloss", 0f);
            nm.DisableKeyword("_USEGLOSSMAP_ON");
        }

        internal static Material MaterialFrom(Material template, Texture2D tex, string name)
        {
            var m = new Material(template) { name = name };
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", null);
            Matte(m);
            return m;
        }
    }
}
