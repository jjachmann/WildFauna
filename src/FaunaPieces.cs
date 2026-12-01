using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace WildFauna
{
    /// <summary>Tannery (crafting station), feeding trough (container) and hide rugs.</summary>
    internal static class FaunaPieces
    {
        internal static int Count;

        internal static void Create()
        {
            Tannery();
            Trough();
            Rug("BrownBear", "rug_fur", "WF_BearHide");
            Rug("PolarBear", "rug_fur", "WF_PolarBearHide");
            Rug("Fox", "rug_wolf", "WF_FoxHide");
            Rug("ArcticFox", "rug_wolf", "WF_ArcticFoxHide");
            Rug("Deer", "rug_deer", "WF_StagHide");
            Rug("RedDeer", "rug_deer", "WF_RedDeerHide");
            Rug("Beaver", "rug_wolf", "WF_BeaverPelt");
            Rug("Reindeer", "rug_deer", "WF_ReindeerHide");
            Rug("WildBoar", "rug_deer", "WF_BoarHide");
            Rug("Rabbit", "rug_wolf", "WF_RabbitHide");
            Rug("TimberWolf", "rug_wolf", "WF_TimberWolfHide");
            Rug("Badger", "rug_wolf", "WF_BadgerPelt");
        }

        // ------------------------------------------------------------------ tannery

        private static void Tannery()
        {
            var piece = new CustomPiece(FaunaItems.TanneryStation, "piece_workbench", new PieceConfig
            {
                Name = "$wf_tannery", Description = "$wf_tannery_desc",
                PieceTable = PieceTables.Hammer, Category = PieceCategories.Crafting, CraftingStation = CraftingStations.Workbench,
                Requirements = new[]
                {
                    new RequirementConfig("Wood", 10, 0, true), new RequirementConfig("DeerHide", 3, 0, true),
                    new RequirementConfig("Resin", 4, 0, true), new RequirementConfig("Flint", 2, 0, true)
                }
            });
            var go = piece.PiecePrefab;
            var wood = FirstMaterial(go);
            HideVanillaVisuals(go);

            var hideMat = MaterialFromItem("DeerHide") ?? wood;
            var liquid = Parts.MaterialFrom(wood, Flat(new Color(0.22f, 0.15f, 0.09f), "WF_TanLiquid"), "WF_TanLiquidMat");

            var vis = new GameObject("WF_TanneryVisual");
            vis.transform.SetParent(go.transform, false);
            vis.layer = go.layer;

            var g = new Geo();
            // stretching frame: two posts, top and bottom beam
            g.Box(new Vector3(-0.9f, 0.95f, 0f), new Vector3(0.14f, 1.9f, 0.14f));
            g.Box(new Vector3(0.9f, 0.95f, 0f), new Vector3(0.14f, 1.9f, 0.14f));
            g.Box(new Vector3(0f, 1.8f, 0f), new Vector3(2.0f, 0.12f, 0.12f));
            g.Box(new Vector3(0f, 0.35f, 0f), new Vector3(1.9f, 0.1f, 0.1f));
            // feet
            g.Box(new Vector3(-0.9f, 0.05f, 0f), new Vector3(0.18f, 0.1f, 0.9f));
            g.Box(new Vector3(0.9f, 0.05f, 0f), new Vector3(0.18f, 0.1f, 0.9f));
            // tub (staves) beside the frame
            g.Tub(new Vector3(0f, 0f, 0.95f), 0.48f, 0.6f, 14);
            // scraping log
            g.Box(new Vector3(1.35f, 0.3f, 0.7f), new Vector3(0.35f, 0.6f, 0.35f));
            Child(vis, "Frame", g.Build("WF_TanneryFrame"), wood);

            // stretched hide (slightly bulging sheet) and the liquid in the tub
            Child(vis, "Hide", Sheet(1.6f, 1.3f, 0.06f, 10), hideMat).transform.localPosition = new Vector3(0f, 1.08f, 0f);
            var disc = new Geo(); disc.Disc(new Vector3(0f, 0.5f, 0.95f), 0.44f, 16);
            Child(vis, "Liquid", disc.Build("WF_TanLiquid"), liquid);
            // ropes holding the hide: thin boxes at the corners
            var ropes = new Geo();
            foreach (var x in new[] { -0.82f, 0.82f })
                foreach (var y in new[] { 0.45f, 1.72f })
                    ropes.Box(new Vector3(x * 0.95f, y, 0f), new Vector3(0.16f, 0.03f, 0.03f));
            Child(vis, "Ropes", ropes.Build("WF_TanRopes"), hideMat);

            ReplaceColliders(go, new[]
            {
                (new Vector3(0f, 0.95f, 0f), new Vector3(2.0f, 1.9f, 0.3f)),
                (new Vector3(0f, 0.3f, 0.95f), new Vector3(1.0f, 0.6f, 1.0f))
            });

            var station = go.GetComponent<CraftingStation>();
            station.m_name = "$wf_tannery";
            station.m_showBasicRecipies = false;
            station.m_craftRequireRoof = false;
            station.m_craftRequireFire = false;
            var icon = FaunaItems.Icon(go);
            if (icon != null) { station.m_icon = icon; go.GetComponent<Piece>().m_icon = icon; }
            PieceManager.Instance.AddPiece(piece);
            Count++;
        }

        // ------------------------------------------------------------------ trough

        private static void Trough()
        {
            var piece = new CustomPiece("piece_wf_trough", "piece_chest_wood", new PieceConfig
            {
                Name = "$wf_trough", Description = "$wf_trough_desc",
                PieceTable = PieceTables.Hammer, Category = PieceCategories.Misc, CraftingStation = CraftingStations.Workbench,
                Requirements = new[] { new RequirementConfig("Wood", 10, 0, true), new RequirementConfig("Resin", 2, 0, true) }
            });
            var go = piece.PiecePrefab;
            var wood = FirstMaterial(go);
            HideVanillaVisuals(go);

            var vis = new GameObject("WF_TroughVisual");
            vis.transform.SetParent(go.transform, false);
            vis.layer = go.layer;
            var g = new Geo();
            const float L = 1.7f, W = 0.7f, H = 0.5f, T = 0.06f, Y = 0.18f;
            g.Box(new Vector3(0f, Y + T * 0.5f, 0f), new Vector3(L, T, W));                     // bottom
            g.Box(new Vector3(0f, Y + H * 0.5f, W * 0.5f), new Vector3(L, H, T));                // long sides
            g.Box(new Vector3(0f, Y + H * 0.5f, -W * 0.5f), new Vector3(L, H, T));
            g.Box(new Vector3(L * 0.5f, Y + H * 0.5f, 0f), new Vector3(T, H, W + T));            // ends
            g.Box(new Vector3(-L * 0.5f, Y + H * 0.5f, 0f), new Vector3(T, H, W + T));
            foreach (var x in new[] { -L * 0.4f, L * 0.4f })                                  // trestle legs
            {
                g.Box(new Vector3(x, Y * 0.5f, 0.22f), new Vector3(0.1f, Y + 0.05f, 0.1f));
                g.Box(new Vector3(x, Y * 0.5f, -0.22f), new Vector3(0.1f, Y + 0.05f, 0.1f));
            }
            Child(vis, "Trough", g.Build("WF_TroughMesh"), wood);

            var hay = Parts.MaterialFrom(wood, HayTexture(), "WF_HayMat");
            var fill = new Geo(); fill.Mound(new Vector3(0f, Y + H * 0.7f, 0f), L - T * 2.2f, W - T * 2.2f, 0.12f, 12, 6);
            var fillGo = Child(vis, "Fill", fill.Build("WF_TroughFill", doubleSided: true), hay);

            ReplaceColliders(go, new[] { (new Vector3(0f, (Y + H) * 0.5f, 0f), new Vector3(L, Y + H, W + T)) });

            var container = go.GetComponent<Container>();
            container.m_name = "$wf_trough";
            container.m_width = 4; container.m_height = 2;
            container.m_open = null; container.m_closed = null;
            var trough = go.AddComponent<FaunaTrough>();
            trough.FillVisual = fillGo;
            var icon = FaunaItems.Icon(go);
            if (icon != null) go.GetComponent<Piece>().m_icon = icon;
            PieceManager.Instance.AddPiece(piece);
            Count++;
        }

        // ------------------------------------------------------------------ rugs

        private static void Rug(string species, string basePiece, string hide)
        {
            var def = Species.Get(species);
            if (def == null || PrefabManager.Instance.GetPrefab(basePiece) == null || PrefabManager.Instance.GetPrefab(hide) == null) return;
            string key = "wf_rug_" + species.ToLowerInvariant();
            var piece = new CustomPiece("piece_wf_rug_" + species.ToLowerInvariant(), basePiece, new PieceConfig
            {
                Name = "$" + key, Description = "$wf_rug_desc",
                PieceTable = PieceTables.Hammer, Category = PieceCategories.Furniture, CraftingStation = CraftingStations.Workbench,
                Requirements = new[] { new RequirementConfig(hide, 4, 0, true) }
            });
            var go = piece.PiecePrefab;
            FaunaItems.Repaint(go, FaunaItems.Readable(def.CoatM.Base), 0.95f, go.name);
            float s = species == "BrownBear" ? 1.25f : species == "Rabbit" || species == "Badger" ? 0.8f : 1f;
            foreach (Transform ch in go.transform) if (ch.GetComponent<Renderer>() != null || ch.GetComponentInChildren<Renderer>() != null) ch.localScale *= s;
            var icon = FaunaItems.Icon(go);
            if (icon != null) go.GetComponent<Piece>().m_icon = icon;
            PieceManager.Instance.AddPiece(piece);
            Count++;
        }

        // ------------------------------------------------------------------ helpers

        private static Material FirstMaterial(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_MainTex") && r.sharedMaterial.mainTexture != null)
                    return r.sharedMaterial;
            return go.GetComponentInChildren<Renderer>(true)?.sharedMaterial;
        }

        private static Material MaterialFromItem(string item)
        {
            var p = PrefabManager.Instance.GetPrefab(item);
            if (p == null) return null;
            foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && !(r is ParticleSystemRenderer)) return r.sharedMaterial;
            return null;
        }

        private static void HideVanillaVisuals(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (r.GetComponentInParent<CircleProjector>() != null) continue;
                r.enabled = false;
            }
            foreach (var lod in go.GetComponentsInChildren<LODGroup>(true)) lod.enabled = false;
        }

        private static void ReplaceColliders(GameObject go, (Vector3 c, Vector3 s)[] boxes)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger) continue;
                Object.DestroyImmediate(c);
            }
            int i = 0;
            foreach (var (c, s) in boxes)
            {
                var col = new GameObject("WF_Collider" + i++);
                col.layer = go.layer;
                col.transform.SetParent(go.transform, false);
                var bc = col.AddComponent<BoxCollider>();
                bc.center = c; bc.size = s;
            }
        }

        private static GameObject Child(GameObject parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.layer = parent.layer;
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Texture2D Flat(Color c, string name)
        {
            var px = new Color32[16 * 16];
            for (int i = 0; i < px.Length; i++) px[i] = c * (0.92f + 0.16f * Mathf.PerlinNoise(i % 16 * 0.4f, i / 16 * 0.4f));
            return CoatPainter.Finish(px, 16, 16, name);
        }

        private static Texture2D HayTexture()
        {
            const int S = 128;
            var px = new Color32[S * S];
            var a = new Color(0.62f, 0.52f, 0.25f); var b = new Color(0.36f, 0.42f, 0.16f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.35f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.05f + 3f, y * 0.4f) * 0.4f;
                    var c = Color.Lerp(a, b, Mathf.PerlinNoise(x * 0.03f, y * 0.03f) * 0.7f) * (0.7f + n * 0.5f);
                    px[y * S + x] = c;
                }
            return CoatPainter.Finish(px, S, S, "WF_Hay");
        }

        private static Mesh Sheet(float w, float h, float bulge, int n)
        {
            var g = new Geo();
            var idx = new int[n + 1, n + 1];
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float z = bulge * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI);
                    // ragged hide outline: pull the edge in between the corners
                    float inset = 0.06f * (Mathf.Sin(u * Mathf.PI) * (v < 0.01f || v > 0.99f ? 1f : 0f) + Mathf.Sin(v * Mathf.PI) * (u < 0.01f || u > 0.99f ? 1f : 0f));
                    float px = (u - 0.5f) * w * (1f - inset * 2f * Mathf.Sin(v * Mathf.PI));
                    float py = (v - 0.5f) * h * (1f - inset * 2f * Mathf.Sin(u * Mathf.PI));
                    idx[x, y] = g.V(new Vector3(px, py, z), new Vector2(u, v));
                }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    g.Quad(idx[x, y], idx[x + 1, y], idx[x + 1, y + 1], idx[x, y + 1]);
                }
            return g.Build("WF_Sheet", doubleSided: true);
        }

        /// <summary>Tiny mesh builder for boxes, tubs and sheets (hard-edged boxes, planar UVs in metres).</summary>
        private class Geo
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _t = new List<int>();

            public int V(Vector3 p, Vector2 uv) { _v.Add(p); _uv.Add(uv); return _v.Count - 1; }
            public void Quad(int a, int b, int c, int d) { _t.Add(a); _t.Add(c); _t.Add(b); _t.Add(a); _t.Add(d); _t.Add(c); }

            public void Box(Vector3 c, Vector3 s)
            {
                var h = s * 0.5f;
                Face(c, new Vector3(0, 0, h.z), new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), s.x, s.y);    // +z
                Face(c, new Vector3(0, 0, -h.z), new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0), s.x, s.y);  // -z
                Face(c, new Vector3(h.x, 0, 0), new Vector3(0, 0, -h.z), new Vector3(0, h.y, 0), s.z, s.y);   // +x
                Face(c, new Vector3(-h.x, 0, 0), new Vector3(0, 0, h.z), new Vector3(0, h.y, 0), s.z, s.y);   // -x
                Face(c, new Vector3(0, h.y, 0), new Vector3(h.x, 0, 0), new Vector3(0, 0, -h.z), s.x, s.z);   // +y
                Face(c, new Vector3(0, -h.y, 0), new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), s.x, s.z);   // -y
            }

            // face centred at c+n, spanned by u (right) and v (up) half-vectors, front = n
            private void Face(Vector3 c, Vector3 n, Vector3 u, Vector3 v, float su, float sv)
            {
                var o = c + n;
                int a = V(o - u - v, new Vector2(0, 0)), b = V(o + u - v, new Vector2(su, 0)),
                    cc = V(o + u + v, new Vector2(su, sv)), d = V(o - u + v, new Vector2(0, sv));
                // winding chosen so the face points along n
                // Unity: front faces are clockwise as seen from the front (viewer looks along -n)
                if (Vector3.Dot(Vector3.Cross(u, v), n) < 0f) { _t.Add(a); _t.Add(d); _t.Add(cc); _t.Add(a); _t.Add(cc); _t.Add(b); }
                else { _t.Add(a); _t.Add(cc); _t.Add(d); _t.Add(a); _t.Add(b); _t.Add(cc); }
            }

            public void Tub(Vector3 bottom, float radius, float height, int staves)
            {
                for (int i = 0; i < staves; i++)
                {
                    float a = i / (float)staves * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var c = bottom + dir * radius + Vector3.up * height * 0.5f;
                    float w = 2f * Mathf.PI * radius / staves * 1.02f;
                    float hgt = height * (0.94f + 0.12f * ((i * 37) % 5) / 5f);
                    var rot = Quaternion.LookRotation(dir);
                    RotBox(c + Vector3.up * (hgt - height) * 0.5f, new Vector3(w, hgt, 0.05f), rot);
                }
                RotBox(bottom + Vector3.up * 0.03f, new Vector3(radius * 2f, 0.06f, radius * 2f), Quaternion.identity);
                // two hoops
                foreach (var y in new[] { 0.15f, 0.45f })
                    for (int i = 0; i < staves; i++)
                    {
                        float a = i / (float)staves * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        RotBox(bottom + dir * (radius + 0.03f) + Vector3.up * height * y,
                            new Vector3(2f * Mathf.PI * radius / staves * 1.08f, 0.05f, 0.02f), Quaternion.LookRotation(dir));
                    }
            }

            private void RotBox(Vector3 c, Vector3 s, Quaternion r)
            {
                int start = _v.Count;
                Box(Vector3.zero, s);
                for (int i = start; i < _v.Count; i++) _v[i] = c + r * _v[i];
            }

            public void Disc(Vector3 c, float r, int n)
            {
                int centre = V(c, new Vector2(0.5f, 0.5f));
                int first = _v.Count;
                for (int i = 0; i <= n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    V(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < n; i++) { _t.Add(centre); _t.Add(first + i + 1); _t.Add(first + i); }
            }

            public void Mound(Vector3 c, float l, float w, float h, int nx, int nz)
            {
                var idx = new int[nx + 1, nz + 1];
                for (int z = 0; z <= nz; z++)
                    for (int x = 0; x <= nx; x++)
                    {
                        float u = x / (float)nx, v = z / (float)nz;
                        float y = h * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) + h * 0.25f * (Mathf.PerlinNoise(u * 6f, v * 6f) - 0.5f);
                        idx[x, z] = V(c + new Vector3((u - 0.5f) * l, y, (v - 0.5f) * w), new Vector2(u * 2f, v));
                    }
                for (int z = 0; z < nz; z++)
                    for (int x = 0; x < nx; x++)
                        Quad(idx[x, z], idx[x, z + 1], idx[x + 1, z + 1], idx[x + 1, z]);
            }

            public Mesh Build(string name, bool doubleSided = false)
            {
                var v = new List<Vector3>(_v); var uv = new List<Vector2>(_uv); var t = new List<int>(_t);
                if (doubleSided)
                {
                    int n = v.Count;
                    v.AddRange(_v); uv.AddRange(_uv);
                    for (int i = 0; i + 2 < _t.Count; i += 3) { t.Add(_t[i] + n); t.Add(_t[i + 2] + n); t.Add(_t[i + 1] + n); }
                }
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                return m;
            }
        }
    }
}
