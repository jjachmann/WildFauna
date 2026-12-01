using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Hand-built bodies: low-poly models made in Blender (art/, see README) for the vanilla skeletons and shipped
    /// with the mod as embedded data (<c>assets/&lt;Species&gt;.wfa</c> + pixel-art coat textures). A model holds split
    /// vertices in the creature's root space, UVs and skin weights by bone name; here it is bound to the prefab's
    /// rig. Species without an asset fall back to the procedural body.
    /// </summary>
    internal static partial class BodyBuilder
    {
        private class Asset
        {
            public string Name;
            public string[] Bones;
            public List<(string name, string parent, Vector3 head, Vector3 tail)> Own = new List<(string, string, Vector3, Vector3)>();
            public Vector3[] V, N; public Vector2[] UV; public BoneWeight[] W; public int[] T;
            public Dictionary<string, Vector3> Extra = new Dictionary<string, Vector3>();
        }

        /// <summary>Own bone that carries a model's antlers.</summary>
        internal const string AntlerBone = "WF_BoneAntler";
        private static readonly Dictionary<string, Asset> Assets = new Dictionary<string, Asset>();
        private static readonly Dictionary<string, Texture2D> Coats = new Dictionary<string, Texture2D>();

        private static byte[] Resource(string file)
        {
            var asm = typeof(BodyBuilder).Assembly;
            string res = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith(".assets." + file, StringComparison.OrdinalIgnoreCase));
            if (res == null) return null;
            using (var s = asm.GetManifestResourceStream(res))
            using (var ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
        }

        internal static bool HasAsset(string species) => LoadAsset(species) != null;

        private static Asset LoadAsset(string species)
        {
            if (Assets.TryGetValue(species, out var a)) return a;
            a = null;
            var data = Resource(species + ".wfa");
            if (data != null)
                try { a = ReadAsset(data); }
                catch (Exception e) { WildFaunaPlugin.Log.LogError($"Body asset {species}: {e}"); }
            Assets[species] = a;
            return a;
        }

        private static Asset ReadAsset(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                string S() { int n = r.ReadUInt16(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
                Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                if (new string(r.ReadChars(4)) != "WFA1") throw new InvalidDataException("not a WildFauna body asset");
                var a = new Asset { Name = S() };
                a.Bones = new string[r.ReadUInt16()];
                for (int i = 0; i < a.Bones.Length; i++) a.Bones[i] = S();
                int own = r.ReadUInt16();
                for (int i = 0; i < own; i++) { string n = S(), p = S(); a.Own.Add((n, p, V3(), V3())); }
                int nv = r.ReadInt32();
                a.V = new Vector3[nv]; a.N = new Vector3[nv]; a.UV = new Vector2[nv]; a.W = new BoneWeight[nv];
                for (int i = 0; i < nv; i++)
                {
                    a.V[i] = V3(); a.N[i] = V3(); a.UV[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    var w = new BoneWeight { boneIndex0 = r.ReadUInt16(), boneIndex1 = r.ReadUInt16(), boneIndex2 = r.ReadUInt16(), boneIndex3 = r.ReadUInt16() };
                    w.weight0 = r.ReadSingle(); w.weight1 = r.ReadSingle(); w.weight2 = r.ReadSingle(); w.weight3 = r.ReadSingle();
                    a.W[i] = w;
                }
                int nt = r.ReadInt32();
                a.T = new int[nt * 3];
                for (int i = 0; i < a.T.Length; i++) a.T[i] = nv < 65536 ? r.ReadUInt16() : r.ReadInt32();
                int ex = r.ReadUInt16();
                for (int i = 0; i < ex; i++) { string k = S(); a.Extra[k] = V3(); }
                return a;
            }
        }

        /// <summary>Coat texture of a species/sex: its own PNG when shipped, else the male coat tinted.</summary>
        private static Texture2D CoatTexture(string species, Sex sex)
        {
            string key = species + "_" + sex;
            if (Coats.TryGetValue(key, out var t)) return t;
            string suffix = sex == Sex.Male ? "M" : sex == Sex.Female ? "F" : "Y";
            var png = Resource(species + "_" + suffix + ".png");
            bool tint = false;
            if (png == null && sex != Sex.Male) { png = Resource(species + "_M.png"); tint = true; }
            if (png == null) { Coats[key] = null; return null; }
            // decode, then copy into a fresh sRGB texture (LoadImage alone leaves the colour space to the decoder)
            var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(tmp, png, false);
            var px = tmp.GetPixels32();
            int w = tmp.width, h = tmp.height;
            UnityEngine.Object.Destroy(tmp);
            if (tint)
            {
                // females a little paler, young paler and softer in colour
                float val = sex == Sex.Female ? 1.05f : 1.08f, sat = sex == Sex.Female ? 0.92f : 0.85f;
                for (int i = 0; i < px.Length; i++)
                {
                    Color.RGBToHSV(px[i], out float hh, out float s, out float v);
                    Color c = Color.HSVToRGB(hh, Mathf.Clamp01(s * sat), Mathf.Clamp01(v * val)); c.a = px[i].a / 255f;
                    px[i] = c;
                }
            }
            // the art is painted in natural colours; Valheim's own albedos are darker (bright ones bloom), same factor
            // as for the procedural coats
            float al = CoatPainter.Albedo;
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32((byte)(px[i].r * al), (byte)(px[i].g * al), (byte)(px[i].b * al), px[i].a);
            // pixel art like the vanilla creature textures: point filtered, mip-mapped
            t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = "WF_" + key + "_coat", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 1 };
            t.SetPixels32(px);
            t.Apply(true, true);
            Coats[key] = t;
            return t;
        }

        /// <summary>
        /// Replaces the visible body of <paramref name="go"/> (in its sculpted rest pose) with the species' model.
        /// Returns null (prefab untouched) when there is no asset or the rig lacks one of its bones.
        /// </summary>
        internal static Built BuildAsset(GameObject go, SpeciesDef def, Sex sex, Material template, string name)
        {
            var a = LoadAsset(def.Id);
            var tex = a != null ? CoatTexture(def.Id, sex) : null;
            if (a == null || tex == null) return null;
            var root = go.transform;
            var visual = root.Find("Visual") ?? root;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in visual.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var outp = new Built();

            // own bones (tails the vanilla rig does not have)
            var ownT = new List<Transform>();
            foreach (var (bn, parent, head, tail) in a.Own)
            {
                if (!byName.TryGetValue(parent, out var par)) { WildFaunaPlugin.Log.LogWarning($"{name}: parent bone {parent} of {bn} missing"); return null; }
                var bgo = new GameObject(bn);
                bgo.transform.SetParent(par, false);
                bgo.transform.SetPositionAndRotation(root.TransformPoint(head), Quaternion.LookRotation(root.TransformDirection(tail - head), root.forward));
                outp.Own.Add(new OwnBone { Name = bn, Parent = parent, LocalPos = bgo.transform.localPosition, LocalRot = bgo.transform.localRotation });
                byName[bn] = bgo.transform; ownT.Add(bgo.transform);
            }
            var bones = new Transform[a.Bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!byName.TryGetValue(a.Bones[i], out bones[i])) { WildFaunaPlugin.Log.LogWarning($"{name}: rig has no bone '{a.Bones[i]}'"); return null; }
            if (!byName.TryGetValue("Head", out var headT)) headT = bones[0];
            var hipT = bones[0];

            // young animals: a bigger head (vertices follow their head weight, so the neck blends)
            var verts = a.V;
            if (sex == Sex.Young && def.YoungHead != 1f)
            {
                var headBones = new HashSet<int>();
                for (int i = 0; i < bones.Length; i++) if (bones[i] == headT || bones[i].IsChildOf(headT)) headBones.Add(i);
                var hp = root.InverseTransformPoint(headT.position);
                verts = (Vector3[])a.V.Clone();
                for (int i = 0; i < verts.Length; i++)
                {
                    var w = a.W[i];
                    float hw = (headBones.Contains(w.boneIndex0) ? w.weight0 : 0f) + (headBones.Contains(w.boneIndex1) ? w.weight1 : 0f) +
                               (headBones.Contains(w.boneIndex2) ? w.weight2 : 0f) + (headBones.Contains(w.boneIndex3) ? w.weight3 : 0f);
                    if (hw > 0f) verts[i] += (verts[i] - hp) * (def.YoungHead - 1f) * hw;
                }
            }

            var animator = visual.GetComponentInChildren<Animator>(true);
            var holder = animator != null ? animator.transform : visual;
            var rgo = new GameObject("WF_Body") { layer = holder.gameObject.layer };
            rgo.transform.SetParent(holder, false);
            var smr = rgo.AddComponent<SkinnedMeshRenderer>();
            var toLocal = rgo.transform.worldToLocalMatrix * root.localToWorldMatrix;
            var m = new Mesh { name = name + "_body" };
            m.SetVertices(verts.Select(v => toLocal.MultiplyPoint3x4(v)).ToList());
            m.SetNormals(a.N.Select(n => toLocal.MultiplyVector(n).normalized).ToList());
            m.SetUVs(0, a.UV);
            m.boneWeights = a.W;
            m.SetTriangles(a.T, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            var bind = bones.Select(b => b.worldToLocalMatrix * rgo.transform.localToWorldMatrix).ToArray();
            m.bindposes = bind;
            smr.sharedMesh = m; smr.bones = bones; smr.rootBone = hipT;
            smr.updateWhenOffscreen = false; smr.quality = SkinQuality.Bone4;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var toBone = hipT.worldToLocalMatrix * root.localToWorldMatrix;
            var bmin = Vector3.positiveInfinity; var bmax = Vector3.negativeInfinity;
            foreach (var v in verts) { var q = toBone.MultiplyPoint3x4(v); bmin = Vector3.Min(bmin, q); bmax = Vector3.Max(bmax, q); }
            var bounds = new Bounds((bmin + bmax) * 0.5f, (bmax - bmin) * 1.5f);
            smr.localBounds = bounds;

            // antlers sit on a bone of their own (bound at full size above): full size on the male, small on the
            // female, none on the young
            if (byName.TryGetValue(AntlerBone, out var antlerT) && a.Own.Any(o => o.name == AntlerBone))
            {
                float k = sex == Sex.Male ? 1f : sex == Sex.Female ? def.AntlerScaleF : 0.001f;
                antlerT.localScale = Vector3.one * k;
                foreach (var o in outp.Own) if (o.Name == AntlerBone) o.LocalScale = Vector3.one * k;
            }

            var mat = new Material(template) { name = name + "_mat" };
            mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
            Parts.Matte(mat);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.5f);
            // closed models: back faces culled like the vanilla wolf/deer; with fur tufts (single cards, cut out by the
            // coat's alpha) both sides are drawn like the vanilla bear's
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", a.Extra.ContainsKey("furcards") ? 0f : 2f);
            smr.sharedMaterial = mat;

            foreach (var r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r != smr) r.gameObject.SetActive(false);
            foreach (var lg in go.GetComponentsInChildren<LODGroup>(true))
                lg.SetLODs(new[] { new LOD(0.004f, new Renderer[] { smr }) });
            foreach (var le in go.GetComponentsInChildren<LevelEffects>(true)) le.m_mainRender = smr;
            var guarded = holder.GetComponentsInChildren<Transform>(true)
                .Where(t => t != holder && t != rgo.transform && t.GetComponent<LevelEffects>() == null && t.GetComponent<Renderer>() == null).ToArray();
            visual.gameObject.AddComponent<BoneScaleGuard>().Setup(guarded);
            if (ownT.Count > 0 && def.TailRig)
            {
                var rig = visual.gameObject.AddComponent<TailRig>();
                rig.Bones = ownT.ToArray(); rig.RunLower = def.TailRunLower;
                rig.Setup(root.right);
            }

            outp.Mesh = m; outp.Material = mat; outp.Bind = bind; outp.Bones = a.Bones; outp.RootBone = hipT.name; outp.LocalBounds = bounds;
            outp.AntlerParent = headT;
            outp.AntlerAnchor = a.Extra.TryGetValue("antler", out var an) ? an : root.InverseTransformPoint(headT.position);
            if (sex == Sex.Male)
            {
                // only skin that belongs to the head or the trunk (legs can reach in front of the neck cut)
                var keep = bones.Select(b => b == headT || b.IsChildOf(headT) || headT.IsChildOf(b)).ToArray();
                TrophyFromAsset(a, outp, name, keep, a.Bones.Select(n => n == AntlerBone).ToArray());
            }
            return outp;
        }

        /// <summary>The model's head (everything in front of the asset's trophy plane) as a static mesh:
        /// +z = snout, +y = up, origin at the cut.</summary>
        private static void TrophyFromAsset(Asset a, Built b, string name, bool[] keep, bool[] whole)
        {
            if (!a.Extra.TryGetValue("trophy", out var o) || !a.Extra.TryGetValue("nose", out var nose)) return;
            var fwd = (nose - o).normalized;
            var up = (Vector3.up - Vector3.Dot(Vector3.up, fwd) * fwd).normalized;
            var right = Vector3.Cross(up, fwd).normalized;
            var mtx = new Matrix4x4(new Vector4(right.x, up.x, fwd.x, 0f), new Vector4(right.y, up.y, fwd.y, 0f), new Vector4(right.z, up.z, fwd.z, 0f), new Vector4(0f, 0f, 0f, 1f));
            mtx = mtx * Matrix4x4.Translate(-o);
            var map = new Dictionary<int, int>(); var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i + 2 < a.T.Length; i += 3)
            {
                bool inFront = true;
                // (antlers belong to the head wherever they reach)
                for (int k = 0; k < 3 && inFront; k++)
                {
                    int bi = a.W[a.T[i + k]].boneIndex0;
                    inFront = (whole[bi] || Vector3.Dot(a.V[a.T[i + k]] - o, fwd) > 0f) && keep[bi];
                }
                if (!inFront) continue;
                for (int k = 0; k < 3; k++)
                {
                    int src = a.T[i + k];
                    if (!map.TryGetValue(src, out int dst))
                    {
                        dst = v.Count; map[src] = dst;
                        v.Add(mtx.MultiplyPoint3x4(a.V[src])); n.Add(mtx.MultiplyVector(a.N[src]).normalized); uv.Add(a.UV[src]);
                    }
                    t.Add(dst);
                }
            }
            if (t.Count == 0) return;
            var mesh = new Mesh { name = name + "_trophy" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            b.TrophyMesh = mesh; b.TrophyFromRoot = mtx;
        }
    }
}
