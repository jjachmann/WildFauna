using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Builds a completely new animal body for a creature prefab: a skinned mesh swept along the vanilla rig's bones
    /// (plus own bones where the rig lacks them, e.g. a long squirrel tail), a texture atlas painted procedurally from
    /// the <see cref="Coat"/>, and a material. The vanilla skeleton keeps driving it, so walk/run/attack/death
    /// animations still work, but nothing of the vanilla creature's mesh or texture is shown.
    ///
    /// Every part is a sweep of superelliptic cross-sections (<see cref="Prof"/>) along a Catmull-Rom centre line.
    /// UVs: u = around, v = along, each part in its own atlas rectangle, so the painter knows for every texel which
    /// part, which station and which side of the body it belongs to.
    /// </summary>
    internal static partial class BodyBuilder
    {
        internal const int Atlas = 512;
        private const string OwnPrefix = "WF_Bone";

        /// <summary>Result: everything needed to put the same body onto another copy of the rig (ragdoll).</summary>
        internal class Built
        {
            public Mesh Mesh;
            public Material Material;
            public string[] Bones;                 // bone names in mesh order
            public Matrix4x4[] Bind;
            public string RootBone;
            public List<OwnBone> Own = new List<OwnBone>();
            public Bounds LocalBounds;
            public Vector3 AntlerAnchor;           // root space: top of the skull
            /// <summary>Static head with a neck stump for trophies: +z = snout, +y = up, origin at the stump's base,
            /// in rig units (multiply by the creature's scale for life size).</summary>
            public Mesh TrophyMesh;
            public Matrix4x4 TrophyFromRoot;      // rest-pose root space → trophy mesh space
            public Transform AntlerParent;
        }

        internal class OwnBone { public string Name, Parent; public Vector3 LocalPos; public Quaternion LocalRot; public Vector3 LocalScale = Vector3.one; }

        // ------------------------------------------------------------------ parts

        private class Part
        {
            public PartKind Kind;
            public int Side;                       // -1 left, 1 right, 0 middle
            public List<Vector3> C = new List<Vector3>();
            public List<int> Bone = new List<int>();   // bone owning the segment that starts at control point i
            public Prof[] P;
            public bool ByIndex;                   // profile keys in chain index (else 0..1)
            public Vector3 LatRef, BRef;           // frame references (one of them is used)
            public int Rings, Sides;
            public RectInt Rect;
            public float Cup, Fluff;
            public float Unit = 1f;                // profile values are in units of the torso length
            public int Seed;
            public Func<float, float, Vector3, List<(int, float)>, List<(int, float)>> ExtraWeights;   // (s, a, pos, w) -> w
            // arc table
            public float[] TabS, TabL; public float Length;

            public int N => C.Count;

            public Vector3 Center(float s)
            {
                int n = C.Count - 1;
                s = Mathf.Clamp(s, 0f, n);
                int i = Mathf.Min(n - 1, Mathf.FloorToInt(s));
                float u = s - i;
                Vector3 p0 = C[Mathf.Max(0, i - 1)], p1 = C[i], p2 = C[i + 1], p3 = C[Mathf.Min(n, i + 2)];
                if (i == 0) p0 = p1 - (p2 - p1);
                if (i + 2 > n) p3 = p2 + (p2 - p1);
                // centripetal Catmull-Rom: no overshoot or loops where short and long bone segments meet
                float t0 = 0f, t1 = t0 + Knot(p0, p1), t2 = t1 + Knot(p1, p2), t3 = t2 + Knot(p2, p3);
                float t = Mathf.LerpUnclamped(t1, t2, u);
                var a1 = Mix(p0, p1, t0, t1, t); var a2 = Mix(p1, p2, t1, t2, t); var a3 = Mix(p2, p3, t2, t3, t);
                var b1 = Mix(a1, a2, t0, t2, t); var b2 = Mix(a2, a3, t1, t3, t);
                return Mix(b1, b2, t1, t2, t);
            }

            private static float Knot(Vector3 a, Vector3 b) => Mathf.Max(1e-4f, Mathf.Sqrt(Vector3.Distance(a, b)));
            private static Vector3 Mix(Vector3 a, Vector3 b, float ta, float tb, float t) => (tb - t) / (tb - ta) * a + (t - ta) / (tb - ta) * b;

            public void BuildTable()
            {
                int n = C.Count - 1, steps = Mathf.Max(8, n * 40);
                TabS = new float[steps + 1]; TabL = new float[steps + 1];
                var prev = Center(0f); float acc = 0f;
                for (int k = 0; k <= steps; k++)
                {
                    float s = n * k / (float)steps;
                    var p = Center(s); acc += Vector3.Distance(prev, p); prev = p;
                    TabS[k] = s; TabL[k] = acc;
                }
                Length = Mathf.Max(acc, 1e-4f);
            }

            /// <summary>Chain parameter at arc fraction f.</summary>
            public float SAt(float f)
            {
                float L = Mathf.Clamp01(f) * Length;
                int lo = 0, hi = TabL.Length - 1;
                while (hi - lo > 1) { int m = (lo + hi) / 2; if (TabL[m] < L) lo = m; else hi = m; }
                float seg = TabL[hi] - TabL[lo];
                return Mathf.Lerp(TabS[lo], TabS[hi], seg > 1e-6f ? (L - TabL[lo]) / seg : 0f);
            }

            public float FracAt(float s)
            {
                int n = C.Count - 1;
                float k = Mathf.Clamp(s, 0f, n) / n * (TabS.Length - 1);
                int i = Mathf.Min(TabS.Length - 2, Mathf.FloorToInt(k));
                return Mathf.Lerp(TabL[i], TabL[i + 1], k - i) / Length;
            }

            public Vector3 Tangent(float s)
            {
                // averaged over a stretch of the chain: cross-sections turn gradually at joints instead of folding
                float e = 0.22f;
                var t = Center(Mathf.Min(N - 1, s + e)) - Center(Mathf.Max(0f, s - e));
                return t.sqrMagnitude > 1e-12f ? t.normalized : Vector3.forward;
            }

            public void Frame(float s, out Vector3 T, out Vector3 A, out Vector3 B)
            {
                T = Tangent(s);
                if (BRef != Vector3.zero)
                {
                    var b = BRef - Vector3.Dot(BRef, T) * T;
                    if (b.sqrMagnitude < 1e-6f) b = Vector3.Cross(T, Vector3.right);
                    A = Vector3.Cross(b.normalized, T).normalized;
                }
                else
                {
                    var a = LatRef - Vector3.Dot(LatRef, T) * T;
                    if (a.sqrMagnitude < 1e-6f) a = Vector3.Cross(Vector3.up, T);
                    A = a.normalized;
                }
                B = Vector3.Cross(T, A).normalized;
            }

            public Prof ProfAt(float s)
            {
                float x = ByIndex ? s : FracAt(s);
                var p = Interp(P, x);
                return Unit == 1f ? p : new Prof(p.At, p.W * Unit, p.Up * Unit, p.Dn * Unit, p.Y * Unit, p.Sq);
            }

            /// <summary>Surface point at chain parameter s and angle a (radians); also returns the centre.</summary>
            public Vector3 Surface(float s, float a, out Vector3 centre)
            {
                Frame(s, out var T, out var A, out var B);
                var pr = ProfAt(s);
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                float e = 2f / Mathf.Max(0.5f, pr.Sq);
                float px = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * pr.W;
                float py = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), e) * (sn >= 0f ? pr.Up : pr.Dn);
                if (Cup != 0f && pr.W > 1e-5f) py -= Cup * pr.W * (1f - (px / pr.W) * (px / pr.W)) * 0.5f;
                centre = Center(s) + B * pr.Y;
                var off = A * px + B * py;
                if (Fluff > 0f)
                {
                    float f = Noise.Perlin(a * 1.3f + Seed * 0.37f, FracAt(s) * 9f + Seed * 0.11f) - 0.5f;
                    off *= 1f + f * 2f * Fluff;
                }
                return centre + off;
            }

            public List<(int, float)> Weights(float s)
            {
                var w = new List<(int, float)>();
                int n = C.Count - 1;
                s = Mathf.Clamp(s, 0f, n - 1e-4f);
                int i = Mathf.FloorToInt(s); float f = s - i;
                const float bw = 0.35f;
                float wPrev = i > 0 && f < bw ? 0.5f * (1f - f / bw) : 0f;
                float wNext = i + 1 < n && f > 1f - bw ? 0.5f * (1f - (1f - f) / bw) : 0f;
                w.Add((Bone[i], 1f - wPrev - wNext));
                if (wPrev > 0f) w.Add((Bone[i - 1], wPrev));
                if (wNext > 0f) w.Add((Bone[i + 1], wNext));
                return w;
            }
        }

        private static Prof Interp(Prof[] p, float x)
        {
            if (p == null || p.Length == 0) return Prof.R(0f, 0.05f);
            if (x <= p[0].At) return p[0];
            if (x >= p[p.Length - 1].At) return p[p.Length - 1];
            int i = 0; while (i < p.Length - 2 && x > p[i + 1].At) i++;
            var a = p[i]; var b = p[i + 1];
            float h = Mathf.Max(1e-5f, b.At - a.At), t = (x - a.At) / h;
            // cubic Hermite with averaged (clamped) slopes: smooth, little overshoot
            float H(Func<Prof, float> g)
            {
                float va = g(a), vb = g(b);
                float ma = i > 0 ? Slope(g(p[i - 1]), va, vb, p[i - 1].At, a.At, b.At) : (vb - va) / h;
                float mb = i + 2 < p.Length ? Slope(va, vb, g(p[i + 2]), a.At, b.At, p[i + 2].At) : (vb - va) / h;
                float t2 = t * t, t3 = t2 * t;
                return (2 * t3 - 3 * t2 + 1) * va + (t3 - 2 * t2 + t) * h * ma + (-2 * t3 + 3 * t2) * vb + (t3 - t2) * h * mb;
            }
            return new Prof(x, Mathf.Max(0f, H(q => q.W)), Mathf.Max(0f, H(q => q.Up)), Mathf.Max(0f, H(q => q.Dn)), H(q => q.Y), Mathf.Lerp(a.Sq, b.Sq, t));
        }

        private static float Slope(float v0, float v1, float v2, float x0, float x1, float x2)
        {
            float d0 = (v1 - v0) / Mathf.Max(1e-5f, x1 - x0), d1 = (v2 - v1) / Mathf.Max(1e-5f, x2 - x1);
            if (d0 * d1 <= 0f) return 0f;          // local extremum: flat (no overshoot)
            return (d0 + d1) * 0.5f;
        }

        // ------------------------------------------------------------------ build

        private class Ctx
        {
            public Transform Root, Visual;
            public Matrix4x4 ToRoot;
            public Dictionary<string, Transform> ByName = new Dictionary<string, Transform>();
            public List<Transform> Bones = new List<Transform>();
            public float U;
            public Vector3 Fwd, Up = Vector3.up, Right;
            public RigMap Rig;
            public BodyPlan Plan;
            public Built Out = new Built();
            public int NeckIdx, ChestIdx;
            public float Cell;                     // skin grid spacing (root space)
            // hair-card tiles: part kind -> (tile, representative part, angle of the tufts)
            public Dictionary<PartKind, (int Tile, Part Part, float Angle, float Darken)> Hair = new Dictionary<PartKind, (int, Part, float, float)>();
            public MeshData Mesh; public int SkinT0, SkinT1;   // skin triangles (occlusion is baked from them)

            public Transform T(string n) => n != null && ByName.TryGetValue(n, out var t) ? t : null;
            public Vector3 P(Transform t) => ToRoot.MultiplyPoint3x4(t.position);
            public Vector3 Dir(Vector3 v) => ToRoot.MultiplyVector(v);
            public int Idx(Transform t) { int i = Bones.IndexOf(t); if (i < 0) { Bones.Add(t); i = Bones.Count - 1; } return i; }
            public Vector3 BodyFrame(Vector3 v) => Right * v.x + Up * v.y + Fwd * v.z;
        }

        /// <summary>
        /// Replaces the visible body of <paramref name="go"/> (a creature prefab in its sculpted rest pose) with a
        /// procedural one. Returns null (and leaves the prefab untouched) when the rig is unknown.
        /// </summary>
        internal static Built Build(GameObject go, string rigName, BodyPlan plan, Coat coat, Material template, string name, bool trophy = true)
        {
            if (!RigMap.All.TryGetValue(rigName, out var rig) || rig == null || plan == null) return null;
            var x = new Ctx { Root = go.transform, Rig = rig, Plan = plan };
            x.Visual = go.transform.Find("Visual") ?? go.transform;
            x.ToRoot = go.transform.worldToLocalMatrix;
            foreach (var t in x.Visual.GetComponentsInChildren<Transform>(true))
                if (!x.ByName.ContainsKey(t.name)) x.ByName[t.name] = t;

            var hipT = x.T(rig.Body[0]); var headT = x.T(rig.Head);
            int neckIdx = Array.FindIndex(rig.Body, b => b.StartsWith("Neck"));
            var neckT = neckIdx >= 0 ? x.T(rig.Body[neckIdx]) : null;
            if (hipT == null || headT == null || neckT == null) { WildFaunaPlugin.Log.LogWarning($"{name}: rig {rigName} incomplete"); return null; }
            x.NeckIdx = neckIdx + 1;                                      // +1: rump point in front
            x.ChestIdx = Array.IndexOf(rig.Body, rig.Chest) + 1;
            var hip = x.P(hipT);
            x.U = Mathf.Max(0.05f, Vector3.Distance(hip, x.P(neckT)));
            var f = x.P(headT) - hip; f.y = 0f;
            x.Fwd = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            x.Right = Vector3.Cross(x.Up, x.Fwd).normalized;
            float U = x.U;
            WildFaunaPlugin.Log.LogDebug($"BODY {name}: U={U:0.000} hip={hip} neck={x.P(neckT)} head={x.P(headT)} fwd={x.Fwd} rootScale={go.transform.lossyScale} hipLossy={hipT.lossyScale} visual={x.Visual.lossyScale}");

            var parts = new List<Part>();

            // ---------------- body: rump → hip → spine → neck → head joint
            var body = new Part { Kind = PartKind.Body, ByIndex = true, P = plan.Body, LatRef = x.Right, Rings = 34, Sides = 22,
                Rect = new RectInt(0, 0, 256, 512), Fluff = plan.Fluff, Seed = 1 };
            var rump = hip - x.Fwd * plan.RumpExt * U + x.Up * plan.RumpDrop * U;
            body.C.Add(rump); body.Bone.Add(x.Idx(hipT));
            foreach (var bn in rig.Body)
            {
                var t = x.T(bn); if (t == null) continue;
                body.C.Add(x.P(t)); body.Bone.Add(x.Idx(t));
            }
            // a spine joint sitting right next to the previous one (deer: pelvis/spine) makes the centre line kink;
            // spread it out (only the shape uses these points, the skin weights follow the bones anyway)
            for (int i = 2; i < body.C.Count - 1; i++)
            {
                float a = Vector3.Distance(body.C[i - 1], body.C[i]), b = Vector3.Distance(body.C[i], body.C[i + 1]);
                if (a < 0.4f * b) body.C[i] = Vector3.Lerp(body.C[i - 1], body.C[i + 1], 0.38f);
            }
            parts.Add(body);

            // ---------------- head
            var snout = x.Dir(headT.TransformDirection(rig.Snout)).normalized;
            var headRight = Vector3.Cross(x.Up, snout); if (headRight.sqrMagnitude < 1e-4f) headRight = x.Right; headRight.Normalize();
            if (plan.HeadPitch != 0f) snout = Quaternion.AngleAxis(plan.HeadPitch, headRight) * snout;
            var headUp = Vector3.Cross(snout, headRight).normalized;
            var hp = x.P(headT) + headRight * plan.HeadShift.x * U + headUp * plan.HeadShift.y * U + snout * plan.HeadShift.z * U;
            var head = new Part { Kind = PartKind.Head, P = plan.Head, LatRef = headRight, Rings = 22, Sides = 18, Rect = new RectInt(256, 0, 128, 256),
                Fluff = plan.Fluff * 0.5f, Seed = 2 };
            int hb = x.Idx(headT);
            head.C.Add(hp - snout * plan.HeadBack * U); head.Bone.Add(hb);
            head.C.Add(hp + snout * plan.HeadLen * U * 0.5f); head.Bone.Add(hb);
            head.C.Add(hp + snout * plan.HeadLen * U); head.Bone.Add(hb);
            var jawT = plan.Jaw ? x.T(rig.Jaw) : null;
            if (jawT != null)
            {
                int jb = x.Idx(jawT);
                head.ExtraWeights = (s, a, pos, w) =>
                {
                    float tn = head.FracAt(s);
                    float j = 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0f, -0.6f, Mathf.Sin(a))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.75f, tn));
                    if (j <= 0f) return w;
                    var r = w.Select(q => (q.Item1, q.Item2 * (1f - j))).ToList(); r.Add((jb, j)); return r;
                };
            }
            parts.Add(head);
            head.Unit = U; head.BuildTable();
            {
                float sTop = head.SAt(0.32f);
                x.Out.AntlerAnchor = head.Surface(sTop, Mathf.PI * 0.5f, out _);
                x.Out.AntlerParent = headT;
            }

            // ---------------- ears
            if (plan.Ear != null && plan.EarLen > 0f)
                foreach (int side in new[] { -1, 1 })
                {
                    var bones = side < 0 ? rig.EarL : rig.EarR;
                    var e0 = bones != null && bones.Length > 0 ? x.T(bones[0]) : null;
                    var e1 = bones != null && bones.Length > 1 ? x.T(bones[1]) : e0;
                    if (e0 == null) { e0 = headT; e1 = headT; }
                    float s = head.SAt(plan.EarT);
                    float ang = side > 0 ? plan.EarA * Mathf.Deg2Rad : Mathf.PI - plan.EarA * Mathf.Deg2Rad;
                    var surf = head.Surface(s, ang, out var cen);
                    head.Frame(s, out var hT, out var hA, out var hB);
                    var baseP = Vector3.Lerp(surf, cen, 0.12f);
                    var d = (hA * plan.EarDir.x * side + hB * plan.EarDir.y + hT * plan.EarDir.z).normalized;
                    var ear = new Part { Kind = PartKind.Ear, Side = side, P = plan.Ear, Rings = 9, Sides = 10, Rect = new RectInt(384, 0, 64, 128),
                        Cup = plan.EarCup, BRef = plan.EarFacesOut ? hA * side : hT, Seed = 3 + side };
                    float L = plan.EarLen * U;
                    ear.C.Add(baseP); ear.Bone.Add(x.Idx(e0));
                    ear.C.Add(baseP + d * L * 0.5f); ear.Bone.Add(x.Idx(e1));
                    ear.C.Add(baseP + d * L); ear.Bone.Add(x.Idx(e1));
                    parts.Add(ear);
                }

            // ---------------- tail
            if (plan.Tail != null && plan.TailLen > 0f)
            {
                var tail = new Part { Kind = PartKind.Tail, P = plan.Tail, LatRef = -x.Right, Rings = 18, Sides = 14, Rect = new RectInt(384, 128, 64, 256),
                    Fluff = plan.Fluff * 1.5f, Seed = 5 };
                var rigTail = rig.Tail.Select(x.T).Where(t => t != null).ToList();
                var t0 = rigTail.Count > 0 ? rigTail[0] : hipT;
                float L = plan.TailLen * U;
                if (plan.TailBones > 0 && plan.TailCurve != null && plan.TailCurve.Length >= 2)
                {
                    // own bones along the designed curve, parented to the hip (vanilla tail bones curl and wag)
                    var root = x.P(t0);
                    t0 = hipT;
                    var curve = new Part { LatRef = x.Right };
                    foreach (var c in plan.TailCurve) curve.C.Add(root - x.Fwd * c.x * L + x.Up * c.y * L);
                    curve.BuildTable();
                    Transform parent = t0;
                    var pts = new List<Vector3>();
                    for (int k = 0; k <= plan.TailBones; k++) pts.Add(curve.Center(curve.SAt(k / (float)plan.TailBones)));
                    for (int k = 0; k < plan.TailBones; k++)
                    {
                        var bgo = new GameObject(OwnPrefix + "Tail" + k);
                        bgo.transform.SetParent(parent, false);
                        var wp = x.Root.TransformPoint(pts[k]);
                        var dir = x.Root.TransformDirection(pts[k + 1] - pts[k]);
                        bgo.transform.SetPositionAndRotation(wp, Quaternion.LookRotation(dir, x.Root.TransformDirection(x.Fwd)));
                        x.Out.Own.Add(new OwnBone { Name = bgo.name, Parent = parent.name, LocalPos = bgo.transform.localPosition, LocalRot = bgo.transform.localRotation });
                        x.ByName[bgo.name] = bgo.transform;
                        tail.C.Add(pts[k]); tail.Bone.Add(x.Idx(bgo.transform));
                        parent = bgo.transform;
                    }
                    tail.C.Add(pts[plan.TailBones]); tail.Bone.Add(x.Idx(parent));
                    var rigComp = x.Visual.gameObject.AddComponent<TailRig>();
                    rigComp.Bones = x.Out.Own.Select(o => x.T(o.Name)).ToArray();
                    rigComp.RunLower = plan.TailRunLower;
                    rigComp.Setup(x.Root.TransformDirection(x.Right));
                }
                else
                {
                    // follow the rig's tail bones, cut or extended to the wanted length
                    var pts = rigTail.Select(t => x.P(t)).ToList();
                    if (pts.Count == 1) pts.Add(pts[0] + x.Dir(t0.TransformDirection(rigName == "Hare" || rigName == "Bjorn" ? Vector3.up : Vector3.right)).normalized * L);
                    float acc = 0f;
                    tail.C.Add(pts[0]); tail.Bone.Add(x.Idx(rigTail.Count > 0 ? rigTail[0] : hipT));
                    for (int k = 1; k < pts.Count && acc < L; k++)
                    {
                        float seg = Vector3.Distance(pts[k - 1], pts[k]);
                        var bone = rigTail[Mathf.Min(k, rigTail.Count - 1)];
                        if (acc + seg >= L || k == pts.Count - 1)
                        {
                            var dir = (pts[k] - pts[k - 1]).normalized;
                            tail.C.Add(pts[k - 1] + dir * (L - acc)); tail.Bone.Add(x.Idx(bone));
                            acc = L; break;
                        }
                        tail.C.Add(pts[k]); tail.Bone.Add(x.Idx(bone)); acc += seg;
                    }
                    if (tail.C.Count < 2) tail.C.Add(pts[0] - x.Fwd * L);
                    while (tail.Bone.Count < tail.C.Count) tail.Bone.Add(tail.Bone[tail.Bone.Count - 1]);
                }
                // the rig's tail root can sit well behind the rump: let the tail grow out of the body
                if (Vector3.Distance(rump, tail.C[0]) > 0.05f * U && Vector3.Dot(tail.C[0] - rump, x.Fwd) < 0f)
                {
                    tail.C.Insert(0, Vector3.Lerp(rump, tail.C[0], 0.2f));
                    tail.Bone.Insert(0, x.Idx(hipT));
                }
                parts.Add(tail);
            }

            // ---------------- legs
            var legTops = new List<(Vector3 p, float r, int bone)>();
            void Leg(string[] chain, LegPlan lp, PartKind kind, int side)
            {
                if (chain == null || lp == null || lp.P == null) return;
                var ts = chain.Select(x.T).ToList();
                if (ts.Any(t => t == null)) { WildFaunaPlugin.Log.LogWarning($"{name}: leg bone missing in {string.Join(",", chain)}"); return; }
                var leg = new Part { Kind = kind, Side = side, ByIndex = true, P = lp.P, LatRef = x.Right, Rings = 18, Sides = 12,
                    Rect = kind == PartKind.FrontLeg ? new RectInt(256, 256, 64, 256) : new RectInt(320, 256, 64, 256), Fluff = plan.Fluff * 0.6f, Seed = 7 + side };
                var p0 = x.P(ts[0]); var p1 = x.P(ts[1]);
                if (lp.StartAt > 0f) p0 = Vector3.Lerp(p0, p1, lp.StartAt);
                leg.C.Add(p0 + (p0 - p1).normalized * lp.TopExt * U); leg.Bone.Add(x.Idx(ts[0]));
                leg.C.Add(p0); leg.Bone.Add(x.Idx(ts[0]));
                for (int k = 1; k < ts.Count; k++) { leg.C.Add(x.P(ts[k])); leg.Bone.Add(x.Idx(ts[k])); }
                if (lp.Paw > 0f)
                {
                    var last = x.P(ts[ts.Count - 1]);
                    var tip = last + x.Fwd * lp.Paw * U; tip.y = lp.ToeY * U;
                    leg.C.Add(tip); leg.Bone.Add(x.Idx(ts[ts.Count - 1]));
                }
                parts.Add(leg);
                var top = Interp(lp.P, 1f);
                legTops.Add((p0, Mathf.Max(top.W, Mathf.Max(top.Up, top.Dn)) * U, x.Idx(ts[0])));
            }
            Leg(rig.FrontL, plan.Front, PartKind.FrontLeg, -1); Leg(rig.FrontR, plan.Front, PartKind.FrontLeg, 1);
            Leg(rig.HindL, plan.Hind, PartKind.HindLeg, -1); Leg(rig.HindR, plan.Hind, PartKind.HindLeg, 1);
            // flanks/shoulders follow the legs a little
            body.ExtraWeights = (s, a, pos, w) =>
            {
                float sum = 0f; var extra = new List<(int, float)>();
                foreach (var (p, r, bone) in legTops)
                {
                    float d = Vector3.Distance(pos, p);
                    float k = 0.55f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r * 0.4f, r * 2.2f, d)));
                    if (k > 0.001f) { extra.Add((bone, k)); sum += k; }
                }
                if (sum <= 0f) return w;
                float keep = Mathf.Max(0.3f, 1f - sum);
                float scaleExtra = sum > 0.7f ? 0.7f / sum : 1f;
                var r2 = w.Select(q => (q.Item1, q.Item2 * keep)).ToList();
                foreach (var e in extra) r2.Add((e.Item1, e.Item2 * scaleExtra));
                return r2;
            };

            // ---------------- extras (bell, hump)
            foreach (var ex in plan.Extras)
            {
                var bt = ex.Bone == "head" ? headT : ex.Bone == "neck" ? neckT : ex.Bone == "chest" ? (x.T(rig.Chest) ?? neckT) : hipT;
                var start = x.P(bt) + x.BodyFrame(ex.Pos) * U;
                var dir = x.BodyFrame(ex.Dir).normalized;
                var e = new Part { Kind = PartKind.Extra, P = ex.P, LatRef = x.Right, Rings = 10, Sides = 10, Rect = new RectInt(448, 0, 64, 384), Seed = 9 };
                if (Mathf.Abs(Vector3.Dot(dir, x.Right)) > 0.9f) e.LatRef = x.Fwd;
                int bi = x.Idx(bt);
                e.C.Add(start); e.Bone.Add(bi); e.C.Add(start + dir * ex.Len * U * 0.5f); e.Bone.Add(bi); e.C.Add(start + dir * ex.Len * U); e.Bone.Add(bi);
                parts.Add(e);
            }

            foreach (var p in parts) { p.Unit = U; if (p.TabS == null) p.BuildTable(); }

            // ---------------- mesh (+ atlas and trophy head: cached on disk, generating them is the slow part)
            string cacheKey = CacheKey(x, name, trophy);
            Color32[] atlasPx = null; MeshData trophyData = null;
            if (!LoadCache(cacheKey, trophy, out var mesh, out atlasPx, out trophyData))
            {
                mesh = new MeshData();
                // one continuous skin for everything thick; thin ear shells stay explicit sweeps
                var skin = MakeSkin(parts, x);
                int skinT0 = mesh.T.Count;
                int sv = SkinMesh(mesh, skin, x.Cell, true, plan.SkinVerts);
                x.Mesh = mesh; x.SkinT0 = skinT0; x.SkinT1 = mesh.T.Count;
                foreach (var p in parts.Where(q => q.Kind == PartKind.Ear)) Sweep(mesh, p, x);
                WildFaunaPlugin.Log.LogDebug($"{name}: skin {sv} cells, {mesh.V.Count} vertices, cell {x.Cell / U:0.000} U");
                Eyes(mesh, head, x, hb);
                // hair cards: one texture tile (strands coloured like that part) per tufted part kind, at most three
                foreach (var tuft in plan.Tufts)
                {
                    if (x.Hair.ContainsKey(tuft.On) || x.Hair.Count >= 3) continue;
                    var rep = parts.FirstOrDefault(q => q.Kind == tuft.On);
                    if (rep != null) x.Hair[tuft.On] = (x.Hair.Count, rep, (tuft.A0 + tuft.A1) * 0.5f * Mathf.Deg2Rad, tuft.Darken);
                }
                foreach (var tuft in plan.Tufts)
                    foreach (var p in parts.Where(q => q.Kind == tuft.On)) Tufts(mesh, p, tuft, x);
                atlasPx = Paint(parts, plan, coat, x);
                if (trophy)
                    try { trophyData = TrophyData(x, body, head, parts); }
                    catch (Exception e) { WildFaunaPlugin.Log.LogWarning($"{name}: trophy head failed: {e.Message}"); }
                SaveCache(cacheKey, mesh, atlasPx, trophyData);
            }

            // ---------------- renderer
            var animator = x.Visual.GetComponentInChildren<Animator>(true);
            var holder = animator != null ? animator.transform : x.Visual;
            var rgo = new GameObject("WF_Body");
            rgo.layer = holder.gameObject.layer;
            rgo.transform.SetParent(holder, false);
            var smr = rgo.AddComponent<SkinnedMeshRenderer>();
            var toLocal = rgo.transform.worldToLocalMatrix * x.Root.localToWorldMatrix;
            var m = mesh.ToMesh(name + "_body", toLocal, rgo.transform.worldToLocalMatrix * x.Root.localToWorldMatrix);
            var bind = x.Bones.Select(b => b.worldToLocalMatrix * rgo.transform.localToWorldMatrix).ToArray();
            m.bindposes = bind;
            smr.sharedMesh = m;
            smr.bones = x.Bones.ToArray();
            smr.rootBone = hipT;
            smr.updateWhenOffscreen = false;
            smr.quality = SkinQuality.Bone4;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // bounds in root-bone space, generous for animation
            var toBone = hipT.worldToLocalMatrix * x.Root.localToWorldMatrix;
            var bmin = Vector3.positiveInfinity; var bmax = Vector3.negativeInfinity;
            foreach (var v in mesh.V) { var q = toBone.MultiplyPoint3x4(v); bmin = Vector3.Min(bmin, q); bmax = Vector3.Max(bmax, q); }
            var bounds = new Bounds((bmin + bmax) * 0.5f, (bmax - bmin) * 1.5f);
            smr.localBounds = bounds;

            var tex = CoatPainter.Finish((Color32[])atlasPx.Clone(), Atlas, Atlas, name + "_atlas");
            var mat = new Material(template) { name = name + "_mat" };
            mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
            Parts.Matte(mat);
            // fur has hardly any sheen: thin hair cards at grazing angles otherwise mirror the (blue) sky
            foreach (var g in new[] { "_Glossiness", "_GlossMapScale", "_Smoothness", "_SpecularIntensity", "_SpecInt" })
                if (mat.HasProperty(g)) mat.SetFloat(g, 0.02f);
            if (!_propsLogged) { _propsLogged = true; LogShaderProps(mat); }
            mat.DisableKeyword("_SNAPNOISETOPIXEL_ON");
            if (mat.HasProperty("_SnapNoiseToPixel")) mat.SetFloat("_SnapNoiseToPixel", 0f);
            smr.sharedMaterial = mat;

            // hide the vanilla body; the LOD group now only knows our renderer
            foreach (var r in x.Visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r != smr) r.gameObject.SetActive(false);
            foreach (var lg in go.GetComponentsInChildren<LODGroup>(true))
                lg.SetLODs(new[] { new LOD(0.004f, new Renderer[] { smr }) });
            foreach (var le in go.GetComponentsInChildren<LevelEffects>(true)) le.m_mainRender = smr;
            // animations key bone scales (Bjorn shrinks its bones, wolf ears get squashed): keep the rest scale
            var guarded = holder.GetComponentsInChildren<Transform>(true)
                .Where(t => t != holder && t != rgo.transform && t.GetComponent<LevelEffects>() == null && t.GetComponent<Renderer>() == null).ToArray();
            x.Visual.gameObject.AddComponent<BoneScaleGuard>().Setup(guarded);

            x.Out.Mesh = m; x.Out.Material = mat; x.Out.Bind = bind; x.Out.Bones = x.Bones.Select(b => b.name).ToArray();
            x.Out.RootBone = hipT.name; x.Out.LocalBounds = bounds;
            if (trophy && trophyData != null) TrophyMesh(x, body, head, trophyData, name);
            return x.Out;
        }

        /// <summary>Head, ears, eyes and a neck stump (root space) for the trophy.</summary>
        private static MeshData TrophyData(Ctx x, Part body, Part head, List<Part> parts)
        {
            var m = new MeshData();
            TrophyFrame(x, body, head, out var o, out var fwd, out var f0);
            // neck and head as one skin, cut flat at the stump
            var sk = new Skin { Size = x.U };
            sk.Fields.Add(TrimField(MakeField(body, 0f, x.Cell * 0.6f), f0 - 0.06f));
            sk.Fields.Add(MakeField(head, x.Plan.HeadBlend * x.U, x.Cell * 0.6f));
            sk.Clip = true; sk.ClipO = o; sk.ClipN = -fwd;
            SkinMesh(m, sk, x.Cell, false, x.Plan.SkinVerts / 3);
            foreach (var p in parts.Where(q => q.Kind == PartKind.Ear)) Sweep(m, p, x);
            Eyes(m, head, x, 0);
            foreach (var tuft in x.Plan.Tufts.Where(t => t.On == PartKind.Head || t.On == PartKind.Ear))
                foreach (var p in parts.Where(q => q.Kind == tuft.On)) Tufts(m, p, tuft, x);
            return m;
        }

        private static void TrophyFrame(Ctx x, Part body, Part head, out Vector3 o, out Vector3 fwd, out float f0)
        {
            f0 = body.FracAt(Mathf.Max(1f, x.NeckIdx - 0.15f));
            o = body.Center(body.SAt(f0));
            var nose = head.Center(head.SAt(1f));
            fwd = (nose - o).normalized;
        }

        /// <summary>Static trophy mesh: +z = snout, +y = up, origin at the neck stump.</summary>
        private static void TrophyMesh(Ctx x, Part body, Part head, MeshData m, string name)
        {
            TrophyFrame(x, body, head, out var o, out var fwd, out _);
            var up = (x.Up - Vector3.Dot(x.Up, fwd) * fwd).normalized;
            var right = Vector3.Cross(up, fwd).normalized;
            var mtx = new Matrix4x4(new Vector4(right.x, up.x, fwd.x, 0f), new Vector4(right.y, up.y, fwd.y, 0f), new Vector4(right.z, up.z, fwd.z, 0f), new Vector4(0f, 0f, 0f, 1f));
            mtx = mtx * Matrix4x4.Translate(-o);
            var mesh = new Mesh { name = name + "_trophy" };
            mesh.SetVertices(m.V.Select(v => mtx.MultiplyPoint3x4(v)).ToList());
            mesh.SetNormals(m.N.Select(n => mtx.MultiplyVector(n).normalized).ToList());
            mesh.SetUVs(0, m.UV);
            mesh.SetTriangles(m.T, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            x.Out.TrophyMesh = mesh;
            x.Out.TrophyFromRoot = mtx;
        }

        /// <summary>Puts an already built body onto another copy of the rig (the creature's ragdoll).</summary>
        internal static SkinnedMeshRenderer Apply(GameObject target, Built b)
        {
            var visual = target.transform;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            foreach (var o in b.Own)
            {
                if (byName.ContainsKey(o.Name) || !byName.TryGetValue(o.Parent, out var par)) continue;
                var go = new GameObject(o.Name);
                go.transform.SetParent(par, false);
                go.transform.localPosition = o.LocalPos; go.transform.localRotation = o.LocalRot; go.transform.localScale = o.LocalScale;
                byName[o.Name] = go.transform;
            }
            var bones = new Transform[b.Bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!byName.TryGetValue(b.Bones[i], out bones[i])) { WildFaunaPlugin.Log.LogWarning($"{target.name}: bone {b.Bones[i]} missing"); return null; }
            if (!byName.TryGetValue(b.RootBone, out var rootBone)) rootBone = bones[0];
            var old = target.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var holder = old.Length > 0 ? old[0].transform.parent : target.transform;
            var rgo = new GameObject("WF_Body");
            rgo.transform.SetParent(holder, false);
            var smr = rgo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = b.Mesh; smr.bones = bones; smr.rootBone = rootBone; smr.sharedMaterial = b.Material;
            smr.localBounds = b.LocalBounds; smr.updateWhenOffscreen = true;
            foreach (var r in old) r.gameObject.SetActive(false);
            foreach (var lg in target.GetComponentsInChildren<LODGroup>(true)) lg.SetLODs(new[] { new LOD(0.004f, new Renderer[] { smr }) });
            return smr;
        }

        // ------------------------------------------------------------------ mesh assembly

        private class MeshData
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<BoneWeight> W = new List<BoneWeight>();
            public readonly List<int> T = new List<int>();
            public readonly List<float> Occ = new List<float>();   // ambient occlusion per vertex (skin only, else 1)

            public int Add(Vector3 v, Vector3 n, Vector2 uv, List<(int, float)> w)
            {
                V.Add(v); N.Add(n); UV.Add(uv); W.Add(ToBW(w)); Occ.Add(1f); return V.Count - 1;
            }

            public void AddRaw(Vector3 v, Vector3 n, Vector2 uv, BoneWeight w, float occ) { V.Add(v); N.Add(n); UV.Add(uv); W.Add(w); Occ.Add(occ); }

            /// <summary>Triangle with its front face towards <paramref name="outward"/>.</summary>
            public void Tri(int a, int b, int c, Vector3 outward)
            {
                var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(n, outward) < 0f) { T.Add(a); T.Add(c); T.Add(b); } else { T.Add(a); T.Add(b); T.Add(c); }
            }

            public Mesh ToMesh(string name, Matrix4x4 pos, Matrix4x4 dir)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V.Select(v => pos.MultiplyPoint3x4(v)).ToList());
                m.SetNormals(N.Select(n => dir.MultiplyVector(n).normalized).ToList());
                m.SetUVs(0, UV);
                m.boneWeights = W.ToArray();
                m.SetTriangles(T, 0);
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }

            private static BoneWeight ToBW(List<(int, float)> w)
            {
                var merged = new Dictionary<int, float>();
                foreach (var (b, f) in w) if (f > 0f) merged[b] = (merged.TryGetValue(b, out var o) ? o : 0f) + f;
                var top = merged.OrderByDescending(k => k.Value).Take(4).ToList();
                float sum = top.Sum(k => k.Value); if (sum <= 0f) { return new BoneWeight { boneIndex0 = 0, weight0 = 1f }; }
                var bw = new BoneWeight();
                for (int i = 0; i < top.Count; i++)
                {
                    float v = top[i].Value / sum;
                    switch (i)
                    {
                        case 0: bw.boneIndex0 = top[i].Key; bw.weight0 = v; break;
                        case 1: bw.boneIndex1 = top[i].Key; bw.weight1 = v; break;
                        case 2: bw.boneIndex2 = top[i].Key; bw.weight2 = v; break;
                        case 3: bw.boneIndex3 = top[i].Key; bw.weight3 = v; break;
                    }
                }
                return bw;
            }
        }

        private static List<(int, float)> WeightsAt(Part p, float s, float a, Vector3 pos)
        {
            var w = p.Weights(s);
            return p.ExtraWeights != null ? p.ExtraWeights(s, a, pos, w) : w;
        }

        /// <summary>Around-coordinate of angle <paramref name="a"/>: 0..1 starting at the belly seam.</summary>
        private static float UOf(float a) => Mathf.Repeat((a - Seam) / (Mathf.PI * 2f), 1f);

        /// <summary>Atlas UV of a part point; u may run a little past 0..1 (see <see cref="UMargin"/>).</summary>
        private static Vector2 UVOf(Part p, float frac, float u)
        {
            // half a texel inset so bilinear filtering stays inside the part's rectangle
            float x0 = p.Rect.x + 1f, w = p.Rect.width - 2f, y0 = p.Rect.y + 1f, h = p.Rect.height - 2f;
            // right-side parts share the left part's rectangle mirrored (inner thigh stays inside)
            if (p.Side > 0) u = 1f - u;
            float uu = (Mathf.Clamp(u, -UMargin, 1f + UMargin) + UMargin) / (1f + 2f * UMargin);
            return new Vector2((x0 + uu * w) / Atlas, (y0 + Mathf.Clamp01(frac) * h) / Atlas);
        }

        /// <summary>Angle painted at texel column xx of a part rectangle (inverse of <see cref="UVOf"/>).</summary>
        private static float AngleAtTexel(RectInt r, int xx)
        {
            float uu = Mathf.Clamp01((xx - 1f) / Mathf.Max(1f, r.width - 2f));
            return Seam + (uu * (1f + 2f * UMargin) - UMargin) * Mathf.PI * 2f;
        }

        private static void Sweep(MeshData m, Part p, Ctx x, float f0 = 0f, float f1 = 1f)
        {
            int R = p.Rings, S = p.Sides;
            var idx = new int[R + 1, S + 1];
            var orient = new Vector3[R + 1, S + 1];
            float n1 = p.N - 1;
            for (int i = 0; i <= R; i++)
            {
                float frac = i / (float)R;
                // the very ends are closed by caps a hair inside
                float ff = Mathf.Lerp(f0, f1, frac);
                float s = p.SAt(Mathf.Lerp(0.004f, 0.996f, ff));
                for (int k = 0; k <= S; k++)
                {
                    float a = Seam + k / (float)S * Mathf.PI * 2f;
                    var pos = p.Surface(s, a, out var cen);
                    // normal from the surface derivatives
                    const float da = 0.02f;
                    var pa = p.Surface(s, a + da, out _) - p.Surface(s, a - da, out _);
                    float ds = Mathf.Max(0.005f, n1 * 0.01f);
                    var ps = p.Surface(Mathf.Min(n1, s + ds), a, out _) - p.Surface(Mathf.Max(0f, s - ds), a, out _);
                    var nrm = Vector3.Cross(pa, ps);
                    if (nrm.sqrMagnitude < 1e-12f) nrm = pos - cen;
                    if (p.Cup != 0f)
                    {
                        // cupped thin shell (ears): the centre line can lie outside the shell, so orient by the side of
                        // the cross-section instead (front half faces +B, back half -B)
                        p.Frame(s, out _, out var fa, out var fb);
                        var want = fb * Mathf.Sign(Mathf.Sin(a) + 1e-4f) + fa * Mathf.Cos(a) * 0.3f;
                        if (Vector3.Dot(nrm, want) < 0f) nrm = -nrm;
                    }
                    else if (Vector3.Dot(nrm, pos - cen) < 0f) nrm = -nrm;
                    // thin ear shells: derivative normals come out unreliable (dark ears); shade them like a rounded
                    // cone instead (radial from a point below the ear base)
                    orient[i, k] = nrm.normalized;   // true face direction: decides the winding
                    if (p.Kind == PartKind.Ear) nrm = pos - (p.C[0] - (p.C[p.N - 1] - p.C[0]) * 0.8f);
                    idx[i, k] = m.Add(pos, nrm.normalized, UVOf(p, ff, k / (float)S), WeightsAt(p, s, a, pos));
                }
            }
            for (int i = 0; i < R; i++)
                for (int k = 0; k < S; k++)
                {
                    int a = idx[i, k], b = idx[i, k + 1], c = idx[i + 1, k], d = idx[i + 1, k + 1];
                    var outward = orient[i, k] + orient[i, k + 1] + orient[i + 1, k] + orient[i + 1, k + 1];
                    m.Tri(a, c, b, outward); m.Tri(b, c, d, outward);
                }
            // caps
            foreach (int end in new[] { 0, R })
            {
                float s = end == 0 ? p.SAt(f0) : p.SAt(f1);
                var tan = p.Tangent(s) * (end == 0 ? -1f : 1f);
                var pr = p.ProfAt(s);
                var cen = p.Center(s) + Vector3.zero;
                p.Frame(s, out _, out _, out var B);
                cen += B * pr.Y + tan * Mathf.Min(pr.W, Mathf.Max(pr.Up, pr.Dn)) * 0.35f;
                int c = m.Add(cen, tan, UVOf(p, end == 0 ? f0 : f1, 0.5f), WeightsAt(p, s, 0f, cen));
                for (int k = 0; k < S; k++) m.Tri(c, idx[end, k], idx[end, k + 1], tan);
            }
        }

        /// <summary>
        /// Almond-shaped eyes set into the skull (only the front of the eyeball shows), long axis along the face.
        /// UV: v = 0 at the front pole (pupil), u = 0.25 points up.
        /// </summary>
        private static void Eyes(MeshData m, Part head, Ctx x, int headBone)
        {
            var plan = x.Plan;
            if (plan.EyeSize <= 0f) return;
            float r = plan.EyeSize * x.U;
            var rect = new RectInt(448, 448, 64, 64);
            foreach (int side in new[] { -1, 1 })
            {
                float s = head.SAt(plan.EyeT);
                float a = side > 0 ? plan.EyeA * Mathf.Deg2Rad : Mathf.PI - plan.EyeA * Mathf.Deg2Rad;
                var surf = head.Surface(s, a, out var cen);
                var outward = (surf - cen).normalized;
                var c = surf - outward * r * 0.5f;
                var w = new List<(int, float)> { (headBone, 1f) };
                const int lat = 8, lon = 12;
                var ids = new int[lat + 1, lon + 1];
                // local frame: z = outward, x along the face (towards the snout), y up
                head.Frame(s, out var hT, out _, out _);
                var ax = (hT - Vector3.Dot(hT, outward) * outward).normalized;
                if (ax.sqrMagnitude < 1e-4f) ax = Vector3.Cross(Vector3.up, outward).normalized;
                var ay = Vector3.Cross(outward, ax).normalized;
                if (Vector3.Dot(ay, Vector3.up) < 0f) ay = -ay;
                float rx = r * 1.3f, ry = r * 0.82f, rz = r * 0.8f;
                for (int i = 0; i <= lat; i++)
                    for (int k = 0; k <= lon; k++)
                    {
                        float th = i / (float)lat * Mathf.PI, ph = k / (float)lon * Mathf.PI * 2f;
                        float ct = Mathf.Cos(th), st = Mathf.Sin(th), cp = Mathf.Cos(ph), sp = Mathf.Sin(ph);
                        var pos = c + outward * ct * rz + ax * cp * st * rx + ay * sp * st * ry;
                        var n = (outward * ct / rz + ax * cp * st / rx + ay * sp * st / ry).normalized;
                        var uv = new Vector2((rect.x + 4 + (k / (float)lon) * (rect.width - 8)) / Atlas, (rect.y + 4 + (i / (float)lat) * (rect.height - 8)) / Atlas);
                        ids[i, k] = m.Add(pos, n, uv, w);
                    }
                for (int i = 0; i < lat; i++)
                    for (int k = 0; k < lon; k++)
                    {
                        int a0 = ids[i, k], b0 = ids[i, k + 1], c0 = ids[i + 1, k], d0 = ids[i + 1, k + 1];
                        var o = m.V[a0] - c;
                        m.Tri(a0, c0, b0, o); m.Tri(b0, c0, d0, o);
                    }
            }
        }

        // hair tiles: 64x128 each in the spare column of the atlas; 8 vertical bands = 8 stretches along the part
        private const int HairBands = 8;
        private static RectInt HairRect(int tile) => new RectInt(448, tile * 128, 64, 128);

        /// <summary>
        /// Fur as alpha-cut hair cards: slightly curved quad strips that grow out of the skin, lie partly against it
        /// and partly stand off it (soft silhouette), textured with strands in the colour of that stretch of the part.
        /// They are lit with the skin normal, so they shade like the coat around them.
        /// </summary>
        private static void Tufts(MeshData m, Part p, TuftPlan tp, Ctx x)
        {
            if (!x.Hair.TryGetValue(tp.On, out var hair)) return;
            var rect = HairRect(hair.Tile);
            var rnd = new System.Random(p.Seed * 977 + tp.Count);
            float R() => (float)rnd.NextDouble();
            for (int n = 0; n < tp.Count; n++)
            {
                float tn = Mathf.Lerp(tp.T0, tp.T1, R());
                float deg = Mathf.Lerp(tp.A0, tp.A1, R());
                if (p.Side < 0) deg = 180f - deg;   // mirrored part
                float a = deg * Mathf.Deg2Rad;
                float s = p.SAt(tn);
                var pos = p.Surface(s, a, out var cen);
                var nrm = (pos - cen).normalized;
                var baseDir = tp.Dir == Vector3.zero ? nrm : x.BodyFrame(new Vector3(tp.Dir.x * (p.Side < 0 ? -1f : 1f), tp.Dir.y, tp.Dir.z)).normalized;
                var jit = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * tp.Jitter * 2f;
                var dir = (baseDir + nrm * tp.Normal + jit).normalized;
                float len = tp.Len * x.U * (0.75f + 0.45f * R());
                float width = tp.Rad * x.U * 5f * (0.8f + 0.4f * R());
                // card plane: between lying on the skin and standing off it
                var flat = Vector3.Cross(dir, nrm); if (flat.sqrMagnitude < 1e-6f) flat = Vector3.Cross(dir, Vector3.up); flat.Normalize();
                float stand = Mathf.Lerp(20f, 75f, R()) * Mathf.Deg2Rad;
                var side = (flat * Mathf.Cos(stand) + Vector3.Cross(dir, flat) * Mathf.Sin(stand)).normalized;
                var root = Vector3.Lerp(pos, cen, 0.12f);
                int band = Mathf.Clamp(Mathf.FloorToInt(tn * HairBands), 0, HairBands - 1);
                float u0 = (rect.x + band * 8f + 0.5f) / Atlas, u1 = (rect.x + band * 8f + 7.5f) / Atlas;
                var w = WeightsAt(p, s, a, pos);
                const int seg = 3;
                var pts = new Vector3[seg + 1];
                for (int i = 0; i <= seg; i++)
                {
                    float t = i / (float)seg;
                    pts[i] = root + dir * len * t + Vector3.down * len * 0.2f * t * t;   // hair droops a little
                }
                var cardN = Vector3.Cross(side, dir).normalized;
                // one face: the creature shader renders with Cull Off (and the skin normal shades both sides alike)
                for (int face = 0; face < 1; face++)
                {
                    var ids = new int[seg + 1, 2];
                    for (int i = 0; i <= seg; i++)
                    {
                        float t = i / (float)seg;
                        float half = width * 0.5f * Mathf.Lerp(1f, 0.55f, t);
                        float v = (rect.y + 1f + t * (rect.height - 2f)) / Atlas;
                        ids[i, 0] = m.Add(pts[i] - side * half, nrm, new Vector2(u0, v), w);
                        ids[i, 1] = m.Add(pts[i] + side * half, nrm, new Vector2(u1, v), w);
                    }
                    var o = face == 0 ? cardN : -cardN;
                    for (int i = 0; i < seg; i++)
                    {
                        m.Tri(ids[i, 0], ids[i + 1, 0], ids[i, 1], o);
                        m.Tri(ids[i, 1], ids[i + 1, 0], ids[i + 1, 1], o);
                    }
                }
            }
        }

        /// <summary>Rasterises the skin triangles in UV space and darkens the atlas by their vertex occlusion.</summary>
        private static void BakeOcclusion(Color32[] px, Ctx x)
        {
            var m = x.Mesh;
            if (m == null || x.SkinT1 <= x.SkinT0) return;
            var ao = new float[Atlas * Atlas];
            for (int i = 0; i < ao.Length; i++) ao[i] = -1f;
            for (int t = x.SkinT0; t < x.SkinT1; t += 3)
            {
                int i0 = m.T[t], i1 = m.T[t + 1], i2 = m.T[t + 2];
                var a = m.UV[i0] * Atlas; var b = m.UV[i1] * Atlas; var c = m.UV[i2] * Atlas;
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))) - 1), maxX = Mathf.Min(Atlas - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1);
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))) - 1), maxY = Mathf.Min(Atlas - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1);
                if ((maxX - minX) * (maxY - minY) > 20000) continue;   // degenerate stretch across a rectangle
                for (int yy = minY; yy <= maxY; yy++)
                    for (int xx = minX; xx <= maxX; xx++)
                    {
                        float px0 = xx + 0.5f, py0 = yy + 0.5f;
                        float w0 = ((b.x - px0) * (c.y - py0) - (c.x - px0) * (b.y - py0)) / area;
                        float w1 = ((c.x - px0) * (a.y - py0) - (a.x - px0) * (c.y - py0)) / area;
                        float w2 = 1f - w0 - w1;
                        const float e = -0.08f;   // a little conservative, closes gaps between triangles
                        if (w0 < e || w1 < e || w2 < e) continue;
                        float v = Mathf.Clamp01(w0 * m.Occ[i0] + w1 * m.Occ[i1] + w2 * m.Occ[i2]);
                        int k = yy * Atlas + xx;
                        // where two stretches of skin share texels (blended joints), the lighter one wins: no false dark patches
                        ao[k] = ao[k] < 0f ? v : Mathf.Max(ao[k], v);
                    }
            }
            // texels between triangles of different parts: take the surrounding occlusion (no bright islands)
            for (int pass = 0; pass < 4; pass++)
            {
                var next = (float[])ao.Clone();
                for (int yy = 1; yy < Atlas - 1; yy++)
                    for (int xx = 1; xx < Atlas - 1; xx++)
                    {
                        int k = yy * Atlas + xx; if (ao[k] >= 0f) continue;
                        float s = 0f; int n = 0;
                        for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { float v = ao[k + dy * Atlas + dx]; if (v >= 0f) { s += v; n++; } }
                        if (n >= 3) next[k] = s / n;
                    }
                ao = next;
            }
            for (int i = 0; i < ao.Length; i++)
            {
                if (ao[i] < 0f || ao[i] >= 0.999f) continue;
                var c = (Color)px[i];
                float k = ao[i];
                var d = c * k; d.a = c.a;
                px[i] = d;
            }
        }

        /// <summary>Strand texture of a hair tile: per band the coat colour of that stretch, alpha = strands.</summary>
        private static void PaintHair(Color32[] px, Coat coat, Ctx x)
        {
            foreach (var kv in x.Hair)
            {
                var (tile, part, ang, darken) = kv.Value;
                var r = HairRect(tile);
                var rnd = new System.Random(17 + tile * 31);
                for (int i = 0; i < r.width * r.height; i++) px[(r.y + i / r.width) * Atlas + r.x + i % r.width] = new Color32(0, 0, 0, 0);
                for (int b = 0; b < HairBands; b++)
                {
                    float frac = (b + 0.5f) / HairBands;
                    var col = darken > 0.5f ? Color.Lerp(coat.Dark, coat.Base, 0.15f) : Region(part, frac, part.SAt(frac), ang, coat, x);
                    // transparent texels keep the strand colour: filtering and mipmaps must not pull in black fringes
                    var clear = col * 0.85f; clear.a = 0f;
                    for (int yy = 0; yy < r.height; yy++)
                        for (int xx = b * 8; xx < b * 8 + 8; xx++) px[(r.y + yy) * Atlas + r.x + xx] = clear;
                    // three strands per band, wavy, tapering, of varying length
                    for (int sIdx = 0; sIdx < 3; sIdx++)
                    {
                        float cx = b * 8f + 1.4f + sIdx * 2.6f + ((float)rnd.NextDouble() - 0.5f) * 1.2f;
                        float lenFrac = 0.7f + 0.3f * (float)rnd.NextDouble();
                        float shade = 0.9f + 0.2f * (float)rnd.NextDouble();
                        float phase = (float)rnd.NextDouble() * 6f;
                        for (int yy = 0; yy < r.height; yy++)
                        {
                            float t = yy / (float)(r.height - 1);
                            if (t > lenFrac) break;
                            float half = Mathf.Lerp(1.5f, 0.45f, t / lenFrac);
                            float c = cx + Mathf.Sin(t * 5f + phase) * 0.8f * t;
                            for (int xx = Mathf.FloorToInt(c - half); xx <= Mathf.CeilToInt(c + half); xx++)
                            {
                                if (xx < b * 8 || xx >= b * 8 + 8) continue;
                                if (Mathf.Abs(xx + 0.5f - c) > half) continue;
                                // darker at the root (shadowed undercoat), light tips
                                var cc = col * shade * Mathf.Lerp(0.86f, 1.08f, Mathf.SmoothStep(0f, 1f, t));
                                cc.a = 1f;
                                px[(r.y + yy) * Atlas + r.x + xx] = cc;
                            }
                        }
                    }
                    // the base of every band is solid: the card's root disappears into the coat
                    for (int yy = 0; yy < 8; yy++)
                        for (int xx = b * 8; xx < b * 8 + 8; xx++)
                        {
                            var cc = col * 0.9f; cc.a = 1f;
                            px[(r.y + yy) * Atlas + r.x + xx] = cc;
                        }
                }
            }
        }

        // swatches (solid fur patches) in the spare atlas area: 0 = dark, 1 = base, 2 = light
        private static readonly RectInt SwatchRect = new RectInt(384, 384, 64, 128);
        private static Vector2 SwatchUV(int i) => new Vector2((SwatchRect.x + 32f) / Atlas, (SwatchRect.y + 21f + i * 42f) / Atlas);

        // ------------------------------------------------------------------ painting

        private static float Sm(float e0, float e1, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(e0, e1, v));

        private static Color Mark(Color col, Coat c, float strength, float mask, bool lightByDefault = true)
        {
            if (strength == 0f || mask <= 0f) return col;
            var target = (strength > 0f) == lightByDefault ? c.Light : c.Dark;
            return Color.Lerp(col, target, Mathf.Clamp01(Mathf.Abs(strength) * mask));
        }

        private static Color32[] Paint(List<Part> parts, BodyPlan plan, Coat coat, Ctx x)
        {
            var px = new Color32[Atlas * Atlas];
            for (int i = 0; i < px.Length; i++) px[i] = coat.Base;
            var done = new HashSet<PartKind>();
            foreach (var p in parts)
            {
                if (!done.Add(p.Kind)) continue;   // left/right share their rectangle
                var r = p.Rect;
                System.Threading.Tasks.Parallel.For(0, r.height, yy =>
                {
                    float frac = Mathf.Clamp01((yy - 1f) / Mathf.Max(1f, r.height - 2f));
                    float s = p.SAt(frac);
                    for (int xx = 0; xx < r.width; xx++)
                    {
                        float a = AngleAtTexel(r, xx), u = Mathf.Repeat((a - Seam) / (Mathf.PI * 2f), 1f);
                        var col = Region(p, frac, s, a, coat, x);
                        col = Fur(col, coat, p, u, frac, xx, yy);
                        px[(r.y + yy) * Atlas + r.x + xx] = col;
                    }
                });
            }
            if (!NoOcclusion) BakeOcclusion(px, x);
            PaintHair(px, coat, x);
            // extras rectangle (if unused it is harmless): coat base, swatches, eye
            for (int yy = 0; yy < SwatchRect.height; yy++)
                for (int xx = 0; xx < SwatchRect.width; xx++)
                {
                    int i = yy / 43;
                    var col = i == 0 ? Color.Lerp(coat.Base, coat.Dark, 0.7f) : i == 1 ? coat.Base : coat.Light;
                    px[(SwatchRect.y + yy) * Atlas + SwatchRect.x + xx] = Fur(col, coat, null, xx / 64f, yy / 128f, xx, yy);
                }
            for (int yy = 0; yy < 64; yy++)
                for (int xx = 0; xx < 64; xx++)
                {
                    // eye (v = 0 front pole, u = 0.25 up): dark rim, iris (species colour), pupil, a wet catch-light
                    float u = Mathf.Clamp01((xx - 4f) / 56f), v = Mathf.Clamp01((yy - 4f) / 56f);
                    var iris = coat.Iris ?? new Color(0.13f, 0.08f, 0.05f);
                    var col = Color.Lerp(iris * 0.55f, iris, Sm(0.34f, 0.12f, v));
                    col = Color.Lerp(col, new Color(0.035f, 0.028f, 0.025f), Sm(0.3f, 0.4f, v));            // dark around the iris
                    float pupil = coat.SlitPupil
                        ? Sm(0.05f, 0.03f, Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * v) * Sm(0.2f, 0.12f, v)  // vertical slit
                        : Sm(0.13f, 0.09f, v);
                    col = Color.Lerp(col, new Color(0.02f, 0.018f, 0.016f), pupil);
                    float hl = Mathf.Exp(-(Mathf.Pow(Mathf.DeltaAngle(u * 360f, 70f) / 360f * 9f, 2) + Mathf.Pow((v - 0.16f) * 16f, 2)));
                    col = Color.Lerp(col, new Color(0.9f, 0.9f, 0.88f), hl * 0.75f);
                    px[(448 + yy) * Atlas + 448 + xx] = col;
                }
            return px;
        }

        private static Color Fur(Color col, Coat coat, Part p, float u, float v, int xx, int yy)
        {
            // hair streaks run along the part (v), agouti ticking, a little large-scale mottling
            float streak = Noise.Perlin(xx * 0.45f + (p?.Seed ?? 0) * 13.1f, yy * 0.06f);
            float tick = Hash(xx, yy);
            float mottle = Noise.Perlin(xx * 0.05f + 3.3f, yy * 0.05f + (p?.Seed ?? 0));
            float d = Mathf.Clamp01(coat.Detail);
            float f = 1f + (streak - 0.5f) * 0.32f * d + (tick - 0.5f) * coat.Ticking * 2f + (mottle - 0.5f) * 0.1f * d;
            var c = col * f; c.a = 1f;
            return c;
        }

        private static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }

        private static Color Region(Part p, float tn, float s, float a, Coat c, Ctx x)
        {
            float dor = Mathf.Sin(a), lat = Mathf.Cos(a);
            var col = c.Base;
            // countershading: darker back, lighter underside
            col = Color.Lerp(col, c.Dark, 0.14f * Mathf.Max(0f, dor));
            col = Color.Lerp(col, c.Light, 0.08f * Mathf.Max(0f, -dor));
            switch (p.Kind)
            {
                case PartKind.Body:
                {
                    float neck = x.NeckIdx, chest = Mathf.Max(1f, x.ChestIdx);
                    float torso = 1f - Sm(neck - 0.2f, neck + 0.4f, s);
                    col = Mark(col, c, c.Saddle, Sm(0.3f, 0.85f, dor) * Sm(0.6f, 1.4f, s) * (1f - Sm(neck, neck + 0.8f, s)), false);
                    col = Mark(col, c, c.Belly, Sm(-0.4f, -0.85f, dor) * torso);
                    col = Mark(col, c, c.Chest, Sm(-0.2f, -0.75f, dor) * Sm(chest - 0.6f, neck, s));
                    if (c.Mane != 0f) col = Mark(col, c, c.Mane, Sm(neck - 0.5f, neck + 0.2f, s) * (c.Mane > 0f ? Sm(0.5f, -0.4f, dor) : 1f));
                    if (c.Rump != 0f) col = Mark(col, c, c.Rump, (1f - Sm(0.35f, 0.95f, s)) * Sm(0.85f, 0.35f, dor));
                    if (c.Stripes != 0f)
                    {
                        float band = Mathf.SmoothStep(0f, 1f, Mathf.Abs(Mathf.Sin(a * 4.5f)) * 1.6f - 0.4f);
                        col = Mark(col, c, c.Stripes, torso * band * Sm(-0.4f, 0.1f, dor));
                    }
                    if (c.Spots != 0f)
                    {
                        float cs = Mathf.Repeat(s * 5f, 1f) - 0.5f, ca = Mathf.Repeat(a / (Mathf.PI * 2f) * 22f + Mathf.Floor(s * 5f) * 0.5f, 1f) - 0.5f;
                        float spot = 1f - Sm(0.18f, 0.3f, Mathf.Sqrt(cs * cs + ca * ca));
                        col = Mark(col, c, c.Spots, spot * torso * Sm(-0.1f, 0.3f, dor) * (1f - Sm(0.85f, 1f, dor)));
                    }
                    break;
                }
                case PartKind.Head:
                {
                    float eyeT = x.Plan.EyeT;
                    if (c.FaceStripes != 0f)
                    {
                        // badger: white head, a black stripe on each side from the snout through the eye over the ear
                        float k = Mathf.Clamp01(c.FaceStripes);
                        col = Color.Lerp(col, c.Light, k * Sm(0.04f, 0.2f, tn));
                        float deg = a * Mathf.Rad2Deg;
                        float ad = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(deg, 40f)), Mathf.Abs(Mathf.DeltaAngle(deg, 140f)));
                        float half = Mathf.Lerp(24f, 11f, Sm(0.45f, 1f, tn));
                        float stripe = (1f - Sm(half * 0.7f, half, ad)) * Sm(0f, 0.12f, tn) * (1f - Sm(0.9f, 0.97f, tn));
                        col = Color.Lerp(col, c.Dark, k * stripe);
                    }
                    col = Mark(col, c, c.Muzzle, Sm(0.6f, 0.82f, tn));
                    col = Mark(col, c, c.Chin, Sm(-0.15f, -0.65f, dor) * Sm(0.3f, 0.55f, tn) * (1f - Sm(0.86f, 0.93f, tn)));
                    col = Mark(col, c, c.Cheeks, Sm(0.45f, 0.85f, Mathf.Abs(lat)) * Sm(0.2f, -0.35f, dor) * Sm(0.35f, 0.55f, tn) * (1f - Sm(0.8f, 0.9f, tn)));
                    col = Mark(col, c, c.Chest, Sm(-0.3f, -0.8f, dor) * (1f - Sm(0.25f, 0.45f, tn)));
                    if (c.Mask != 0f)
                    {
                        float band = (1f - Sm(0.1f, 0.2f, Mathf.Abs(tn - eyeT - 0.02f))) * Sm(-0.45f, -0.15f, dor) * (1f - Sm(0.55f, 0.8f, dor));
                        col = Mark(col, c, c.Mask, band, false);
                    }
                    if (c.EyeRing != 0f)
                    {
                        float ea = x.Plan.EyeA * Mathf.Deg2Rad;
                        float da = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, ea * Mathf.Rad2Deg)), Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f - ea * Mathf.Rad2Deg))) / 40f;
                        float dt = (tn - eyeT) / 0.1f;
                        float d = Mathf.Sqrt(da * da + dt * dt);
                        col = Mark(col, c, c.EyeRing * 0.6f, (1f - Sm(0.35f, 0.75f, d)));
                    }
                    {
                        // dark lid rim around the eye opening and (foxes) the tear line towards the mouth corner
                        var plan = x.Plan;
                        float eyeW = Mathf.Max(0.01f, Interp(plan.Head, eyeT).W);
                        float rt = plan.EyeSize * 1.3f / Mathf.Max(0.05f, plan.HeadLen + plan.HeadBack), ra = plan.EyeSize * 0.82f / eyeW;
                        float aDeg = a * Mathf.Rad2Deg;
                        float da = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(aDeg, plan.EyeA)), Mathf.Abs(Mathf.DeltaAngle(aDeg, 180f - plan.EyeA))) * Mathf.Deg2Rad;
                        float dt = tn - eyeT;
                        float de = Mathf.Sqrt((dt / rt) * (dt / rt) + (da / ra) * (da / ra));
                        col = Color.Lerp(col, Color.Lerp(c.Dark, new Color(0.04f, 0.03f, 0.03f), 0.5f), c.EyeLid * Sm(0.75f, 1.0f, de) * (1f - Sm(1.15f, 1.6f, de)));
                        if (c.TearLine > 0f)
                        {
                            // from the front corner of the eye down and forward to the upper lip
                            float along = Mathf.InverseLerp(eyeT, eyeT + 0.25f, tn);
                            float targetA = Mathf.Lerp(plan.EyeA, -15f, along);
                            float dl = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(aDeg, targetA)), Mathf.Abs(Mathf.DeltaAngle(aDeg, 180f - targetA)));
                            float line = (1f - Sm(4f, 9f, dl)) * Sm(eyeT + 0.01f, eyeT + 0.04f, tn) * (1f - Sm(eyeT + 0.2f, eyeT + 0.27f, tn));
                            col = Color.Lerp(col, c.Dark, c.TearLine * line * 0.8f);
                        }
                    }
                    // mouth line and nose pad
                    col = Color.Lerp(col, c.Dark, 0.55f * (1f - Sm(0.04f, 0.12f, Mathf.Abs(dor + 0.18f))) * Sm(0.72f, 0.85f, tn) * Sm(0.3f, 0.7f, Mathf.Abs(lat)));
                    var nose = c.Nose ?? Color.Lerp(c.Dark, new Color(0.06f, 0.05f, 0.05f), 0.7f);
                    col = Color.Lerp(col, nose, c.NoseDark * Sm(0.92f, 0.97f, tn) * (1f - 0.6f * Sm(0.3f, 0.9f, dor)));
                    break;
                }
                case PartKind.Ear:
                {
                    // front (opening) side: dorsal axis = front
                    var inner = Color.Lerp(c.Light, new Color(0.78f, 0.6f, 0.56f), 0.3f);
                    col = Color.Lerp(col, inner, Mathf.Clamp01(c.EarInner) * Sm(0.15f, 0.6f, dor) * Sm(0.08f, 0.3f, tn) * (1f - Sm(0.75f, 0.95f, Mathf.Abs(lat))));
                    if (c.EarBack != 0f) col = Mark(col, c, c.EarBack, Sm(0.1f, -0.4f, dor), false);
                    col = Mark(col, c, c.EarTips, Sm(0.68f, 0.88f, tn), false);
                    if (c.EarRim != 0f) col = Mark(col, c, c.EarRim, Sm(0.82f, 0.97f, Mathf.Abs(lat)) * Sm(0.3f, 0.6f, tn));
                    break;
                }
                case PartKind.FrontLeg:
                case PartKind.HindLeg:
                {
                    float fr = p.FracAt(s);
                    // inner thigh/belly side near the body
                    col = Mark(col, c, c.Belly * 0.6f, Sm(0.06f, 0.18f, fr) * (1f - Sm(0.32f, 0.5f, fr)) * Sm(0.3f, 0.9f, -lat * p.Side));
                    col = Mark(col, c, c.Legs, Sm(c.SockStart, c.SockStart + 0.12f, fr), false);
                    col = Mark(col, c, c.LegsLight, Sm(c.SockStart, c.SockStart + 0.12f, fr));
                    if (c.Hoof > 0f) col = Color.Lerp(col, new Color(0.11f, 0.09f, 0.08f), c.Hoof * Sm(0.9f, 0.95f, fr));
                    break;
                }
                case PartKind.Tail:
                {
                    col = Mark(col, c, c.TailUnder, Sm(0.05f, -0.45f, dor) * Sm(0.0f, 0.15f, tn));
                    col = Mark(col, c, c.TailTop, Sm(0.1f, 0.6f, dor), false);
                    col = Mark(col, c, c.TailTip, Sm(0.68f, 0.84f, tn));
                    if (c.TailRings != 0f)
                    {
                        float ring = Sm(0.15f, 0.3f, Mathf.Abs(Mathf.Sin(tn * Mathf.PI * 5.5f)));
                        col = Mark(col, c, c.TailRings, Mathf.Max(ring, Sm(0.86f, 0.95f, tn)), false);
                    }
                    break;
                }
                case PartKind.Extra:
                    col = Color.Lerp(col, c.Dark, 0.35f);
                    break;
            }
            return col;
        }
    }
}
