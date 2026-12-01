using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace WildFauna.Preview
{
    /// <summary>
    /// Offline preview of the procedural bodies: rebuilds the vanilla rigs from rig dumps, runs the mod's own
    /// FaunaSculpt + BodyBuilder code on them and renders contact sheets - no game start needed.
    ///   dotnet run -- [-out dir] [-only Fox,Badger] [-sex M,F,Y] [-lineup]
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string outDir = Path.Combine(Path.GetTempPath(), "wildfauna-preview");
            var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sexes = new List<Sex> { Sex.Male };
            bool lineup = false, atlas = false;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-out": outDir = args[++i]; break;
                    case "-only": foreach (var s in args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries)) only.Add(s.Trim()); break;
                    case "-sex": sexes = args[++i].Split(',').Select(s => s.Trim().ToUpperInvariant() switch { "F" => Sex.Female, "Y" => Sex.Young, _ => Sex.Male }).ToList(); break;
                    case "-lineup": lineup = true; break;
                    case "-atlas": atlas = true; break;
                    case "-rigs": Rig.Dir = args[++i]; break;
                }
            }
            Directory.CreateDirectory(outDir);
            WildFaunaPlugin.Log.Quiet = true;
            BodyBuilder.DebugProbe = Environment.GetEnvironmentVariable("WF_DEBUG") == "1";
            BodyBuilder.NoOcclusion = Environment.GetEnvironmentVariable("WF_NOAO") == "1";
            if (args.Contains("-skeletons"))
            {
                // sculpted rest poses of every species (all transforms, Unity root space) for the Blender pipeline
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var def in Species.All.Where(d => only.Count == 0 || only.Contains(d.Id)))
                {
                    var go = Rig.Load(def.Base);
                    FaunaSculpt.Setup(go, new List<BoneMod>(def.Bones));
                    var sb = new System.Text.StringBuilder();
                    sb.Append("{\"species\":\"").Append(def.Id).Append("\",\"rig\":\"").Append(def.Base).Append("\",")
                      .Append(string.Format(ci, "\"scale\":[{0},{1},{2}],", def.ScaleM, def.ScaleF, def.ScaleY)).Append("\"bones\":[");
                    bool first = true;
                    foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == go.transform) continue;
                        var p = t.position;
                        var ax = new[] { t.rotation * Vector3.right, t.rotation * Vector3.up, t.rotation * Vector3.forward };
                        if (!first) sb.Append(','); first = false;
                        sb.Append("\n{\"name\":\"").Append(t.name).Append("\",\"parent\":\"").Append(t.parent == go.transform ? "" : t.parent.name).Append("\",")
                          .Append(string.Format(ci, "\"pos\":[{0:0.####},{1:0.####},{2:0.####}],", p.x, p.y, p.z))
                          .Append(string.Format(ci, "\"x\":[{0:0.###},{1:0.###},{2:0.###}],\"y\":[{3:0.###},{4:0.###},{5:0.###}],\"z\":[{6:0.###},{7:0.###},{8:0.###}]}}",
                              ax[0].x, ax[0].y, ax[0].z, ax[1].x, ax[1].y, ax[1].z, ax[2].x, ax[2].y, ax[2].z));
                    }
                    sb.Append("\n]}");
                    File.WriteAllText(Path.Combine(outDir, def.Id + ".skeleton.json"), sb.ToString());
                    Console.WriteLine(def.Id + ".skeleton.json");
                }
                return 0;
            }
            var defs = Species.All.Where(d => d.Body != null && (only.Count == 0 || only.Contains(d.Id))).ToList();
            var line = new List<(SpeciesDef def, Raster.Model m)>();
            foreach (var def in defs)
                foreach (var sex in sexes)
                {
                    var (model, head, go) = BuildModel(def, sex);
                    if (model == null) continue;
                    string file = Path.Combine(outDir, $"{def.Id}_{(sex == Sex.Male ? "M" : sex == Sex.Female ? "F" : "Y")}.png");
                    Sheet(model, head, file);
                    if (atlas) SaveAtlas(model.Tex, Path.ChangeExtension(file, ".atlas.png"));
                    Console.WriteLine(file);
                    if (sex == sexes[0]) line.Add((def, Scaled(model, def.ScaleFor(sex))));
                }
            if (lineup && line.Count > 0)
            {
                var f = Path.Combine(outDir, "lineup.png");
                Lineup(line, f);
                Console.WriteLine(f);
            }
            return 0;
        }

        internal static (Raster.Model, Vector3, GameObject) BuildModel(SpeciesDef def, Sex sex)
        {
            var go = Rig.Load(def.Base);
            go.name = def.PrefabName(sex);
            var mods = new List<BoneMod>(def.Bones);
            if (sex == Sex.Female) mods.AddRange(def.BonesF);
            FaunaSculpt.Setup(go, mods);
            var plan = def.Body(sex);
            if (Environment.GetEnvironmentVariable("WF_NOTUFTS") == "1") plan.Tufts.Clear();
            var built = BodyBuilder.Build(go, def.Base, plan, def.CoatFor(sex), new Material(new Shader { name = "Custom/Creature" }), go.name);
            if (built == null) { Console.WriteLine($"{go.name}: build failed"); return (null, default, null); }
            var smr = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "WF_Body");
            var l2w = smr.transform.localToWorldMatrix;
            var mesh = smr.sharedMesh;
            var model = new Raster.Model
            {
                V = mesh.vertices.Select(v => l2w.MultiplyPoint3x4(v)).ToArray(),
                N = mesh.normals.Select(n => l2w.MultiplyVector(n).normalized).ToArray(),
                UV = mesh.uv, T = mesh.triangles, Tex = smr.sharedMaterial.GetTexture("_MainTex") as Texture2D,
            };
            if (Environment.GetEnvironmentVariable("WF_PROBE") is string probe && probe.Length > 0)
            {
                // WF_PROBE=minx,miny,minz,maxx,maxy,maxz : which atlas rectangles have vertices in that box
                var b = probe.Split(';').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                var hitsUV = model.V.Select((v, i) => (v, i)).Where(t => t.v.x >= b[0] && t.v.y >= b[1] && t.v.z >= b[2] && t.v.x <= b[3] && t.v.y <= b[4] && t.v.z <= b[5])
                    .GroupBy(t => $"{(int)(model.UV[t.i].x * 512) / 64 * 64},{(int)(model.UV[t.i].y * 512) / 64 * 64}").Select(g => $"{g.Key}:{g.Count()} z[{g.Min(q => q.v.z):0.00},{g.Max(q => q.v.z):0.00}] y[{g.Min(q => q.v.y):0.00},{g.Max(q => q.v.y):0.00}]");
                Console.WriteLine("probe: " + string.Join(" ", hitsUV));
            }
            if (Environment.GetEnvironmentVariable("WF_UVDEBUG") == "1")
            {
                var dbg = new Texture2D(512, 512);
                for (int yy = 0; yy < 512; yy++) for (int xx = 0; xx < 512; xx++)
                    dbg.Pixels[yy * 512 + xx] = new Color32((byte)((xx * 7) % 256), (byte)((yy * 3) % 256), (byte)(((xx / 64) * 40 + (yy / 128) * 60) % 256), 255);
                model.Tex = dbg;
            }
            var headT = FaunaSculpt.Find(go.transform, RigMap.All[def.Base].Head);
            return (model, headT.position, go);
        }

        private static Raster.Model Scaled(Raster.Model m, float s) => new Raster.Model { V = m.V.Select(v => v * s).ToArray(), N = m.N, UV = m.UV, T = m.T, Tex = m.Tex };

        private static (Vector3 min, Vector3 max) Bounds(Raster.Model m)
        {
            var mn = Vector3.positiveInfinity; var mx = Vector3.negativeInfinity;
            foreach (var v in m.V) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            return (mn, mx);
        }

        private static readonly Color BgTop = new Color(0.16f, 0.2f, 0.21f), BgBottom = new Color(0.075f, 0.09f, 0.095f);
        private const int SS = 3;

        private static void Sheet(Raster.Model m, Vector3 head, string file)
        {
            const int w = 640, h = 420;
            var (mn, mx) = Bounds(m);
            var c = (mn + mx) * 0.5f; var size = mx - mn;
            float radius = Mathf.Max(size.z, size.y * 1.4f) * 0.62f;
            float dist = radius / Mathf.Tan(15f * Mathf.Deg2Rad);
            var light = new Lighting();
            var views = new (Vector3 from, Vector3 at, float fov)[]
            {
                (c + new Vector3(dist, size.y * 0.12f, 0f), c, 30f),                                                   // side
                (c + new Vector3(dist * 0.62f, dist * 0.22f, dist * 0.75f), c, 30f),                                 // front 3/4
                (head + new Vector3(radius * 1.2f, radius * 0.25f, radius * 1.3f), head + new Vector3(0, 0, size.z * 0.06f), 22f),   // head
                (c + new Vector3(-dist * 0.6f, dist * 0.5f, -dist * 0.65f), c, 30f),                                 // rear 3/4 from above
            };
            var sheet = new Image(w * 2 * SS, h * 2 * SS, BgTop, BgBottom);
            for (int v = 0; v < 4; v++)
            {
                var img = new Image(w * SS, h * SS, BgTop, BgBottom);
                var cam = Camera.Look(views[v].from, views[v].at, w * SS, h * SS, views[v].fov);
                Raster.GroundShadow(img, cam, m, mn.y, light.SunDir);
                Raster.Draw(img, cam, light, m);
                int ox = (v % 2) * w * SS, oy = (v / 2) * h * SS;
                for (int y = 0; y < img.H; y++)
                    for (int x = 0; x < img.W; x++)
                    {
                        int si = (oy + y) * sheet.W + ox + x, ii = y * img.W + x;
                        sheet.R[si] = img.R[ii]; sheet.G[si] = img.G[ii]; sheet.B[si] = img.B[ii];
                    }
            }
            sheet.Save(file, SS);
        }

        private static void Lineup(List<(SpeciesDef def, Raster.Model m)> line, string file)
        {
            const int w = 1600, h = 520;
            // lay the animals out along x (each faces +z): place them side by side in z order seen from +x
            float gap = 0.25f, cursor = 0f; var placed = new List<Raster.Model>();
            float top = 0f;
            foreach (var (def, m) in line)
            {
                var (mn, mx) = Bounds(m);
                float shift = cursor - mn.z;
                placed.Add(new Raster.Model { V = m.V.Select(v => new Vector3(v.x, v.y - mn.y, v.z + shift)).ToArray(), N = m.N, UV = m.UV, T = m.T, Tex = m.Tex });
                cursor += (mx.z - mn.z) + gap; top = Mathf.Max(top, mx.y - mn.y);
            }
            float total = cursor - gap;
            var c = new Vector3(0f, top * 0.45f, total * 0.5f);
            float dist = (total * 0.56f) / (Mathf.Tan(12f * Mathf.Deg2Rad) * (w / (float)h));
            var img = new Image(w * SS, h * SS, BgTop, BgBottom);
            var cam = Camera.Look(c + new Vector3(dist, top * 0.3f, 0f), c, w * SS, h * SS, 24f);
            var light = new Lighting();
            foreach (var m in placed) { Raster.GroundShadow(img, cam, m, 0f, light.SunDir); }
            foreach (var m in placed) Raster.Draw(img, cam, light, m);
            img.Save(file, SS);
        }

        private static void SaveAtlas(Texture2D t, string file)
        {
            var raw = new byte[t.height * (t.width * 3 + 1)];
            for (int y = 0; y < t.height; y++)
            {
                int row = (t.height - 1 - y);
                for (int x = 0; x < t.width; x++)
                {
                    var c = t.Pixels[y * t.width + x]; int o = row * (t.width * 3 + 1) + 1 + x * 3;
                    raw[o] = c.r; raw[o + 1] = c.g; raw[o + 2] = c.b;
                }
            }
            Png.Write(file, t.width, t.height, raw);
        }
    }
}
