using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WildFaunaTest
{
    /// <summary>
    /// Development-only test driver (never shipped): starts a throwaway world in the -savedir given on the command
    /// line, photographs every WildFauna creature/piece/item, runs a short breeding + family-spawn test, writes a
    /// report and quits. Output folder: environment variable WF_TEST_OUT.
    /// </summary>
    [BepInPlugin("jj.valheim.wildfauna.test", "WildFaunaTest", "0.0.1")]
    [BepInDependency("jj.valheim.wildfauna", BepInDependency.DependencyFlags.SoftDependency)]
    public class TestHarness : BaseUnityPlugin
    {
        private string _out;
        private StreamWriter _report;
        private bool _started, _inWorld;
        private string _only;
        private string _mode;
        private string _server, _state;
        private bool _hasMod;
        private bool Net => _mode == "join" || _mode == "rejoin";

        private void Awake()
        {
            _out = Environment.GetEnvironmentVariable("WF_TEST_OUT") ?? Path.Combine(Paths.GameRootPath, "wftest");
            _only = Environment.GetEnvironmentVariable("WF_TEST_ONLY");   // optional: comma list of species ids
            _mode = Environment.GetEnvironmentVariable("WF_TEST_MODE") ?? "all";   // all | photos | behaviour
            Application.runInBackground = true;
            Directory.CreateDirectory(_out);
            _report = new StreamWriter(Path.Combine(_out, "report.txt"), false) { AutoFlush = true };
            R("WildFauna test harness, mode " + _mode);
            // fast breeding for the behaviour test
            _hasMod = Chainloader.PluginInfos.ContainsKey("jj.valheim.wildfauna");
            R("WildFauna loaded on this client: " + _hasMod);
            var cfg = _hasMod ? Chainloader.PluginInfos["jj.valheim.wildfauna"].Instance.Config : null;
            _server = Environment.GetEnvironmentVariable("WF_TEST_SERVER") ?? "127.0.0.1:2476";
            _state = Environment.GetEnvironmentVariable("WF_TEST_STATE") ?? Path.Combine(Path.GetDirectoryName(_out), "netstate.txt");
            if (!Net && cfg != null)      // (on a server its settings count, and the test checks that they arrive)
            {
                Set(cfg, "2 - Breeding", "LovePoints", 1);
                Set(cfg, "2 - Breeding", "PregnancyMinutes", 0.5f);
                Set(cfg, "2 - Breeding", "GrowUpMinutes", 1.5f);
                Set(cfg, "1 - Spawning", "Enabled", _mode == "ice" || _mode == "soak");   // world spawns only where the spawn entries themselves are tested
            }
            SceneManager.sceneLoaded += (s, m) => R("scene loaded: " + s.name);
        }

        private static void Set<T>(BepInEx.Configuration.ConfigFile cfg, string sec, string key, T val)
        {
            foreach (var kv in cfg)
                if (kv.Key.Section == sec && kv.Key.Key == key) kv.Value.BoxedValue = val;
        }

        private static object Get(string sec, string key)
        {
            foreach (var kv in Chainloader.PluginInfos["jj.valheim.wildfauna"].Instance.Config)
                if (kv.Key.Section == sec && kv.Key.Key == key) return kv.Value.BoxedValue;
            return null;
        }

        private void R(string s) { _report.WriteLine($"[{Time.realtimeSinceStartup,7:0.0}] {s}"); Logger.LogInfo(s); }

        private void Update()
        {
            // the game pauses itself (menu) when the window loses focus – keep the simulation running
            if (_inWorld)
            {
                if (Menu.IsVisible()) Menu.instance.Hide();
                if (Game.IsPaused()) { Game.Unpause(); R("unpaused"); }
            }
            if (!_started && FejdStartup.instance != null && Time.realtimeSinceStartup > 8f)
            {
                _started = true;
                StartCoroutine(MenuPhase());
            }
            if (!_inWorld && Player.m_localPlayer != null && ZNetScene.instance != null)
            {
                _inWorld = true;
                StartCoroutine(WorldPhase());
            }
        }

        // ------------------------------------------------------------------ main menu: dump + start world

        private IEnumerator MenuPhase()
        {
            yield return new WaitForSeconds(4f);
            var profile = new PlayerProfile("wftest", FileHelpers.FileSource.Local);
            profile.SetName("Tester");
            profile.m_firstSpawn = false;   // no valkyrie / intro text
            profile.Save();
            Game.SetProfile("wftest", FileHelpers.FileSource.Local);
            if (Net)
            {
                var hp = _server.Split(':');
                ZNet.SetServer(false, false, false, "", "", null);
                ZNet.ResetServerHost();
                ZNet.SetServerHost(hp[0], int.Parse(hp[1]), OnlineBackendType.Steamworks);
                R("joining " + _server + " (password given: " + (FejdStartup.ServerPassword != null) + ")");
                typeof(FejdStartup).GetMethod("LoadMainScene", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(FejdStartup.instance, null);
                StartCoroutine(JoinWatch());
                yield break;
            }
            var world = new World("wftest", "WildFaunaSeed") { m_fileSource = FileHelpers.FileSource.Local };
            world.SaveWorldFWLData(DateTime.Now);
            ZNet.SetServer(true, false, false, "wftest", "", world);
            ZNet.ResetServerHost();
            R("starting world");
            typeof(FejdStartup).GetMethod("LoadMainScene", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(FejdStartup.instance, null);
        }

        private IEnumerator JoinWatch()
        {
            float t0 = Time.realtimeSinceStartup;
            float wait = Environment.GetEnvironmentVariable("WF_TEST_EXPECT_REJECT") == "1" ? 75f : 180f;
            while (!_inWorld && Time.realtimeSinceStartup - t0 < wait) yield return null;
            if (_inWorld) { if (wait < 100f) R("JOIN: got into the world although the server should have turned this client away"); yield break; }
            R($"JOIN FAILED: not in the world after {wait:0} s, connection status {ZNet.GetConnectionStatus()}, back in the menu: {FejdStartup.instance != null}");
            R("DONE");
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        private void DumpPrefabs()
        {
            int n = 0;
            foreach (var go in ZNetScene.instance.m_prefabs.Where(p => p != null && p.name.StartsWith("WF_")))
            {
                n++;
                var comps = string.Join(",", go.GetComponents<Component>().Select(c => c.GetType().Name));
                var rends = go.GetComponentsInChildren<Renderer>(true)
                    .Select(r => $"{r.name}({(r.enabled && r.gameObject.activeSelf ? "on" : "off")}:{string.Join("/", r.sharedMaterials.Select(m => m ? m.name : "null"))})");
                R($"PREFAB {go.name} scale={go.transform.localScale.x:0.00} [{comps}] renderers: {string.Join(" ", rends)}");
            }
            foreach (var go in ZNetScene.instance.m_prefabs.Where(p => p != null && p.name.StartsWith("piece_wf_")))
                R($"PIECE {go.name}");
            R($"{n} WF_ prefabs in ZNetScene");
            // loot: nothing but what the species defines (no leftovers of the vanilla creature it is cloned from)
            foreach (var go in ZNetScene.instance.m_prefabs.Where(p => p != null && p.name.StartsWith("WF_") && p.GetComponent<Character>() != null))
            {
                var cd = go.GetComponent<CharacterDrop>(); var ch = go.GetComponent<Character>();
                string drops = cd == null ? "(no drop component)" : string.Join(", ", cd.m_drops.Select(d => (d.m_prefab ? d.m_prefab.name : "null") + " " + d.m_amountMin + "-" + d.m_amountMax + (d.m_chance < 1f ? " @" + d.m_chance.ToString("0.##") : "")));
                bool foreign = cd != null && cd.m_drops.Any(d => d.m_prefab != null && (d.m_prefab.name.StartsWith("Trophy") || d.m_prefab.name == "HareMeat" || d.m_prefab.name == "ScaleHide" || d.m_prefab.name == "WolfPelt" || d.m_prefab.name == "WolfFang" || d.m_prefab.name == "LeatherScraps" && !go.name.Contains("Squirrel")));
                R($"LOOT {(foreign ? "FOREIGN " : "")}{go.name}: [{drops}] defeatKey='{ch.m_defeatSetGlobalKey}' boss={ch.m_boss}");
            }
            // texts: every name and description must resolve in the game language
            int texts = 0, missing = 0;
            void Tx(string owner, string token)
            {
                if (string.IsNullOrEmpty(token)) return;
                texts++;
                string t = Localization.instance.Localize(token);
                if (t.Contains("[") || t.Contains("$") || string.IsNullOrWhiteSpace(t)) { missing++; R($"TEXT MISSING {owner}: {token} -> {t}"); }
            }
            foreach (var go in ZNetScene.instance.m_prefabs.Where(p => p != null && (p.name.StartsWith("WF_") || p.name.StartsWith("piece_wf_"))))
            {
                var ch = go.GetComponent<Character>(); if (ch != null) Tx(go.name, ch.m_name);
                var id = go.GetComponent<ItemDrop>(); if (id != null) { Tx(go.name, id.m_itemData.m_shared.m_name); Tx(go.name, id.m_itemData.m_shared.m_description); }
                var pc = go.GetComponent<Piece>(); if (pc != null) { Tx(go.name, pc.m_name); Tx(go.name, pc.m_description); }
                var cs = go.GetComponent<CraftingStation>(); if (cs != null) Tx(go.name, cs.m_name);
            }
            R($"TEXT {texts} names and descriptions checked in language {Localization.instance.GetSelectedLanguage()}, {missing} missing");
            // (for comparison: the vanilla items the hides are made from)
            foreach (var vn in new[] { "DeerHide", "WolfPelt", "TrollHide", "LoxPelt" })
            {
                var go = ZNetScene.instance.GetPrefab(vn); if (go == null) continue;
                var rends = go.GetComponentsInChildren<Renderer>(true)
                    .Select(r => $"{r.name}({(r.enabled && r.gameObject.activeSelf ? "on" : "off")}:{string.Join("/", r.sharedMaterials.Select(m => m ? m.name + "[" + (m.shader ? m.shader.name : "no shader") + "]" : "null"))})");
                R($"VANILLA {vn} renderers: {string.Join(" ", rends)}");
            }
            // save painted coat textures
            var done = new HashSet<Texture>();
            foreach (var go in ZNetScene.instance.m_prefabs.Where(p => p != null && p.name.StartsWith("WF_") && p.GetComponent<Character>() != null))
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var m = r.sharedMaterial;
                    if (m == null || !(m.name.Contains("_coat") || m.name.Contains("_mat"))) continue;
                    var t = m.GetTexture("_MainTex");
                    if (t == null || !done.Add(t)) continue;
                    SaveTex(t, Path.Combine(_out, "coat_" + go.name + ".png"), 512);
                }
        }

        private void IconSheet()
        {
            var items = ObjectDB.instance != null ? ObjectDB.instance.m_items : null;
            if (items == null || items.Count == 0) { R("ObjectDB empty in menu, icons later"); return; }
            var icons = items.Where(i => i != null && i.name.StartsWith("WF_")).Select(i => (i.name, i.GetComponent<ItemDrop>().m_itemData.GetIcon())).ToList();
            var pieces = ZNetScene.instance.m_prefabs.Where(p => p != null && p.name.StartsWith("piece_wf_")).Select(p => (p.name, p.GetComponent<Piece>().m_icon)).ToList();
            icons.AddRange(pieces);
            const int cell = 128; int cols = 8; int rows = (icons.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGBA32, false);
            var bg = Enumerable.Repeat(new Color32(40, 40, 40, 255), sheet.width * sheet.height).ToArray();
            sheet.SetPixels32(bg);
            for (int i = 0; i < icons.Count; i++)
            {
                var sp = icons[i].Item2;
                if (sp == null) { R("NO ICON: " + icons[i].Item1); continue; }
                var src = Readable(sp.texture, sp.texture.width, sp.texture.height);
                var r = sp.textureRect;
                int x0 = (i % cols) * cell, y0 = (rows - 1 - i / cols) * cell;
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        int sx = (int)(r.x + x * r.width / cell), sy = (int)(r.y + y * r.height / cell);
                        var c = src.GetPixel(sx, sy);
                        var b = sheet.GetPixel(x0 + x, y0 + y);
                        sheet.SetPixel(x0 + x, y0 + y, Color.Lerp(b, c, c.a));
                    }
                R($"icon {i}: {icons[i].Item1}");
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(_out, "icons.png"), sheet.EncodeToPNG());
        }

        private static Texture2D Readable(Texture t, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(t, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        private static void SaveTex(Texture t, string path, int size) => File.WriteAllBytes(path, Readable(t, size, size).EncodeToPNG());

        // ------------------------------------------------------------------ in world

        private IEnumerator WorldPhase()
        {
            R("in world");
            yield return new WaitForSeconds(12f);
            var player = Player.m_localPlayer;
            player.SetGodMode(true);
            typeof(Player).GetField("m_noPlacementCost", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(player, true);
            EnvMan.instance.m_debugTimeOfDay = true; EnvMan.instance.m_debugTime = 0.45f; EnvMan.instance.m_debugEnv = "Clear";
            if (Hud.instance != null) Hud.instance.m_userHidden = true;
            if (TextViewer.instance != null && TextViewer.instance.IsVisible()) TextViewer.instance.HideIntro();
            try { DumpPrefabs(); } catch (Exception e) { R("dump failed: " + e); }

            // flat-ish studio spot: player's position, ground height
            var origin = player.transform.position;
            R($"player at {origin}, biome {WorldGenerator.instance.GetBiome(origin)}");

            try { DumpNorth(); } catch (Exception e) { R("north dump failed: " + e); }
            if (_mode == "parts") yield return PartsStudy(origin);
            else if (_mode == "rig") { try { DumpRigs(); } catch (Exception e) { R("rig dump failed: " + e); } }
            else if (_mode == "ref") { try { DumpReferences(); } catch (Exception e) { R("reference dump failed: " + e); } }
            else if (_mode == "death") yield return Deaths(origin);
            else if (_mode == "trophy") yield return Trophies(origin);
            else if (_mode == "family") yield return Families(origin);
            else if (_mode == "gallery") yield return Gallery(origin);
            else if (_mode == "temper") yield return TemperTest(origin);
            else if (_mode == "ice") yield return IceTest();
            else if (_mode == "join") yield return NetJoin(origin);
            else if (_mode == "rejoin") yield return NetRejoin(origin);
            else if (_mode == "soak") yield return Soak();
            else if (_mode == "perf") yield return Perf(origin);
            else
            {
                if (_mode != "behaviour") yield return Photos(origin);
                if (_mode != "photos") yield return Behaviour(origin);
            }

            R("DONE");
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        private void DumpNorth()
        {
            var zs = ZoneSystem.instance;
            const Heightmap.Biome north = Heightmap.Biome.DeepNorth;
            foreach (var v in zs.m_vegetation)
            {
                string n = v.m_prefab != null ? v.m_prefab.name : v.m_name;
                bool icy = n.IndexOf("ice", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("frozen", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("floe", StringComparison.OrdinalIgnoreCase) >= 0;
                if ((v.m_biome & north) == 0 && !icy) continue;
                string F(string f) { var fi = v.GetType().GetField(f); return fi != null ? fi.GetValue(v)?.ToString() : "-"; }
                R($"NORTH veg {n} enable={v.m_enable} biome={v.m_biome} alt={F("m_minAltitude")}..{F("m_maxAltitude")} ocean={F("m_minOceanDepth")}..{F("m_maxOceanDepth")} amount={v.m_min}..{v.m_max} snap={v.m_snapToStaticSolid} water={F("m_snapToWater")}");
            }
            foreach (var l in zs.m_locations)
            {
                if ((l.m_biome & north) == 0) continue;
                string F(string f) { var fi = l.GetType().GetField(f); return fi != null ? fi.GetValue(l)?.ToString() : "-"; }
                R($"NORTH loc {l.m_prefabName} enable={l.m_enable} biome={l.m_biome} qty={l.m_quantity} alt={F("m_minAltitude")}..{F("m_maxAltitude")} water={F("m_snapToWater")}");
            }
            var ss = UnityEngine.Object.FindFirstObjectByType<SpawnSystem>();
            if (ss == null) { R("NORTH no spawn system"); return; }
            foreach (var list in ss.m_spawnLists)
                foreach (var d in list.m_spawners)
                {
                    if (d.m_prefab == null || (d.m_biome & (north | Heightmap.Biome.Ocean)) == 0) continue;
                    R($"NORTH spawn {d.m_prefab.name} enabled={d.m_enabled} biome={d.m_biome} alt={d.m_minAltitude}..{d.m_maxAltitude} ocean={d.m_minOceanDepth}..{d.m_maxOceanDepth} tilt<{d.m_maxTilt} offset={d.m_groundOffset} max={d.m_maxSpawned} key={d.m_requiredGlobalKey} env=[{string.Join(",", d.m_requiredEnvironments)}]");
                }
        }

        private static Vector3 Ground(Vector3 p)
        {
            if (ZoneSystem.instance.GetSolidHeight(p, out float h)) p.y = h; return p;
        }

        /// <summary>Freezes a spawned object for a studio photo: no AI, no physics, no structural integrity.</summary>
        private static void Freeze(GameObject go)
        {
            foreach (var ai in go.GetComponentsInChildren<BaseAI>()) ai.enabled = false;
            foreach (var ch in go.GetComponentsInChildren<Character>()) ch.enabled = false;
            foreach (var wnt in go.GetComponentsInChildren<WearNTear>()) wnt.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) { rb.velocity = Vector3.zero; rb.isKinematic = true; rb.useGravity = false; }
        }

        private IEnumerator Photos(Vector3 origin)
        {
            var cam = GameCamera.instance;
            cam.enabled = false;
            var c = Camera.main;
            var ids = new[] { "BrownBear", "PolarBear", "Fox", "ArcticFox", "Deer", "RedDeer", "Beaver", "Reindeer", "WildBoar", "Rabbit", "TimberWolf", "Squirrel", "Badger" };
            if (!string.IsNullOrEmpty(_only)) ids = _only.Split(',');
            // studio high above the ground: nothing to run away from, no terrain or grass in front of the lens
            var basePos = origin + new Vector3(0f, 22f, 0f);
            foreach (var id in ids)
            {
                var spawned = new List<GameObject>();
                float x = 0f; float maxSize = 0.5f;
                // bears: a vanilla Bjørn at the end of the row for comparison
                var row = new List<string> { "WF_" + id + "_M", "WF_" + id + "_F", "WF_" + id + "_Young" };
                // vanilla base animal at the end of the row for comparison (colour/size calibration)
                var refs = new Dictionary<string, string> { ["Rabbit"] = "Hare", ["Squirrel"] = "Hare", ["Fox"] = "Wolf", ["ArcticFox"] = "Wolf", ["Badger"] = "Boar",
                    ["TimberWolf"] = "Wolf", ["Deer"] = "Deer", ["RedDeer"] = "Deer", ["Reindeer"] = "Deer", ["Moose"] = "Deer", ["WildBoar"] = "Boar",
                    ["BrownBear"] = "Bjorn", ["PolarBear"] = "Bjorn", ["Beaver"] = "Boar" };
                if (refs.TryGetValue(id, out var refName)) row.Add(refName);
                foreach (var suffix in row)
                {
                    var prefab = ZNetScene.instance.GetPrefab(suffix);
                    if (prefab == null) { R("missing prefab " + suffix); continue; }
                    float size = Mathf.Max(0.4f, prefab.transform.localScale.x * BaseLen(prefab));
                    maxSize = Mathf.Max(maxSize, size);
                    var pos = basePos + new Vector3(x + size * 0.5f, 0f, 0f);
                    x += size * 1.25f + 0.4f;
                    var go = Instantiate(prefab, pos, Quaternion.LookRotation(Vector3.right));
                    Freeze(go);
                    spawned.Add(go);
                }
                yield return new WaitForSeconds((id == ids[0] ? 5f : 1.5f));   // the first group needs longer to fade in
                if (spawned.Count > 0) foreach (var rr in spawned[0].GetComponentsInChildren<Renderer>()) { var mm = rr.sharedMaterial; if (mm == null) continue; string F(string p) => mm.HasProperty(p) ? mm.GetFloat(p).ToString("0.00") : "-"; string Cc(string p) => mm.HasProperty(p) ? mm.GetColor(p).ToString() : "-"; R($"  MAT {rr.name}: {mm.name} shader={mm.shader.name} kw=[{string.Join(",", mm.shaderKeywords)}] tex={(mm.mainTexture ? mm.mainTexture.name + " " + mm.mainTexture.width : "null")} metal={F("_Metallic")} gloss={F("_Glossiness")} useGM={F("_UseGlossmap")} metalGloss={F("_MetalGloss")} color={Cc("_Color")} emis={Cc("_EmissionColor")} metalCol={Cc("_MetalColor")} props={string.Join(",", mm.GetTexturePropertyNames().Where(t => mm.GetTexture(t) != null).Select(t => t + ":" + mm.GetTexture(t).name))}"); }
                foreach (var go in spawned) R($"  {go.name} pos {go.transform.position} scale {go.transform.localScale.x:0.00}");
                // frame the row by its renderers in front of a neutral backdrop
                var bb = new Bounds(basePos, Vector3.one * 0.1f);
                foreach (var go in spawned) foreach (var rr in go.GetComponentsInChildren<Renderer>()) if (rr.enabled && !(rr is ParticleSystemRenderer)) bb.Encapsulate(rr.bounds);
                Backdrop(bb);
                float tanV = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * c.aspect;
                float dist = Mathf.Max(bb.extents.x / tanH, bb.extents.y / tanV) * 1.25f + bb.extents.z;
                var center = bb.center;
                c.transform.position = center + new Vector3(0f, bb.extents.y * 0.3f, -dist);
                c.transform.LookAt(center);
                yield return Shot($"{id}_side");
                c.transform.position = center + new Vector3(dist * 0.55f, bb.extents.y * 0.6f, -dist * 0.85f);
                c.transform.LookAt(center);
                yield return Shot($"{id}_front");
                if (spawned.Count > 0)
                {
                    var mb = new Bounds(spawned[0].transform.position, Vector3.one * 0.05f);
                    foreach (var rr in spawned[0].GetComponentsInChildren<Renderer>()) if (rr.enabled && !(rr is ParticleSystemRenderer)) mb.Encapsulate(rr.bounds);
                    var head = spawned[0].GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
                    if (head != null)
                    {
                        var hp = head.position;
                        float hd = Mathf.Max(mb.size.magnitude * 0.45f, 0.8f);     // small animals: stay outside the near plane
                        c.transform.position = hp + new Vector3(hd * 0.75f, hd * 0.2f, -hd * 0.65f);
                        c.transform.LookAt(hp);
                        yield return Shot($"{id}_head");
                        // whole male from behind-left (tail, rump)
                        c.transform.position = mb.center + new Vector3(-mb.size.magnitude * 0.9f, mb.size.magnitude * 0.35f, -mb.size.magnitude * 0.9f);
                        c.transform.LookAt(mb.center);
                        yield return Shot($"{id}_rear");
                        // rest pose: a copy with the animator off from the first frame
                        var restGo = Instantiate(ZNetScene.instance.GetPrefab("WF_" + id + "_M"), mb.center + new Vector3(0f, 0f, -mb.size.magnitude * 0.6f), Quaternion.LookRotation(Vector3.right));
                        foreach (var an in restGo.GetComponentsInChildren<Animator>()) an.enabled = false;
                        Freeze(restGo);
                        yield return new WaitForSeconds(1f);
                        c.transform.position = restGo.transform.position + new Vector3(0f, mb.size.magnitude * 0.2f, -mb.size.magnitude * 1.1f);
                        c.transform.LookAt(restGo.transform.position + Vector3.up * mb.extents.y);
                        yield return Shot($"{id}_rest");
                        ZNetScene.instance.Destroy(restGo);
                        // running pose (animator driven directly, the character itself is frozen)
                        foreach (var an in spawned[0].GetComponentsInChildren<Animator>()) { an.SetFloat("forward_speed", 6f); an.SetBool("onGround", true); }
                        yield return new WaitForSeconds(0.45f);
                        c.transform.position = mb.center + new Vector3(0f, mb.size.magnitude * 0.15f, -mb.size.magnitude * 1.3f);
                        c.transform.LookAt(mb.center);
                        yield return Shot($"{id}_run");
                    }
                }
                foreach (var go in spawned) ZNetScene.instance.Destroy(go);
                yield return new WaitForSeconds(0.3f);
            }

            if (_backdrop != null) { Destroy(_backdrop); _backdrop = null; }
            if (!string.IsNullOrEmpty(_only)) { cam.enabled = true; yield break; }
            // pieces
            var pieces = ZNetScene.instance.m_prefabs.Where(p => p != null && p.name.StartsWith("piece_wf_")).ToList();
            var ppos = origin + new Vector3(0f, 90f, 40f);
            var placed = new List<GameObject>();
            float px = 0f;
            foreach (var p in pieces)
            {
                var go = Instantiate(p, ppos + new Vector3(px, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
                Freeze(go);
                placed.Add(go);
                px += p.name.Contains("rug") ? 3f : 3.5f;
            }
            yield return new WaitForSeconds(1f);
            // fill the trough so the hay shows
            foreach (var go in placed)
            {
                var cont = go.GetComponent<Container>();
                if (cont != null) cont.GetInventory().AddItem(ObjectDB.instance.GetItemPrefab("Carrot"), 5);
            }
            yield return new WaitForSeconds(1.5f);
            for (int i = 0; i < placed.Count; i++)
            {
                var pc = placed[i].transform.position + Vector3.up * 0.8f;
                c.transform.position = pc + new Vector3(2.2f, 2.2f, -3.2f);
                c.transform.LookAt(pc);
                yield return Shot("piece_" + pieces[i].name);
            }
            foreach (var go in placed) ZNetScene.instance.Destroy(go);
            try { IconSheet(); } catch (Exception e) { R("icon sheet failed: " + e); }
            cam.enabled = true;
        }

        /// <summary>
        /// Part study: photographs a creature once complete and once with each of its renderers hidden, plus a
        /// vanilla reference (WF_TEST_ONLY = prefab[,reference]). Used to identify which mesh part is which.
        /// </summary>
        private IEnumerator PartsStudy(Vector3 origin)
        {
            GameCamera.instance.enabled = false;
            var c = Camera.main;
            var names = (string.IsNullOrEmpty(_only) ? "WF_BrownBear_M,Bjorn" : _only).Split(',');
            var prefab = ZNetScene.instance.GetPrefab(names[0]);
            if (prefab == null) { R("missing " + names[0]); yield break; }
            var parts = prefab.GetComponentsInChildren<Renderer>(true).Select(r => r.name).ToList();
            R("parts of " + names[0] + ": " + string.Join(", ", parts));
            var pos = origin + new Vector3(0f, 90f, 0f);
            for (int v = -1; v <= parts.Count; v++)
            {
                string label = v < 0 ? "all" : v < parts.Count ? "no_" + parts[v] : "only_main";
                var src = v == parts.Count && names.Length > 1 ? prefab : prefab;
                var go = Instantiate(src, pos, Quaternion.LookRotation(Vector3.right));
                Freeze(go);
                var rs = go.GetComponentsInChildren<Renderer>(true);
                if (v >= 0 && v < parts.Count) foreach (var r in rs) if (r.name == parts[v]) r.enabled = false;
                if (v == parts.Count)   // keep only the biggest skinned mesh
                {
                    var main = rs.OfType<SkinnedMeshRenderer>().Where(r => r.sharedMesh != null).OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
                    foreach (var r in rs) r.enabled = r == main;
                    R("only_main = " + (main ? main.name : "-"));
                }
                yield return new WaitForSeconds(v < 0 ? 5f : 1.5f);
                var center = pos + Vector3.up * 0.9f;
                c.transform.position = center + new Vector3(0.6f, 0.5f, -4.2f); c.transform.LookAt(center);
                yield return Shot("parts_" + label + "_side");
                c.transform.position = center + new Vector3(3f, 1.2f, -2.4f); c.transform.LookAt(center + Vector3.right * 0.6f);
                yield return Shot("parts_" + label + "_front");
                ZNetScene.instance.Destroy(go);
                yield return new WaitForSeconds(0.3f);
            }
            if (names.Length > 1 && ZNetScene.instance.GetPrefab(names[1]) is GameObject refPrefab)
            {
                var go = Instantiate(refPrefab, pos, Quaternion.LookRotation(Vector3.right));
                Freeze(go);
                yield return new WaitForSeconds(1.5f);
                var center = pos + Vector3.up * 0.9f;
                c.transform.position = center + new Vector3(0.6f, 0.5f, -4.2f); c.transform.LookAt(center);
                yield return Shot("parts_ref_" + names[1] + "_side");
                c.transform.position = center + new Vector3(3f, 1.2f, -2.4f); c.transform.LookAt(center + Vector3.right * 0.6f);
                yield return Shot("parts_ref_" + names[1] + "_front");
                ZNetScene.instance.Destroy(go);
            }
            GameCamera.instance.enabled = true;
        }

        /// <summary>
        /// Rig dump (WF_TEST_ONLY = vanilla prefab names): bone hierarchy with rest positions/axes in root space,
        /// mesh thickness per dominant bone, death effects and the ragdoll's structure. Written to rig_*.txt.
        /// </summary>
        private void DumpRigs()
        {
            var names = (string.IsNullOrEmpty(_only) ? "Hare,Wolf,Deer,Bjorn,Boar" : _only).Split(',');
            var animals = ZNetScene.instance.m_prefabs.Where(p => p != null && p.GetComponent<Character>() != null && !p.name.StartsWith("WF_")).Select(p => p.name).OrderBy(n => n);
            R("VANILLA CHARACTERS: " + string.Join(", ", animals));
            foreach (var n in names)
            {
                var prefab = ZNetScene.instance.GetPrefab(n);
                if (prefab == null) { R("missing " + n); continue; }
                using (var w = new StreamWriter(Path.Combine(_out, "rig_" + n + ".txt")))
                {
                    var root = prefab.transform;
                    var inv = root.worldToLocalMatrix;
                    w.WriteLine($"PREFAB {n} scale {root.localScale} components [{string.Join(",", prefab.GetComponents<Component>().Select(c => c.GetType().Name))}]");
                    var col = prefab.GetComponent<CapsuleCollider>();
                    if (col) w.WriteLine($"capsule c={col.center} r={col.radius} h={col.height} dir={col.direction}");
                    void Walk(Transform t, int d)
                    {
                        var p = inv.MultiplyPoint3x4(t.position);
                        Vector3 ax(Vector3 v) => inv.MultiplyVector(t.TransformDirection(v)).normalized;
                        var comps = string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name));
                        w.WriteLine($"{new string(' ', d * 2)}{t.name} p=({p.x:0.000},{p.y:0.000},{p.z:0.000}) X={F(ax(Vector3.right))} Y={F(ax(Vector3.up))} Z={F(ax(Vector3.forward))} ls={t.localScale.x:0.00} {(t.gameObject.activeSelf ? "" : "[inactive]")} {comps}");
                        foreach (Transform ch in t) Walk(ch, d + 1);
                    }
                    Walk(root, 0);
                    foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var m = smr.sharedMesh;
                        w.WriteLine($"SMR {smr.name} mesh={(m ? m.name : "null")} verts={(m ? m.vertexCount : 0)} readable={(m ? m.isReadable : false)} root={(smr.rootBone ? smr.rootBone.name : "-")} bones={smr.bones.Length} mats={string.Join("/", smr.sharedMaterials.Select(x => x ? x.name + ":" + x.shader.name : "null"))}");
                        w.WriteLine("  bones: " + string.Join(" ", smr.bones.Select(b => b ? b.name : "null")));
                        if (m == null || !m.isReadable) continue;
                        // thickness per dominant bone in the rest pose
                        var verts = m.vertices; var bw = m.boneWeights; var bind = m.bindposes; var bones = smr.bones;
                        var sk = new Matrix4x4[bones.Length];
                        for (int i = 0; i < bones.Length; i++) sk[i] = inv * bones[i].localToWorldMatrix * bind[i];
                        var groups = new Dictionary<int, List<Vector3>>();
                        for (int v = 0; v < verts.Length; v++)
                        {
                            var b = bw[v];
                            var p = sk[b.boneIndex0].MultiplyPoint3x4(verts[v]) * b.weight0 + sk[b.boneIndex1].MultiplyPoint3x4(verts[v]) * b.weight1 +
                                    sk[b.boneIndex2].MultiplyPoint3x4(verts[v]) * b.weight2 + sk[b.boneIndex3].MultiplyPoint3x4(verts[v]) * b.weight3;
                            if (!groups.TryGetValue(b.boneIndex0, out var l)) groups[b.boneIndex0] = l = new List<Vector3>();
                            l.Add(p);
                        }
                        foreach (var kv in groups.OrderBy(k => k.Key))
                        {
                            var l = kv.Value;
                            var mn = l.Aggregate(Vector3.positiveInfinity, Vector3.Min); var mx = l.Aggregate(Vector3.negativeInfinity, Vector3.Max);
                            w.WriteLine($"  dom {bones[kv.Key].name}: n={l.Count} min={F(mn)} max={F(mx)}");
                        }
                    }
                    var ch2 = prefab.GetComponent<Character>();
                    if (ch2 != null)
                        foreach (var e in ch2.m_deathEffects.m_effectPrefabs)
                        {
                            if (e.m_prefab == null) continue;
                            w.WriteLine($"DEATH {e.m_prefab.name} enabled={e.m_enabled} inheritScale={e.m_inheritParentScale} scale={e.m_scale} attach={e.m_attach}");
                            var rd = e.m_prefab.GetComponent("Ragdoll");
                            if (rd == null) continue;
                            w.WriteLine($"  ragdoll comps [{string.Join(",", e.m_prefab.GetComponents<Component>().Select(c => c.GetType().Name))}]");
                            foreach (var r in e.m_prefab.GetComponentsInChildren<Renderer>(true)) w.WriteLine($"  rend {r.name} {r.GetType().Name} mats={string.Join("/", r.sharedMaterials.Select(x => x ? x.name : "null"))}");
                            foreach (var j in e.m_prefab.GetComponentsInChildren<Joint>(true)) w.WriteLine($"  joint {j.name} -> {(j.connectedBody ? j.connectedBody.name : "-")} auto={j.autoConfigureConnectedAnchor}");
                            foreach (var rb in e.m_prefab.GetComponentsInChildren<Rigidbody>(true)) w.WriteLine($"  body {rb.name} mass={rb.mass}");
                            var rinv = e.m_prefab.transform.worldToLocalMatrix;
                            foreach (var t in e.m_prefab.GetComponentsInChildren<Transform>(true)) { var p = rinv.MultiplyPoint3x4(t.position); w.WriteLine($"  rt {t.name} ({p.x:0.000},{p.y:0.000},{p.z:0.000})"); }
                        }
                }
                R("rig dumped: " + n);
            }
        }

        /// <summary>
        /// Writes the vanilla animals' bodies in the rest pose (OBJ, root space) with their textures and material
        /// settings - local reference material for modelling (benchmark renders, style study). Never shipped.
        /// </summary>
        private void DumpReferences()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var names = (string.IsNullOrEmpty(_only) ? "Wolf,Deer,Boar,Bjorn,Hare" : _only).Split(',');
            var parking = new GameObject("WF_RefParking"); parking.SetActive(false);
            foreach (var n in names)
            {
                var prefab = ZNetScene.instance.GetPrefab(n);
                if (prefab == null) { R("missing " + n); continue; }
                var visual = prefab.transform.Find("Visual") ?? prefab.transform;
                // an inactive copy: no Awake runs, the prefab itself stays untouched
                var copy = Instantiate(visual.gameObject, parking.transform);
                copy.transform.localPosition = visual.localPosition; copy.transform.localRotation = visual.localRotation; copy.transform.localScale = visual.localScale;
                var inv = parking.transform.worldToLocalMatrix;
                int part = 0;
                using (var info = new StreamWriter(Path.Combine(_out, "ref_" + n + ".txt")))
                    foreach (var smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var src = smr.sharedMesh; if (src == null) continue;
                        bool active = smr.gameObject.activeSelf && smr.enabled;
                        string id = n + "_" + part++;
                        var baked = new Mesh();
                        Vector3[] verts, norms; Vector2[] uvs; int[] tris;
                        string how;
                        if (src.isReadable)
                        {
                            how = "skinned";
                            var v0 = src.vertices; var n0 = src.normals; var bw = src.boneWeights; var bind = src.bindposes; var bones = smr.bones;
                            var sk = new Matrix4x4[bones.Length];
                            for (int i = 0; i < bones.Length; i++) sk[i] = inv * bones[i].localToWorldMatrix * bind[i];
                            verts = new Vector3[v0.Length]; norms = new Vector3[v0.Length];
                            for (int v = 0; v < v0.Length; v++)
                            {
                                var b = bw[v];
                                verts[v] = sk[b.boneIndex0].MultiplyPoint3x4(v0[v]) * b.weight0 + sk[b.boneIndex1].MultiplyPoint3x4(v0[v]) * b.weight1 +
                                           sk[b.boneIndex2].MultiplyPoint3x4(v0[v]) * b.weight2 + sk[b.boneIndex3].MultiplyPoint3x4(v0[v]) * b.weight3;
                                norms[v] = (n0.Length == v0.Length ? sk[b.boneIndex0].MultiplyVector(n0[v]) : Vector3.up).normalized;
                            }
                            uvs = src.uv; tris = src.triangles;
                            using (var w = new StreamWriter(Path.Combine(_out, "ref_" + id + ".weights.txt")))
                            {
                                w.WriteLine(string.Join("|", bones.Select(b => b ? b.name : "null")));
                                for (int v = 0; v < bw.Length; v++)
                                    w.WriteLine(string.Format(ci, "{0} {1:0.###} {2} {3:0.###} {4} {5:0.###} {6} {7:0.###}", bw[v].boneIndex0, bw[v].weight0, bw[v].boneIndex1, bw[v].weight1, bw[v].boneIndex2, bw[v].weight2, bw[v].boneIndex3, bw[v].weight3));
                            }
                        }
                        else
                        {
                            how = "baked";
                            smr.BakeMesh(baked, true);
                            var toRoot = inv * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                            verts = baked.vertices.Select(v => toRoot.MultiplyPoint3x4(v)).ToArray();
                            norms = baked.normals.Select(v => toRoot.MultiplyVector(v).normalized).ToArray();
                            uvs = baked.uv; tris = baked.triangles;
                        }
                        using (var w = new StreamWriter(Path.Combine(_out, "ref_" + id + ".obj")))
                        {
                            w.WriteLine("# " + n + " / " + smr.name + " (" + how + "), Unity root space (x right, y up, z forward)");
                            foreach (var v in verts) w.WriteLine(string.Format(ci, "v {0:0.#####} {1:0.#####} {2:0.#####}", v.x, v.y, v.z));
                            bool hasUv = uvs != null && uvs.Length == verts.Length, hasN = norms.Length == verts.Length;
                            if (hasUv) foreach (var t in uvs) w.WriteLine(string.Format(ci, "vt {0:0.#####} {1:0.#####}", t.x, t.y));
                            if (hasN) foreach (var t in norms) w.WriteLine(string.Format(ci, "vn {0:0.####} {1:0.####} {2:0.####}", t.x, t.y, t.z));
                            string I(int i) => hasUv && hasN ? $"{i}/{i}/{i}" : hasUv ? $"{i}/{i}" : hasN ? $"{i}//{i}" : $"{i}";
                            for (int t = 0; t + 2 < tris.Length; t += 3) w.WriteLine($"f {I(tris[t] + 1)} {I(tris[t + 1] + 1)} {I(tris[t + 2] + 1)}");
                        }
                        var mn = verts.Aggregate(Vector3.positiveInfinity, Vector3.Min); var mx = verts.Aggregate(Vector3.negativeInfinity, Vector3.Max);
                        info.WriteLine($"PART {id} smr={smr.name} active={active} mesh={src.name} {how} verts={verts.Length} tris={tris.Length / 3} min={mn:0.000} max={mx:0.000}");
                        int mi = 0;
                        foreach (var mat in smr.sharedMaterials)
                        {
                            if (mat == null) continue;
                            var sb = new System.Text.StringBuilder();
                            var sh = mat.shader;
                            for (int i = 0; i < sh.GetPropertyCount(); i++)
                            {
                                string pn = sh.GetPropertyName(i); var pt = sh.GetPropertyType(i);
                                if (pt == UnityEngine.Rendering.ShaderPropertyType.Texture)
                                {
                                    var tex = mat.GetTexture(pn);
                                    if (tex == null) { sb.Append($" {pn}=null"); continue; }
                                    var t2 = tex as Texture2D;
                                    sb.Append($" {pn}={tex.name}[{tex.width}x{tex.height} filter={tex.filterMode} mips={(t2 ? t2.mipmapCount : 0)} fmt={(t2 ? t2.format.ToString() : "?")} aniso={tex.anisoLevel}]");
                                    try
                                    {
                                        // linear copy for data maps (normals, metal/gloss), sRGB for colour
                                        bool data = pn.Contains("Bump") || pn.Contains("Metal") || pn.Contains("Normal");
                                        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, data ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
                                        Graphics.Blit(tex, rt);
                                        var prev = RenderTexture.active; RenderTexture.active = rt;
                                        var cp = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, data);
                                        cp.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); cp.Apply();
                                        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                        File.WriteAllBytes(Path.Combine(_out, $"ref_{id}_m{mi}{pn}.png"), cp.EncodeToPNG());
                                    }
                                    catch (Exception e) { sb.Append("(read failed: " + e.Message + ")"); }
                                }
                                else if (pt == UnityEngine.Rendering.ShaderPropertyType.Color) sb.Append($" {pn}={mat.GetColor(pn)}");
                                else if (pt == UnityEngine.Rendering.ShaderPropertyType.Float || pt == UnityEngine.Rendering.ShaderPropertyType.Range) sb.Append(string.Format(ci, " {0}={1:0.###}", pn, mat.GetFloat(pn)));
                            }
                            info.WriteLine($"  MAT {mi} {mat.name} shader={sh.name} keywords=[{string.Join(",", mat.shaderKeywords)}]{sb}");
                            mi++;
                        }
                    }
                DestroyImmediate(copy);
                R("reference dumped: " + n);
            }
            DestroyImmediate(parking);
        }

        private static string F(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

        /// <summary>Kills one male of each species on the ground and photographs/inspects the corpse (own ragdoll).</summary>
        private IEnumerator Deaths(Vector3 origin)
        {
            GameCamera.instance.enabled = false;
            var c = Camera.main;
            var ids = (string.IsNullOrEmpty(_only) ? "Rabbit,Squirrel,Fox,ArcticFox,Badger,BrownBear,PolarBear,Reindeer,Beaver,Deer,WildBoar,RedDeer,TimberWolf" : _only).Split(',');
            Player.m_localPlayer.SetGhostMode(true);
            var basePos = Ground(origin + new Vector3(0f, 0f, 30f));
            // an open spot: no tree, bush or rock within seven metres
            int solid = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece");
            bool open = false;
            for (float r = 12f; r <= 70f && !open; r += 6f)
                for (int k = 0; k < 12 && !open; k++)
                {
                    var q = Ground(origin + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * r);
                    if (q.y < ZoneSystem.instance.m_waterLevel + 0.5f) continue;
                    if (Physics.OverlapSphere(q + Vector3.up * 3f, 7f, solid).Length == 0) { basePos = q; open = true; }
                }
            R($"death spot {basePos}, open: {open}");
            foreach (var id in ids)
            {
                var prefab = ZNetScene.instance.GetPrefab("WF_" + id + "_M");
                if (prefab == null) { R("missing " + id); continue; }
                var pos = Ground(basePos) + Vector3.up * 0.3f;
                var go = Instantiate(prefab, pos, Quaternion.LookRotation(Vector3.right));
                yield return new WaitForSeconds(1.5f);
                var ch = go.GetComponent<Character>();
                var hit = new HitData { m_point = ch.GetCenterPoint(), m_dir = Vector3.right };
                hit.m_damage.m_damage = 99999f;
                ch.Damage(hit);
                yield return new WaitForSeconds(1.2f);
                var rag = UnityEngine.Object.FindObjectsByType<Ragdoll>(FindObjectsSortMode.None).Where(r => r != null && Vector3.Distance(r.transform.position, pos) < 8f).ToList();
                foreach (var r in rag)
                {
                    var rends = r.GetComponentsInChildren<Renderer>().Where(x => x.enabled && x.gameObject.activeInHierarchy).Select(x => x.name);
                    R($"DEATH {id}: ragdoll {r.name} scale {r.transform.localScale.x:0.00} visible [{string.Join(",", rends)}]");
                }
                if (rag.Count == 0)
                    R($"DEATH {id}: no ragdoll near; dead={ch == null || ch.IsDead()} all ragdolls: " + string.Join("; ", UnityEngine.Object.FindObjectsByType<Ragdoll>(FindObjectsSortMode.None).Select(r => r.name + "@" + Vector3.Distance(r.transform.position, pos).ToString("0.0"))));
                var target = rag.Count > 0 ? rag[0].GetAverageBodyPosition() : pos;
                float d = Mathf.Max(1.2f, prefab.transform.localScale.x * 4f);
                c.transform.position = target + new Vector3(d * 0.35f, d * 0.8f, -d * 0.6f);      // (close and from above: bushes stay out of the way)
                c.transform.LookAt(target);
                yield return Shot("death_" + id);
                foreach (var r in rag) if (r != null) ZNetScene.instance.Destroy(r.gameObject);
                yield return new WaitForSeconds(0.5f);
            }
            GameCamera.instance.enabled = true;
        }

        /// <summary>Every WF trophy (plus vanilla wolf/deer) on a wall item stand and lying on the ground.</summary>
        private IEnumerator Trophies(Vector3 origin)
        {
            GameCamera.instance.enabled = false;
            var c = Camera.main;
            var names = ObjectDB.instance.m_items.Where(i => i != null && i.name.StartsWith("WF_Trophy")).Select(i => i.name).ToList();
            names.Add("TrophyWolf"); names.Add("TrophyDeer");
            var basePos = origin + new Vector3(0f, 22f, 0f);
            var stand = ZNetScene.instance.GetPrefab("itemstand");
            var setVis = typeof(ItemStand).GetMethod("SetVisualItem", BindingFlags.NonPublic | BindingFlags.Instance);
            var placed = new List<GameObject>();
            for (int i = 0; i < names.Count; i++)
            {
                var p = basePos + new Vector3(i * 1.6f, 0f, 0f);
                var s = Instantiate(stand, p, Quaternion.identity);
                Freeze(s);
                placed.Add(s);
                yield return null;
                try { setVis.Invoke(s.GetComponent<ItemStand>(), new object[] { names[i].GetStableHashCode(), 0, 1, 0 }); }
                catch (Exception e) { R("stand failed " + names[i] + ": " + e.InnerException?.Message); }
                var drop = Instantiate(ObjectDB.instance.GetItemPrefab(names[i]), p + new Vector3(0f, -1.6f, -1.2f), Quaternion.Euler(0f, 200f, 0f));
                Freeze(drop);
                placed.Add(drop);
                R("trophy " + i + ": " + names[i]);
            }
            // orientation probe: one bear trophy in six rotations relative to the stand's attach point
            var rots = new[] { Quaternion.identity, Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(0f, -90f, 0f) };
            for (int k = 0; k < rots.Length; k++)
            {
                var p = basePos + new Vector3(k * 1.6f, 3f, 0f);
                var s = Instantiate(stand, p, Quaternion.identity);
                Freeze(s); placed.Add(s);
                yield return null;
                setVis.Invoke(s.GetComponent<ItemStand>(), new object[] { "WF_TrophyBrownBear".GetStableHashCode(), 0, 1, 0 });
                yield return null;
                var h = s.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "WF_TrophyHead");
                var standAttach = s.GetComponent<ItemStand>().m_attachOther;
                if (h != null)
                {
                    h.rotation = (h.parent.parent != null ? h.parent.parent.rotation : h.parent.rotation) * rots[k];
                    var att = h.parent;
                    R($"probe {k}: head parent {att.name} attachLossyRot fwd={att.forward} up={att.up}; stand {s.transform.forward}");
                }
            }
            yield return new WaitForSeconds(2f);
            c.transform.position = basePos + new Vector3(4f, 3.6f, -4.5f);
            c.transform.LookAt(basePos + new Vector3(4f, 3f, 0f));
            yield return Shot("trophy_probe");
            for (int i = 0; i < names.Count; i += 3)
            {
                var p = basePos + new Vector3(i * 1.6f + 1.6f, -0.6f, 0f);
                c.transform.position = p + new Vector3(0.8f, 0.6f, -3.6f);
                c.transform.LookAt(p);
                yield return Shot("trophies_" + i);
            }
            foreach (var g in placed) if (g != null) Destroy(g);
            GameCamera.instance.enabled = true;
        }

        /// <summary>World-spawn style family test for every species: leader spawned with the spawner flag set.</summary>
        private IEnumerator Families(Vector3 origin)
        {
            var flag = Type.GetType("WildFauna.FaunaLife, WildFauna").GetField("WorldSpawnActive", BindingFlags.NonPublic | BindingFlags.Static);
            var ids = (string.IsNullOrEmpty(_only) ? "BrownBear,PolarBear,Rabbit,Beaver,Squirrel,Fox,Badger,Reindeer,WildBoar" : _only).Split(',');
            Player.m_localPlayer.SetGhostMode(true);
            int k = 0;
            foreach (var id in ids)
            {
                var def = Type.GetType("WildFauna.Species, WildFauna");
                // leader: male for packs, female otherwise - try the female first, the male if it brings nobody
                foreach (var sex in new[] { "_F", "_M" })
                {
                    var pos = Ground(origin + new Vector3(-60f + (k++ % 6) * 25f, 0f, 40f + (k / 6) * 25f)) + Vector3.up * 0.3f;
                    flag.SetValue(null, true);
                    var lead = Instantiate(ZNetScene.instance.GetPrefab("WF_" + id + sex), pos, Quaternion.identity);
                    flag.SetValue(null, false);
                    yield return new WaitForSeconds(2.5f);
                    var near = Character.GetAllCharacters().Where(ch => ch != null && ch.gameObject != lead && ch.name.StartsWith("WF_" + id) && Vector3.Distance(ch.transform.position, pos) < 30f).ToList();
                    R($"FAMILY {id}{sex}: " + (near.Count == 0 ? "alone" : string.Join(", ", near.Select(ch => ch.name.Replace("(Clone)", "") + (ch.IsDead() ? "(dead)" : "") + "@" + Vector3.Distance(ch.transform.position, pos).ToString("0.0")))));
                    foreach (var ch in near) ZNetScene.instance.Destroy(ch.gameObject);
                    ZNetScene.instance.Destroy(lead);
                    yield return new WaitForSeconds(0.3f);
                }
            }
        }

        // ------------------------------------------------------------------ sea ice of the far north

        /// <summary>Travels to a Deep North shore with sea ice and checks the ice spawn of the polar bear there.</summary>
        private IEnumerator IceTest()
        {
            var player = Player.m_localPlayer;
            player.SetGhostMode(true);
            var wg = WorldGenerator.instance; float water = ZoneSystem.instance.m_waterLevel;
            // every WildFauna spawn entry (biomes, heights)
            var ss0 = UnityEngine.Object.FindFirstObjectByType<SpawnSystem>();
            if (ss0 != null)
                foreach (var list in ss0.m_spawnLists)
                    foreach (var d in list.m_spawners)
                        if (d.m_prefab != null && d.m_prefab.name.StartsWith("WF_"))
                            R($"SPAWN {d.m_name}: biome={d.m_biome} alt={d.m_minAltitude}..{d.m_maxAltitude} forest={d.m_inForest}/{d.m_outsideForest} day={d.m_spawnAtDay} night={d.m_spawnAtNight} chance={d.m_spawnChance} max={d.m_maxSpawned}");
            // a shallow Deep North sea next to land
            Vector3 best = Vector3.zero; bool found = false;
            for (float z = 8000f; z <= 10200f && !found; z += 64f)
                for (float x = -3000f; x <= 3000f && !found; x += 64f)
                {
                    if (new Vector2(x, z).magnitude > 10000f) continue;
                    if (wg.GetBiome(x, z) != Heightmap.Biome.DeepNorth) continue;
                    float h = wg.GetHeight(x, z);
                    if (h > water - 3f || h < water - 15f) continue;
                    bool land = false;
                    for (int k = 0; k < 8 && !land; k++) { var q = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 60f; land = wg.GetHeight(x + q.x, z + q.z) > water + 2f && wg.GetBiome(x + q.x, z + q.z) == Heightmap.Biome.DeepNorth; }
                    if (land) { best = new Vector3(x, water + 2f, z); found = true; }
                }
            if (!found) { R("ICE no Deep North shore found"); yield break; }
            R($"ICE travelling to {best} (ground {wg.GetHeight(best.x, best.z):0.0}, water {water})");
            player.TeleportTo(best + Vector3.up * 20f, Quaternion.identity, true);
            float t0 = Time.time;
            while ((player.IsTeleporting() || Time.time - t0 < 5f) && Time.time - t0 < 90f) yield return null;
            yield return new WaitForSeconds(15f);
            var pos = player.transform.position;
            R($"ICE arrived at {pos} after {Time.time - t0:0} s, biome {WorldGenerator.instance.GetBiome(pos)}");

            // what is solid above the sea around here?
            var iceType = Type.GetType("WildFauna.IceSpawner, WildFauna");
            var onIce = iceType?.GetMethod("OnIce", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            R("ICE checker found: " + (onIce != null));
            int sea = 0, ice = 0; Vector3 iceAt = Vector3.zero; var names = new Dictionary<string, int>();
            int mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            for (float dx = -90f; dx <= 90f; dx += 6f)
                for (float dz = -90f; dz <= 90f; dz += 6f)
                {
                    var p = pos + new Vector3(dx, 0f, dz);
                    if (!ZoneSystem.instance.GetGroundHeight(p, out float gh) || gh >= water - 0.2f) continue;
                    sea++;
                    p.y = gh;
                    if (Physics.Raycast(new Vector3(p.x, water + 30f, p.z), Vector3.down, out var hit, 31f, mask) && hit.collider.GetComponent<Heightmap>() == null)
                    {
                        string nm = Utils.GetPrefabName(hit.collider.transform.root.gameObject) + "/" + LayerMask.LayerToName(hit.collider.gameObject.layer) + (hit.collider.attachedRigidbody ? "/rigid" : "");
                        names[nm] = names.TryGetValue(nm, out int c) ? c + 1 : 1;
                    }
                    var args = new object[] { p, 0f };
                    if (onIce != null && (bool)onIce.Invoke(null, args))
                    {
                        ice++;
                        var q = new Vector3(p.x, (float)args[1], p.z);
                        if (iceAt == Vector3.zero || Vector3.Distance(q, pos) < Vector3.Distance(iceAt, pos)) iceAt = q;
                    }
                }
            R($"ICE sea points {sea}, of them with ice to stand on {ice}; above the sea: {string.Join(", ", names.Select(k => k.Key + " x" + k.Value))}");

            // the game's own spawn point check for the polar bear entries
            var ss = UnityEngine.Object.FindObjectsByType<SpawnSystem>(FindObjectsSortMode.None).OrderBy(x2 => Vector3.Distance(x2.transform.position, pos)).FirstOrDefault();
            var good = typeof(SpawnSystem).GetMethod("IsSpawnPointGood", BindingFlags.Instance | BindingFlags.NonPublic);
            if (ss != null && good != null)
                foreach (var list in ss.m_spawnLists)
                    foreach (var d in list.m_spawners)
                    {
                        if (d.m_prefab == null || !d.m_prefab.name.StartsWith("WF_PolarBear")) continue;
                        int ok = 0, onWater = 0, tried = 0; float lowest = float.MaxValue;
                        for (int k = 0; k < 400; k++)
                        {
                            var p = pos + Quaternion.Euler(0f, k * 37f, 0f) * Vector3.forward * (42f + (k % 9) * 6f);
                            var args = new object[] { d, p };
                            tried++;
                            if ((bool)good.Invoke(ss, args)) { ok++; var q = (Vector3)args[1]; lowest = Mathf.Min(lowest, q.y); if (q.y < water - 0.2f) onWater++; }
                        }
                        R($"ICE spawner {d.m_name}: {ok} of {tried} points good, lowest {(ok > 0 ? lowest.ToString("0.00") : "-")} (water {water}), under water {onWater}");
                    }

            // a bear on the ice
            if (iceAt != Vector3.zero)
            {
                var bear = Instantiate(ZNetScene.instance.GetPrefab("WF_PolarBear_M"), iceAt + Vector3.up * 0.5f, Quaternion.identity);
                yield return new WaitForSeconds(8f);
                if (bear != null)
                {
                    var ch = bear.GetComponent<Character>();
                    R($"ICE bear set on ice at {iceAt.y:0.00}: after 8 s at y {bear.transform.position.y:0.00}, swimming {ch.IsSwimming()}, on ground {ch.IsOnGround()}, moved {Vector3.Distance(bear.transform.position, iceAt):0.0} m");
                    var c = Camera.main; GameCamera.instance.enabled = false;
                    c.transform.position = bear.transform.position + new Vector3(6f, 3f, -6f); c.transform.LookAt(bear.transform.position + Vector3.up);
                    yield return Shot("ice_bear");
                    GameCamera.instance.enabled = true;
                }
            }
            else R("ICE no ice point to set a bear on");
        }

        // ------------------------------------------------------------------ on a dedicated server

        private static string SpawnDump()
        {
            var t = Type.GetType("WildFauna.SpawnTuning, WildFauna");
            return t?.GetMethod("Dump", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(null, null) as string ?? "(no SpawnTuning)";
        }

        /// <summary>WildFauna animals (by prefab), tamed ones and WildFauna pieces around a point.</summary>
        private static SortedDictionary<string, int> NetCensus(Vector3 pos, float r)
        {
            var d = new SortedDictionary<string, int>();
            void Add(string k) { d[k] = d.TryGetValue(k, out int c) ? c + 1 : 1; }
            foreach (var ch in Character.GetAllCharacters())
            {
                if (ch == null || ch.IsDead() || ch.IsPlayer() || Vector3.Distance(ch.transform.position, pos) > r) continue;
                string n = Utils.GetPrefabName(ch.gameObject);
                if (!n.StartsWith("WF_")) continue;
                Add(n); Add("#animals");
                if (ch.IsTamed()) Add("#tamed");
            }
            foreach (var pc in UnityEngine.Object.FindObjectsByType<Piece>(FindObjectsSortMode.None))
                if (pc != null && pc.name.StartsWith("piece_wf_") && Vector3.Distance(pc.transform.position, pos) < r) Add("#pieces");
            return d;
        }

        private static string Show(SortedDictionary<string, int> d) => string.Join(" ", d.Select(k => k.Key + "=" + k.Value));

        private void NetHeader()
        {
            var zn = ZNet.instance;
            R($"NET this client is server: {zn.IsServer()}, players on the server: {zn.GetNrOfPlayers()}, connected peers: {zn.GetConnectedPeers().Count}");
            R($"NET settings as they are now: spawning={Get("1 - Spawning", "Enabled")} multiplier={Get("1 - Spawning", "SpawnChanceMultiplier")} " +
              $"love={Get("2 - Breeding", "LovePoints")} pregnancy={Get("2 - Breeding", "PregnancyMinutes")} grow={Get("2 - Breeding", "GrowUpMinutes")} " +
              $"(server file: spawning=False multiplier=0.37 love=1 pregnancy=0.5 grow=1.5; own file: True, 1, 3, 8, 30)");
            R("NET spawn entries: " + SpawnDump());
        }

        /// <summary>First visit: the behaviour test (trough, feeding, breeding, families) as a client of a dedicated server.</summary>
        private IEnumerator NetJoin(Vector3 origin)
        {
            NetHeader();
            yield return Behaviour(origin);
            int own = 0, all = 0;
            foreach (var ch in Character.GetAllCharacters())
            {
                if (ch == null || !Utils.GetPrefabName(ch.gameObject).StartsWith("WF_")) continue;
                var nv = ch.GetComponent<ZNetView>(); if (nv == null || !nv.IsValid()) continue;
                all++; if (nv.IsOwner()) own++;
            }
            R($"NET animals owned by this client: {own} of {all}");
            var c = NetCensus(origin, 300f);
            R("NET state at the end: " + Show(c));
            File.WriteAllText(_state, $"{origin.x.ToString(System.Globalization.CultureInfo.InvariantCulture)};{origin.y.ToString(System.Globalization.CultureInfo.InvariantCulture)};{origin.z.ToString(System.Globalization.CultureInfo.InvariantCulture)}\n" + Show(c));
            yield return new WaitForSeconds(12f);       // let the last changes reach the server
        }

        /// <summary>Second visit, after the server was saved, stopped and started again: is everything still there?</summary>
        private IEnumerator NetRejoin(Vector3 origin)
        {
            NetHeader();
            if (!File.Exists(_state)) { R("NET no state of a first visit"); yield break; }
            var lines = File.ReadAllLines(_state);
            var xyz = lines[0].Split(';').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var at = new Vector3(xyz[0], xyz[1], xyz[2]);
            var before = lines[1].Split(' ').Where(v => v.Contains("=")).ToDictionary(v => v.Split('=')[0], v => int.Parse(v.Split('=')[1]));
            var player = Player.m_localPlayer;
            player.SetGhostMode(true);
            if (Vector3.Distance(player.transform.position, at) > 30f)
            {
                player.TeleportTo(at + Vector3.up, Quaternion.identity, true);
                float t0 = Time.time;
                while ((player.IsTeleporting() || Time.time - t0 < 5f) && Time.time - t0 < 90f) yield return null;
            }
            yield return new WaitForSeconds(25f);
            var now = NetCensus(at, 300f);
            R("NET before the restart: " + lines[1]);
            R("NET after the restart:  " + Show(now));
            int V(IDictionary<string, int> d, string k) => d.TryGetValue(k, out int v) ? v : 0;
            // (young may have grown up and females given birth while the server ran: totals may only grow)
            bool ok = V(now, "#animals") >= V(before, "#animals") && V(now, "#tamed") >= V(before, "#tamed") && V(now, "#pieces") == V(before, "#pieces");
            R($"NET {(ok ? "ok  " : "FAIL")} persistence: animals {V(before, "#animals")} -> {V(now, "#animals")}, tamed {V(before, "#tamed")} -> {V(now, "#tamed")}, pieces {V(before, "#pieces")} -> {V(now, "#pieces")}");
            // the animals live on: sex, hunger and so on come from the saved data
            foreach (var ch in Character.GetAllCharacters().Where(c2 => c2 != null && Utils.GetPrefabName(c2.gameObject).StartsWith("WF_")).Take(6))
                R("NET   " + Utils.GetPrefabName(ch.gameObject) + ": " + Hover(ch.gameObject));
            yield return new WaitForSeconds(3f);
        }

        // ------------------------------------------------------------------ how full does the world get?

        private static string Census(Vector3 pos, float r, out int wf, out int vanilla)
        {
            var a = new SortedDictionary<string, int>(); var b = new SortedDictionary<string, int>();
            wf = 0; vanilla = 0;
            foreach (var ch in Character.GetAllCharacters())
            {
                if (ch == null || ch.IsDead() || ch.IsPlayer() || Vector3.Distance(ch.transform.position, pos) > r) continue;
                string n = Utils.GetPrefabName(ch.gameObject);
                if (n.StartsWith("WF_"))
                {
                    string sp = n.Substring(3); int u = sp.LastIndexOf('_'); if (u > 0) sp = sp.Substring(0, u);
                    a[sp] = a.TryGetValue(sp, out int c) ? c + 1 : 1; wf++;
                }
                else { b[n] = b.TryGetValue(n, out int c) ? c + 1 : 1; vanilla++; }
            }
            return $"WildFauna {wf} ({string.Join(", ", a.Select(k => k.Key + " " + k.Value))}) | vanilla {vanilla} ({string.Join(", ", b.Select(k => k.Key + " " + k.Value))})";
        }

        /// <summary>
        /// Natural spawning, one spot per biome: what is there on arrival, after walking through seven more zones, and
        /// after staying three days in one place (the days are played fast: the clock is pushed on in steps of ten
        /// seconds and the game's own spawn check runs after every step).
        /// </summary>
        private IEnumerator Soak()
        {
            var player = Player.m_localPlayer;
            player.SetGhostMode(true);
            EnvMan.instance.m_debugTimeOfDay = false; EnvMan.instance.m_debugEnv = "";       // real day and night
            var wg = WorldGenerator.instance; float water = ZoneSystem.instance.m_waterLevel;
            var update = typeof(SpawnSystem).GetMethod("UpdateSpawning", BindingFlags.Instance | BindingFlags.NonPublic);
            R("SOAK spawn entries (chance/max): " + SpawnDump());
            var ss0 = UnityEngine.Object.FindFirstObjectByType<SpawnSystem>();
            if (ss0 != null)
                foreach (var list in ss0.m_spawnLists)
                    foreach (var d in list.m_spawners)
                        if (d.m_prefab != null && d.m_enabled && d.m_biome != Heightmap.Biome.None && !d.m_prefab.name.StartsWith("WF_") && d.m_prefab.GetComponent<Character>() != null)
                            R($"SOAK vanilla entry {d.m_prefab.name}: biome={d.m_biome} chance={d.m_spawnChance} max={d.m_maxSpawned} interval={d.m_spawnInterval} group={d.m_groupSizeMin}-{d.m_groupSizeMax} key={d.m_requiredGlobalKey}");
                        else if (d.m_prefab != null && d.m_prefab.name.StartsWith("WF_"))
                            R($"SOAK entry {d.m_name}: enabled={d.m_enabled} biome={d.m_biome} chance={d.m_spawnChance} max={d.m_maxSpawned} interval={d.m_spawnInterval}");

            var biomes = new[] { Heightmap.Biome.Meadows, Heightmap.Biome.BlackForest, Heightmap.Biome.Swamp, Heightmap.Biome.Mountain, Heightmap.Biome.Plains, Heightmap.Biome.DeepNorth };
            var only = string.IsNullOrEmpty(_only) ? null : new HashSet<string>(_only.Split(','), StringComparer.OrdinalIgnoreCase);
            foreach (var biome in biomes)
            {
                if (only != null && !only.Contains(biome.ToString())) continue;
                // a stretch of eight zones (64 m each) of this biome, all of it land
                Vector3 start = Vector3.zero; bool found = false;
                for (float r = 200f; r < 9900f && !found; r += 96f)
                    for (int k = 0; k < 36 && !found; k++)
                    {
                        var c = Quaternion.Euler(0f, k * 10f + r * 0.37f, 0f) * Vector3.forward * r;
                        bool good = true;
                        for (int i = 0; i < 8 && good; i++)
                        {
                            float x = c.x + i * 64f, z = c.z;
                            if (new Vector2(x, z).magnitude > 10200f) { good = false; break; }
                            float h = wg.GetHeight(x, z);
                            good = wg.GetBiome(x, z) == biome && h > water + (biome == Heightmap.Biome.Swamp ? -30f : 1.5f) && wg.GetBiome(x, z + 80f) == biome && wg.GetBiome(x, z - 80f) == biome && (i > 0 || wg.GetBiome(x - 80f, z) == biome) && (i < 7 || wg.GetBiome(x + 80f, z) == biome);
                        }
                        if (good) { start = c; found = true; }
                    }
                if (!found) { R($"SOAK {biome}: no stretch of land found"); continue; }
                start.y = wg.GetHeight(start.x, start.z) + 2f;
                player.TeleportTo(start + Vector3.up * 10f, Quaternion.identity, true);
                float t0 = Time.time;
                while ((player.IsTeleporting() || Time.time - t0 < 5f) && Time.time - t0 < 90f) yield return null;
                yield return new WaitForSeconds(22f);        // zones are made, and the spawn systems wake up ten seconds later
                var pos = player.transform.position;
                R($"SOAK {biome}: at {pos:0}, day {EnvMan.instance.GetDay()} {(EnvMan.IsDay() ? "day" : "night")}");
                R($"SOAK {biome} on arrival (within 120 m): {Census(pos, 120f, out _, out _)}");

                // walking: seven more zones, a few seconds in each
                var seen = new HashSet<int>();
                int walkWf = 0, walkVan = 0;
                void Tally()
                {
                    foreach (var ch in Character.GetAllCharacters())
                    {
                        if (ch == null || ch.IsPlayer() || !seen.Add(ch.GetInstanceID())) continue;
                        if (Utils.GetPrefabName(ch.gameObject).StartsWith("WF_")) walkWf++; else walkVan++;
                    }
                }
                Tally();
                for (int i = 1; i < 8; i++)
                {
                    var q = Ground(new Vector3(start.x + i * 64f, 0f, start.z)); q.y = Mathf.Max(q.y, water) + 1.5f;
                    player.transform.position = q; Physics.SyncTransforms();
                    yield return new WaitForSeconds(7f);
                    Tally();
                }
                pos = player.transform.position;
                R($"SOAK {biome} walked 450 m, animals met on the way: WildFauna {walkWf}, vanilla {walkVan}; around the last spot (120 m): {Census(pos, 120f, out _, out _)}");

                // staying: three days in fast motion
                int days = int.TryParse(Environment.GetEnvironmentVariable("WF_TEST_DAYS"), out int dd) ? dd : 3;
                for (int day = 1; day <= days; day++)
                {
                    for (int step = 0; step < 180; step++)
                    {
                        ZNet.instance.SetNetTime(ZNet.instance.GetTimeSeconds() + 10.0);
                        var ss = UnityEngine.Object.FindObjectsByType<SpawnSystem>(FindObjectsSortMode.None).OrderBy(x2 => Vector3.Distance(x2.transform.position, player.transform.position)).FirstOrDefault();
                        if (ss != null) update.Invoke(ss, null);
                        yield return null; yield return null;
                    }
                    R($"SOAK {biome} stayed {day} day(s) (within 120 m): {Census(player.transform.position, 120f, out _, out _)}");
                }
                R($"SOAK {biome} everything loaded at the end: {Census(player.transform.position, 1000f, out _, out _)}");
                // clear the place for the next biome (same animals must not be counted twice)
                foreach (var ch in Character.GetAllCharacters().ToList())
                    if (ch != null && !ch.IsPlayer()) ZNetScene.instance.Destroy(ch.gameObject);
                yield return new WaitForSeconds(1f);
            }
        }

        // ------------------------------------------------------------------ frame times

        /// <summary>Frame time with nothing, with vanilla animals and with as many WildFauna animals in view.</summary>
        private IEnumerator Perf(Vector3 origin)
        {
            var player = Player.m_localPlayer;
            player.SetGhostMode(true);
            player.transform.position = Ground(origin + player.transform.forward * 40f) + Vector3.up; Physics.SyncTransforms();
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            var cam = Camera.main; GameCamera.instance.enabled = false;
            var fwd = player.transform.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd);
            var centre = Ground(origin + fwd * 45f);       // (clear of the standing stones of the start temple)
            R($"PERF {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {Screen.width}x{Screen.height}, quality level {QualitySettings.GetQualityLevel()} ({QualitySettings.names[QualitySettings.GetQualityLevel()]}), shadows {QualitySettings.shadows}");
            var spawned = new List<GameObject>();
            void Clear()
            {
                foreach (var go in spawned) if (go != null) ZNetScene.instance.Destroy(go);
                spawned.Clear();
                foreach (var ch in Character.GetAllCharacters().ToList())
                    if (ch != null && !ch.IsPlayer()) ZNetScene.instance.Destroy(ch.gameObject);
            }
            void Grid(IList<string> names, int n)
            {
                int cols = 13;
                for (int i = 0; i < n; i++)
                {
                    var pf = ZNetScene.instance.GetPrefab(names[i % names.Count]);
                    if (pf == null) { R("PERF missing " + names[i % names.Count]); continue; }
                    var p = Ground(centre + right * ((i % cols) - (cols - 1) * 0.5f) * 2.6f + fwd * (i / cols) * 3.2f) + Vector3.up * 0.1f;
                    var go = Instantiate(pf, p, Quaternion.LookRotation(-fwd + right * 0.4f));
                    spawned.Add(go);
                }
            }
            IEnumerator Measure(string what, int n)
            {
                yield return new WaitForSeconds(2f);
                foreach (var go in spawned) if (go != null) Freeze(go);
                yield return new WaitForSeconds(3f);
                long tris = 0; int rends = 0;
                foreach (var go in spawned)
                {
                    if (go == null) continue;
                    foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (r.enabled && r.sharedMesh != null) { rends++; for (int sm = 0; sm < r.sharedMesh.subMeshCount; sm++) tris += r.sharedMesh.GetIndexCount(sm) / 3; } }
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) { var mr = mf.GetComponent<MeshRenderer>(); if (mr != null && mr.enabled && mf.sharedMesh != null) { rends++; for (int sm = 0; sm < mf.sharedMesh.subMeshCount; sm++) tris += mf.sharedMesh.GetIndexCount(sm) / 3; } }
                }
                var times = new List<float>();
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 8f) { times.Add(Time.unscaledDeltaTime * 1000f); yield return null; }
                times.Sort();
                float avg = times.Average(), p99 = times[Mathf.Min(times.Count - 1, (int)(times.Count * 0.99f))];
                _perf[what] = avg;
                R($"PERF {what}: {avg:0.00} ms per frame ({1000f / avg:0} fps), 99th percentile {p99:0.00} ms, {n} animals, {rends} renderers, {tris} triangles (all detail levels)");
                yield return Shot("perf_" + what.Replace(' ', '_'));
            }

            var vanilla = new[] { "Deer", "Boar", "Wolf" };
            var wf = ZNetScene.instance.m_prefabs.Where(pf => pf != null && pf.name.StartsWith("WF_") && pf.GetComponent<Character>() != null).Select(pf => pf.name).ToList();
            R($"PERF {wf.Count} WildFauna creature prefabs");
            for (int round = 0; round < 2; round++)       // twice: the first round also warms everything up
            {
                foreach (var (what, names, n) in new (string, IList<string>, int)[] { ("empty", vanilla, 0), ("vanilla 39", vanilla, 39), ("wildfauna 39", wf, 39), ("vanilla 78", vanilla, 78), ("wildfauna 78", wf, 78) })
                {
                    Clear();
                    yield return new WaitForSeconds(1f);
                    cam.transform.position = Ground(centre - fwd * 7f) + Vector3.up * 4.5f; cam.transform.LookAt(centre + fwd * 5f + Vector3.up * 0.5f);
                    Grid(names, n);
                    yield return Measure(what + (round == 0 ? " (warm-up)" : ""), n);
                }
            }
            float e = _perf["empty"];
            R($"PERF per animal: vanilla {(_perf["vanilla 78"] - e) / 78f:0.000} ms, WildFauna {(_perf["wildfauna 78"] - e) / 78f:0.000} ms");
            Clear();
            GameCamera.instance.enabled = true;
        }
        private readonly Dictionary<string, float> _perf = new Dictionary<string, float>();

        // ------------------------------------------------------------------ temperament

        /// <summary>How the fighting species meet the player: far away, close by, after being hurt, with young.</summary>
        private IEnumerator TemperTest(Vector3 origin)
        {
            var player = Player.m_localPlayer;
            var tf = typeof(MonsterAI).GetField("m_targetCreature", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            string Target(GameObject go)
            {
                if (go == null) return "gone";
                var ai = go.GetComponent<MonsterAI>(); var t = ai != null ? tf.GetValue(ai) as Character : null;
                return t == null ? "none" : t.IsPlayer() ? "PLAYER" : t.name;
            }
            float Dist(GameObject go) => go == null ? -1f : Vector3.Distance(go.transform.position, player.transform.position);
            var fwd = player.transform.forward; fwd.y = 0f; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd);
            var spawned = new List<GameObject>();
            GameObject Spawn(string name, float dist, float side)
            {
                var pf = ZNetScene.instance.GetPrefab(name);
                if (pf == null) { R("missing prefab " + name); return null; }
                var pos = Ground(player.transform.position + fwd * dist + right * side) + Vector3.up * 0.2f;
                var go = Instantiate(pf, pos, Quaternion.LookRotation(-fwd));
                spawned.Add(go);
                return go;
            }
            void Put(GameObject go, float dist, float side)
            {
                if (go == null) return;
                go.transform.position = Ground(player.transform.position + fwd * dist + right * side) + Vector3.up * 0.2f;
                go.transform.rotation = Quaternion.LookRotation(-fwd);
                var rb = go.GetComponent<Rigidbody>(); if (rb != null) { rb.position = go.transform.position; rb.velocity = Vector3.zero; }
                Physics.SyncTransforms();
            }
            void Clear()
            {
                foreach (var go in spawned) if (go != null) ZNetScene.instance.Destroy(go);
                spawned.Clear();
                // wildlife of the spot must not disturb the next case
                foreach (var ch in Character.GetAllCharacters().ToList())
                    if (ch != null && !ch.IsPlayer() && Vector3.Distance(ch.transform.position, player.transform.position) < 70f) ZNetScene.instance.Destroy(ch.gameObject);
            }
            void Hurt(GameObject go)
            {
                var hit = new HitData(); hit.m_damage.m_blunt = 2f; hit.m_point = go.transform.position; hit.SetAttacker(player);
                go.GetComponent<Character>().Damage(hit);
            }
            int fails = 0;
            void Check(string what, string got, string want) { bool ok = got == want; if (!ok) fails++; R($"TEMPER {(ok ? "ok  " : "FAIL")} {what}: target {got} (expected {want})"); }

            Clear();
            yield return new WaitForSeconds(1f);

            // 1. kept at a distance / too close / gone again
            var cases = new[]
            {
                new { id = "WF_BrownBear_M", far = 20f, near = 4.5f, calmFar = true },
                new { id = "WF_WildBoar_M", far = 16f, near = 3.5f, calmFar = true },
                new { id = "WF_Badger_M", far = 9f, near = 2.2f, calmFar = true },
                new { id = "WF_TimberWolf_M", far = 18f, near = 3.2f, calmFar = true },
                new { id = "WF_PolarBear_M", far = 28f, near = 5f, calmFar = false },
            };
            foreach (var cs in cases)
            {
                var go = Spawn(cs.id, cs.far, 0f);
                if (go == null) continue;
                yield return new WaitForSeconds(7f);
                Check($"{cs.id} alone at {Dist(go):0} m", Target(go), cs.calmFar ? "none" : "PLAYER");
                Clear();
                yield return new WaitForSeconds(0.5f);
                go = Spawn(cs.id, cs.near, 0f);           // a fresh animal right in front of the player
                yield return new WaitForSeconds(4f);
                Check($"{cs.id} at {Dist(go):0.0} m (put at {cs.near})", Target(go), "PLAYER");
                if (cs.calmFar)
                {
                    foreach (var ai in go.GetComponents<BaseAI>()) ai.enabled = false;      // must not walk back to the player
                    Put(go, 75f, 0f);
                    yield return new WaitForSeconds(1f);
                    foreach (var ai in go.GetComponents<BaseAI>()) ai.enabled = true;
                    yield return new WaitForSeconds(13f);
                    Check($"{cs.id} left alone at {Dist(go):0} m", Target(go), "none");
                }
                Clear();
                yield return new WaitForSeconds(1f);
            }

            // 2. hurt from afar
            {
                var go = Spawn("WF_BrownBear_M", 20f, 0f);
                yield return new WaitForSeconds(5f);
                Check("brown bear before the hit", Target(go), "none");
                Hurt(go);
                yield return new WaitForSeconds(3f);
                Check("brown bear after being hit", Target(go), "PLAYER");
                Clear();
                yield return new WaitForSeconds(1f);
            }
            // 3. a mother keeps a wider distance, and defends her young
            {
                var sow = Spawn("WF_BrownBear_F", 13f, 0f); Spawn("WF_BrownBear_Young", 14f, 1.5f);
                yield return new WaitForSeconds(7f);
                Check($"she-bear with cub at {Dist(sow):0} m", Target(sow), "PLAYER");
                Clear();
                yield return new WaitForSeconds(1f);
                var boar = Spawn("WF_WildBoar_F", 19f, 0f); var piglet = Spawn("WF_WildBoar_Young", 20f, 2f);
                yield return new WaitForSeconds(6f);
                Check($"sow with piglet at {Dist(boar):0} m", Target(boar), "none");
                if (piglet != null) Hurt(piglet);
                yield return new WaitForSeconds(3f);
                Check("sow after her piglet was hit", Target(boar), "PLAYER");
                Clear();
                yield return new WaitForSeconds(1f);
            }
            // 4. wolves: two are a pack
            {
                var w1 = Spawn("WF_TimberWolf_M", 18f, -2f); Spawn("WF_TimberWolf_F", 18f, 2f);
                yield return new WaitForSeconds(8f);
                Check($"wolf in a pack of two at {Dist(w1):0} m", Target(w1), "PLAYER");
                Clear();
            }
            R($"TEMPER result: {fails} failed");
        }

        // ------------------------------------------------------------------ photo series

        private static readonly string[][] GalleryIds =
        {
            new[] { "Rabbit", "Kaninchen" }, new[] { "Squirrel", "Eichhoernchen" }, new[] { "Beaver", "Biber" }, new[] { "Badger", "Dachs" },
            new[] { "Fox", "Rotfuchs" }, new[] { "ArcticFox", "Polarfuchs" }, new[] { "Deer", "Reh" }, new[] { "WildBoar", "Wildschwein" },
            new[] { "TimberWolf", "Timberwolf" }, new[] { "RedDeer", "Rothirsch" }, new[] { "Reindeer", "Rentier" },
            new[] { "BrownBear", "Braunbaer" }, new[] { "PolarBear", "Eisbaer" },
        };

        /// <summary>Points that describe what is visible of the objects: skeleton joints, static renderers, the spot they stand on.</summary>
        private static List<Vector3> Pts(IEnumerable<GameObject> gos)
        {
            var l = new List<Vector3>();
            foreach (var go in gos)
            {
                if (go == null) continue;
                l.Add(go.transform.position);
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled || smr.sharedMesh == null) continue;
                    var bones = smr.bones.Where(b => b != null).Select(b => b.position).ToList();
                    if (bones.Count == 0) continue;
                    // the posed surface; whether the bake carries the scale differs, the skeleton tells which reading is right
                    var mesh = new Mesh(); smr.BakeMesh(mesh, true);
                    var vs = mesh.vertices; Destroy(mesh);
                    var m1 = smr.transform.localToWorldMatrix; var m2 = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    var bb = new Bounds(bones[0], Vector3.zero); foreach (var q in bones) bb.Encapsulate(q);
                    List<Vector3> bestPts = null; float bestErr = float.MaxValue;
                    foreach (var mt in new[] { m1, m2 })
                    {
                        var ps = new List<Vector3>(); var vb = new Bounds(mt.MultiplyPoint3x4(vs[0]), Vector3.zero);
                        for (int i = 0; i < vs.Length; i += 5) { var q = mt.MultiplyPoint3x4(vs[i]); ps.Add(q); vb.Encapsulate(q); }
                        float err = Mathf.Abs(Mathf.Log(Mathf.Max(vb.size.magnitude, 1e-3f) / Mathf.Max(bb.size.magnitude * 1.15f, 1e-3f))) + (vb.center - bb.center).magnitude / Mathf.Max(bb.size.magnitude, 1e-3f);
                        if (err < bestErr) { bestErr = err; bestPts = ps; }
                    }
                    l.AddRange(bestPts);
                }
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!mr.enabled || !(mr.name.StartsWith("Antlers") || mr.name.StartsWith("WF_"))) continue;
                    var bb = mr.bounds;
                    for (int i = 0; i < 8; i++) l.Add(bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                }
            }
            return l;
        }

        /// <summary>Camera on the side <paramref name="d"/> of the points, as close as the frame allows.</summary>
        private static void Aim(Camera c, List<Vector3> pts, Vector3 d, float margin, float pad)
        {
            d.Normalize();
            var r = Vector3.Cross(Vector3.up, d).normalized; var u = Vector3.Cross(d, r);
            float r0 = float.MaxValue, r1 = float.MinValue, u0 = float.MaxValue, u1 = float.MinValue, d1 = float.MinValue;
            foreach (var q in pts)
            {
                float a = Vector3.Dot(q, r), b = Vector3.Dot(q, u), e = Vector3.Dot(q, d);
                r0 = Mathf.Min(r0, a); r1 = Mathf.Max(r1, a); u0 = Mathf.Min(u0, b); u1 = Mathf.Max(u1, b); d1 = Mathf.Max(d1, e);
            }
            float tanV = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * c.aspect;
            float hw = (r1 - r0) * 0.5f + pad, hh = (u1 - u0) * 0.5f + pad;
            float dist = Mathf.Max(Mathf.Max(hw / tanH, hh / tanV) * margin, 0.8f);
            var centre = r * ((r0 + r1) * 0.5f) + u * ((u0 + u1) * 0.5f) + d * d1;
            var pos = centre + d * dist;
            if (ZoneSystem.instance.GetSolidHeight(pos, out float gh) && pos.y < gh + 0.25f) pos.y = gh + 0.25f;
            c.transform.position = pos;
            c.transform.LookAt(centre - d * ((d1 - pts.Min(q => Vector3.Dot(q, d))) * 0.5f));
        }

        private void Grass(bool on)
        {
            var cs = ClutterSystem.instance;
            if (cs == null) return;
            const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            cs.enabled = on;
            if (!on) typeof(ClutterSystem).GetMethod("ClearAll", bf)?.Invoke(cs, null);
            else typeof(ClutterSystem).GetField("m_forceRebuild", bf)?.SetValue(cs, true);
        }

        private float _hLo, _hHi, _hMed;
        private Quaternion _face = Quaternion.identity; private bool _turned;

        /// <summary>Waits for a moment in the idle animation with the head up (grazing and sniffing animals).</summary>
        private IEnumerator HeadUp(GameObject go, float watch, float maxWait, float from = 0.85f, float to = 1.01f)
        {
            var head = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
            if (head == null) yield break;
            float t = 0f;
            var seen = new List<float>();
            while (t < watch) { float h = head.position.y - go.transform.position.y; _hLo = Mathf.Min(_hLo, h); _hHi = Mathf.Max(_hHi, h); seen.Add(h); t += Time.deltaTime; yield return null; }
            if (seen.Count > 0) { seen.Sort(); _hMed = seen[seen.Count / 2]; }
            t = 0f;
            while (t < maxWait)
            {
                float h = head.position.y - go.transform.position.y; _hLo = Mathf.Min(_hLo, h); _hHi = Mathf.Max(_hHi, h);
                float f = _hHi - _hLo < 0.04f ? from : (h - _hLo) / (_hHi - _hLo);
                if (Quaternion.Angle(go.transform.rotation, _face) > 3f) { if (!_turned) { _turned = true; R($"  {go.name} had turned by {Quaternion.Angle(go.transform.rotation, _face):0}°"); } go.transform.rotation = _face; }
                var hv = head.position - go.transform.position; hv.y = 0f;
                bool ahead = hv.magnitude < 0.05f || Vector3.Angle(hv, go.transform.forward) < 28f;
                if (from < -0.5f) { if (ahead && (_hHi - _hLo < 0.04f || Mathf.Abs(h - _hMed) <= 0.15f * (_hHi - _hLo))) yield break; }
                else if (f >= from && f <= to && ahead) yield break;
                t += Time.deltaTime; yield return null;
            }
            R($"  pose wait ran out for {go.name}");
        }

        /// <summary>Photo series in the meadow: every species (male whole, head, side, family) and all males together.</summary>
        private IEnumerator Gallery(Vector3 origin)
        {
            var player = Player.m_localPlayer;
            player.SetGhostMode(true);
            foreach (var rr in player.GetComponentsInChildren<Renderer>()) rr.enabled = false;
            var cam = GameCamera.instance; cam.enabled = false;
            var c = Camera.main; float fov0 = c.fieldOfView; c.fieldOfView = 34f;

            // sharp pictures: no depth of field (its focus follows the player's camera), no colour fringes
            void Sharp()
            {
                try
                {
                    const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                    var ce = c.GetComponent<CameraEffects>() ?? UnityEngine.Object.FindFirstObjectByType<CameraEffects>();
                    if (ce == null) return;
                    if (typeof(CameraEffects).GetField("m_dof", bf)?.GetValue(ce) is Behaviour dof) dof.enabled = false;
                    typeof(CameraEffects).GetField("m_dofAutoFocus", bf)?.SetValue(ce, false);
                }
                catch (Exception e) { R("sharp: " + e.Message); }
            }
            try
            {
                const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                var ce = c.GetComponent<CameraEffects>() ?? UnityEngine.Object.FindFirstObjectByType<CameraEffects>();
                R("camera effects " + (ce != null));
                foreach (var mn in new[] { "SetDof", "SetCA", "SetMotionBlur" }) typeof(CameraEffects).GetMethod(mn, bf)?.Invoke(ce, new object[] { false });
            }
            catch (Exception e) { R("effects: " + e.Message); }
            Sharp();
            c.nearClipPlane = Mathf.Min(c.nearClipPlane, 0.1f);
            try { typeof(ClutterSystem).GetField("m_amountScale", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ClutterSystem.instance, 0.35f); } catch (Exception e) { R("grass amount: " + e.Message); }

            // the most level dry spot nearby
            Vector3 spot = origin; float best = float.MaxValue;
            for (int ring = 0; ring < 2; ring++)
                for (int k = 0; k < 12; k++)
                {
                    var p0 = origin + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * (38f + ring * 18f);
                    float lo = float.MaxValue, hi = float.MinValue; bool ok = true;
                    for (int j = 0; j < 25 && ok; j++)
                    {
                        var q = p0 + (j == 0 ? Vector3.zero : Quaternion.Euler(0f, j * 45f, 0f) * Vector3.forward * (j <= 8 ? 6f : j <= 16 ? 12f : 18f));
                        if (!ZoneSystem.instance.GetGroundHeight(q, out float h)) { ok = false; break; }
                        lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                    }
                    if (!ok || lo < ZoneSystem.instance.m_waterLevel + 1.5f) continue;
                    if (hi - lo < best) { best = hi - lo; spot = p0; }
                }
            if (ZoneSystem.instance.GetGroundHeight(spot, out float sy)) spot.y = sy;
            R($"--- gallery at {spot}, height spread {best:0.00}, biome {WorldGenerator.instance.GetBiome(spot)}");
            player.transform.position = spot + Vector3.up * 0.5f; Physics.SyncTransforms();

            // nothing in the way: trees, bushes, rocks and wildlife around the spot go
            int gone = 0;
            foreach (var v in UnityEngine.Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (v == null || v.GetComponent<Player>() != null || v.name.StartsWith("_") || v.GetComponent<LocationProxy>() != null) continue;
                var dd = v.transform.position - spot; dd.y = 0f;
                if (dd.magnitude < 34f) { ZNetScene.instance.Destroy(v.gameObject); gone++; }
            }
            R($"cleared {gone} objects");

            // a level lawn to stand on (frozen animals do not follow the slope), running out softly into the terrain
            var comps = new List<TerrainComp>();
            try
            {
                var hms = new List<Heightmap>(); Heightmap.FindHeightmap(spot, 36f, hms);
                // every zone once: the distant terrain shares the compiler of the zone under it, and an operation
                // applied twice overshoots (the old relief comes back upside down)
                foreach (var hm in hms)
                {
                    if (hm.IsDistantLod) continue;
                    var tc = hm.GetAndCreateTerrainCompiler();
                    if (tc != null && !comps.Contains(tc)) comps.Add(tc);
                }
                R($"heightmaps {hms.Count}, of them distant {hms.Count(h => h.IsDistantLod)}, compilers {comps.Count}");
            }
            catch (Exception e) { R("terrain compilers: " + e.Message); }
            yield return new WaitForSeconds(1.5f);
            {
                float top = spot.y;
                for (float dx = -24f; dx <= 24f; dx += 2f)
                    for (float dz = -24f; dz <= 24f; dz += 2f)
                        if (dx * dx + dz * dz <= 24f * 24f && ZoneSystem.instance.GetGroundHeight(spot + new Vector3(dx, 0f, dz), out float h)) top = Mathf.Max(top, h);
                R($"lawn raised from {spot.y:0.00} to {top + 1.2f:0.00}");
                spot.y = top + 1.2f;
                // the distant terrain is drawn as well and is not levelled: keep it out of the picture
                int lod = 0;
                foreach (var hm in UnityEngine.Object.FindObjectsByType<Heightmap>(FindObjectsSortMode.None))
                    if (hm != null && hm.IsDistantLod) { hm.transform.position += Vector3.down * 4f; lod++; }
                R($"lowered {lod} distant heightmaps");
            }
            var doOp = typeof(TerrainComp).GetMethod("DoOperation", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int step = 0; step < 2; step++)
            {
                try
                {
                    var st = step == 0
                        ? new TerrainOp.Settings { m_level = true, m_levelRadius = 22f, m_square = false, m_smooth = false, m_raise = false, m_paintCleared = false }
                        : new TerrainOp.Settings { m_level = false, m_smooth = true, m_smoothRadius = 32f, m_smoothPower = 2f, m_square = false, m_raise = false, m_paintCleared = false };
                    foreach (var tc in comps) doOp.Invoke(tc, new object[] { spot, Vector3.zero, st });
                    R($"terrain step {step} on {comps.Count} heightmaps");
                }
                catch (Exception e) { R("levelling failed: " + e); }
                yield return new WaitForSeconds(1.5f);
            }
            yield return new WaitForSeconds(2.5f);
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (float dx = -12f; dx <= 12f; dx += 0.5f)
                    for (float dz = -12f; dz <= 12f; dz += 0.5f)
                        if (ZoneSystem.instance.GetGroundHeight(spot + new Vector3(dx, 0f, dz), out float h)) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
                R($"lawn heights {lo:0.00}..{hi:0.00} (spot {spot.y:0.00})");
            }

            // sun over the photographer's shoulder, the animals turned three quarters towards it
            Vector3 L = Vector3.forward; float bi = 0f;
            foreach (var li in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (li.type == LightType.Directional && li.isActiveAndEnabled && li.intensity > bi) { bi = li.intensity; L = li.transform.forward; }
            L.y = 0f; L = L.sqrMagnitude < 1e-4f ? Vector3.forward : L.normalized;
            var V = Quaternion.AngleAxis(28f, Vector3.up) * L;                 // the way the camera looks
            var Rt = Vector3.Cross(Vector3.up, V);
            var F = Quaternion.AngleAxis(-52f, Vector3.up) * -V;               // the way the animals look
            var face = Quaternion.LookRotation(F);
            _face = face;
            R($"sun {L}, view {V}");
            spot += Rt * 7f + V * 3f;                                           // the stage: beside the centre of the lawn
            player.transform.position = spot - V * 30f + Vector3.up * 0.5f; Physics.SyncTransforms();   // behind the photographer

            GameObject Put(string name, Vector3 at)
            {
                var pf = ZNetScene.instance.GetPrefab(name);
                if (pf == null) { R("missing prefab " + name); return null; }
                var go = Instantiate(pf, Ground(at), face);
                Freeze(go);
                return go;
            }
            float Size(string name) { var pf = ZNetScene.instance.GetPrefab(name); return pf == null ? 1f : Mathf.Max(0.4f, pf.transform.localScale.x * BaseLen(pf)); }
            int Patches() { var d = typeof(ClutterSystem).GetField("m_patches", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.GetValue(ClutterSystem.instance) as System.Collections.ICollection; return d == null ? -1 : d.Count; }

            var sel = GalleryIds.Where(g => string.IsNullOrEmpty(_only) || _only.Split(',').Contains(g[0])).ToArray();
            bool grass = true; bool first = true;
            R($"grass patches at start {Patches()}");
            foreach (var g in sel)
            {
                string id = g[0]; string tag = (Array.IndexOf(GalleryIds, g) + 1).ToString("00") + "_" + g[1];
                var male = Put("WF_" + id + "_M", spot);
                if (male == null) continue;
                c.transform.position = spot - V * 6f + Vector3.up * 1.5f; c.transform.LookAt(spot);
                yield return new WaitForSeconds(first ? 5f : 1.5f); first = false;
                var pts = Pts(new[] { male });
                float height = pts.Max(q => q.y) - pts.Min(q => q.y), len = Size("WF_" + id + "_M");
                bool wantGrass = height > 0.75f;                               // small animals would drown in it
                if (wantGrass != grass) { Grass(wantGrass); grass = wantGrass; yield return new WaitForSeconds(wantGrass ? 3f : 0.3f); R($"grass {(wantGrass ? "on" : "off")}, patches {Patches()}"); }

                _hLo = float.MaxValue; _hHi = float.MinValue;
                // wolves and foxes howl with the head up, boars stretch the nose to the sky: their usual pose is lower
                float pf = 0.85f, pt = 1.01f;
                if (id == "Fox" || id == "ArcticFox" || id == "TimberWolf") { pf = -1f; pt = 0f; }
                else if (id == "Beaver" || id == "Badger" || id == "WildBoar") { pf = 0.45f; pt = 0.8f; }
                Sharp();
                yield return HeadUp(male, 7f, 14f, pf, pt);
                pts = Pts(new[] { male });
                float up = wantGrass ? 0.24f : 0.16f;                          // over the grass in front
                R($"{id}: height {height:0.00} len {len:0.00} head {_hLo:0.00}..{_hHi:0.00}, {pts.Count} points");
                Aim(c, pts, -V + Vector3.up * up, 1.12f, 0.03f);
                yield return Shot(tag + "_1_ganz", 2);
                var head = male.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head");
                if (head != null)
                {
                    var hd = (Quaternion.AngleAxis(30f, Vector3.up) * F + Vector3.up * 0.14f).normalized;
                    float tanV = Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    yield return HeadUp(male, 0f, 12f, pf, pt);
                    pts = Pts(new[] { male });
                    float size = pts.Max(q => q.y) - pts.Min(q => q.y);
                    float dist = Mathf.Max(0.6f, size * 0.5f / tanV);
                    var hp = head.position + Vector3.up * (0.06f * size) + F * (0.08f * size);
                    var cp = hp + hd * dist;
                    if (ZoneSystem.instance.GetSolidHeight(cp, out float gh) && cp.y < gh + 0.2f) cp.y = gh + 0.2f;
                    c.transform.position = cp;
                    c.transform.LookAt(hp);
                    yield return Shot(tag + "_2_kopf", 2);
                }
                _face = Quaternion.LookRotation(Quaternion.AngleAxis(-90f, Vector3.up) * -V);
                male.transform.rotation = _face;
                yield return new WaitForSeconds(0.3f);
                yield return HeadUp(male, 0f, 12f, pf, pt);
                Aim(c, Pts(new[] { male }), -V + Vector3.up * (wantGrass ? 0.2f : 0.1f), 1.12f, 0.03f);
                yield return Shot(tag + "_3_seite", 2);
                _face = face; male.transform.rotation = face;

                float lf = Size("WF_" + id + "_F"), ly = Size("WF_" + id + "_Young");
                var fem = Put("WF_" + id + "_F", spot + Rt * (len * 0.5f + lf * 0.5f + 0.4f) + V * (0.2f * lf));
                var young = Put("WF_" + id + "_Young", spot + Rt * (len * 0.3f + 0.2f) - V * (Mathf.Max(len, lf) * 0.55f + ly * 0.4f + 0.3f));
                c.transform.position = spot - V * 6f + Vector3.up * 1.5f; c.transform.LookAt(spot);
                yield return new WaitForSeconds(1.5f);
                for (int n = 0; n < 2; n++)
                {
                    yield return HeadUp(male, 0f, 10f, pf, pt);
                    foreach (var go in new[] { fem, young }) if (go != null) go.transform.rotation = face;
                    Aim(c, Pts(new[] { male, fem, young }), -V + Vector3.up * (up + 0.06f), 1.1f, 0.03f);
                    yield return Shot(tag + "_4_familie" + (n == 0 ? "" : "_b"), 2);
                    if (n == 0) yield return new WaitForSeconds(2.5f);
                }
                foreach (var go in new[] { male, fem, young }) if (go != null) ZNetScene.instance.Destroy(go);
                yield return new WaitForSeconds(0.3f);
            }

            if (string.IsNullOrEmpty(_only))
            {
                if (grass) { Grass(false); grass = false; }
                var all = new List<GameObject>();
                var rows = new[] { new[] { "PolarBear", "BrownBear", "Reindeer", "RedDeer", "WildBoar", "TimberWolf" },
                                   new[] { "Deer", "Fox", "ArcticFox", "Badger", "Beaver", "Rabbit", "Squirrel" } };
                for (int ri = 0; ri < 2; ri++)
                {
                    float total = rows[ri].Sum(i2 => Size("WF_" + i2 + "_M") * 0.7f + 0.3f), x = -total * 0.5f;
                    foreach (var i2 in rows[ri])
                    {
                        float w = Size("WF_" + i2 + "_M") * 0.7f + 0.3f;
                        var go = Put("WF_" + i2 + "_M", spot + Rt * (x + w * 0.5f) + V * (ri == 0 ? 1.5f : -1.7f));
                        if (go != null) all.Add(go);
                        x += w;
                    }
                }
                c.transform.position = spot - V * 12f + Vector3.up * 3f; c.transform.LookAt(spot);
                yield return new WaitForSeconds(3f);
                for (int n = 0; n < 5; n++)
                {
                    Sharp();
                    foreach (var go in all) go.transform.rotation = face;
                    yield return null;
                    Aim(c, Pts(all), -V + Vector3.up * 0.3f, 1.04f, 0.15f);
                    yield return Shot("14_Alle_zusammen_" + (n + 1), 2);
                    Aim(c, Pts(all), Quaternion.AngleAxis(24f, Vector3.up) * -V + Vector3.up * 0.25f, 1.04f, 0.15f);
                    yield return Shot("15_Alle_schraeg_" + (n + 1), 2);
                    yield return new WaitForSeconds(2.2f);
                }
                foreach (var go in all) ZNetScene.instance.Destroy(go);
            }
            Grass(true);
            c.fieldOfView = fov0; cam.enabled = true;
        }

        private GameObject _backdrop;

        /// <summary>Neutral grey floor and back wall around the photographed row (no sky glare, readable colours).</summary>
        private void Backdrop(Bounds b)
        {
            if (_backdrop != null) Destroy(_backdrop);
            _backdrop = new GameObject("WF_Backdrop");
            float w = Mathf.Max(6f, b.size.x * 4f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            var src = floor.GetComponent<Renderer>().sharedMaterial;
            // the creature shader is guaranteed to exist (built-in Standard is stripped from the game)
            var mat = new Material(ZNetScene.instance.GetPrefab("Boar").GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.StartsWith("Poly")).sharedMaterial);
            var grey = new Texture2D(4, 4); grey.SetPixels(Enumerable.Repeat(new Color(0.16f, 0.2f, 0.26f), 16).ToArray()); grey.Apply();
            mat.SetTexture("_MainTex", grey);
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            if (mat.HasProperty("_Color")) mat.color = Color.white;
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
            Destroy(floor.GetComponent<Collider>());
            floor.transform.SetParent(_backdrop.transform);
            floor.transform.position = new Vector3(b.center.x, b.min.y - 0.01f, b.center.z);
            floor.transform.localScale = new Vector3(w, 1f, w) * 0.1f;
            floor.GetComponent<Renderer>().sharedMaterial = mat;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(wall.GetComponent<Collider>());
            wall.transform.SetParent(_backdrop.transform);
            wall.transform.position = new Vector3(b.center.x, b.min.y + w * 0.3f, b.max.z + Mathf.Max(1f, b.size.z));
            wall.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            wall.transform.localScale = new Vector3(w, 1f, w) * 0.1f;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static float BaseLen(GameObject prefab)
        {
            var col = prefab.GetComponent<CapsuleCollider>();
            float len = col != null ? Mathf.Max(col.height, col.radius * 2f) : 1.5f;
            return Mathf.Clamp(len * 1.4f, 0.6f, 4f);
        }

        private IEnumerator Shot(string name, int super = 1)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture(super);
            File.WriteAllBytes(Path.Combine(_out, name + ".jpg"), tex.EncodeToJPG(super > 1 ? 93 : 88));
            Destroy(tex);
            R("shot " + name);
        }

        // ------------------------------------------------------------------ behaviour

        private IEnumerator Behaviour(Vector3 origin)
        {
            var bpos = Ground(origin + new Vector3(0f, 0f, -40f));
            R("--- behaviour test at " + bpos);
            // trough with carrots, a stag and a doe next to it
            var trough = Instantiate(ZNetScene.instance.GetPrefab("piece_wf_trough"), bpos, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            trough.GetComponent<Container>().GetInventory().AddItem(ObjectDB.instance.GetItemPrefab("Carrot"), 20);
            var stag = Instantiate(ZNetScene.instance.GetPrefab("WF_Deer_M"), Ground(bpos + new Vector3(3f, 0, 0)) + Vector3.up * 0.2f, Quaternion.identity);
            var doe = Instantiate(ZNetScene.instance.GetPrefab("WF_Deer_F"), Ground(bpos + new Vector3(-3f, 0, 0)) + Vector3.up * 0.2f, Quaternion.identity);
            // a tamed wolf pair without trough food but fed from the ground
            var wolfM = Instantiate(ZNetScene.instance.GetPrefab("WF_TimberWolf_M"), Ground(bpos + new Vector3(0, 0, 70f)) + Vector3.up * 0.2f, Quaternion.identity);
            var wolfF = Instantiate(ZNetScene.instance.GetPrefab("WF_TimberWolf_F"), Ground(bpos + new Vector3(2, 0, 70f)) + Vector3.up * 0.2f, Quaternion.identity);
            Instantiate(ZNetScene.instance.GetPrefab("piece_wf_trough"), Ground(bpos + new Vector3(4f, 0, 70f)), Quaternion.identity);   // wolves' home
            yield return new WaitForSeconds(1f);
            wolfM.GetComponent<Character>().SetTamed(true);
            wolfF.GetComponent<Character>().SetTamed(true);
            for (int i = 0; i < 4; i++)
                Instantiate(ObjectDB.instance.GetItemPrefab("RawMeat"), Ground(bpos + new Vector3(1 + i * 0.3f, 0f, 70f)) + Vector3.up, Quaternion.identity);
            // move the player away so nothing gets frightened, but keep the area loaded
            Player.m_localPlayer.transform.position = Ground(bpos + new Vector3(-20f, 0, 35f)) + Vector3.up;   // between both groups, keeps them simulated
            Player.m_localPlayer.SetGhostMode(true);

            // family spawn: instantiate a male as if the world spawner did it
            var flag = Type.GetType("WildFauna.FaunaLife, WildFauna").GetField("WorldSpawnActive", BindingFlags.NonPublic | BindingFlags.Static);
            flag.SetValue(null, true);
            // wild boar live in sounders led by a sow, the boar roams alone; bears: sow with cubs
            var sow = Instantiate(ZNetScene.instance.GetPrefab("WF_WildBoar_F"), Ground(bpos + new Vector3(30f, 0, 0)) + Vector3.up * 0.2f, Quaternion.identity);
            var loneBoar = Instantiate(ZNetScene.instance.GetPrefab("WF_WildBoar_M"), Ground(bpos + new Vector3(30f, 0, -45f)) + Vector3.up * 0.2f, Quaternion.identity);
            var bearSow = Instantiate(ZNetScene.instance.GetPrefab("WF_BrownBear_F"), Ground(bpos + new Vector3(-45f, 0, 0)) + Vector3.up * 0.2f, Quaternion.identity);
            flag.SetValue(null, false);
            yield return new WaitForSeconds(3f);
            R("sounder around sow: " + Count("WF_WildBoar_F", sow.transform.position, 15f) + " sows (incl. leader), " +
              Count("WF_WildBoar_Young", sow.transform.position, 15f) + " boarlets; around lone boar: " +
              (Count("WF_WildBoar_F", loneBoar.transform.position, 15f) + Count("WF_WildBoar_Young", loneBoar.transform.position, 15f)) +
              " family members (expected 0); bear sow: " + Count("WF_BrownBear_Young", bearSow.transform.position, 15f) + " cubs");
            // remove the bears again so they do not hunt the test deer
            foreach (var ch in Character.GetAllCharacters().ToList())
                if (ch != null && ch.name.StartsWith("WF_BrownBear")) ZNetScene.instance.Destroy(ch.gameObject);

            var t0 = Time.time;
            int lastDeer = -1, lastWolf = -1;
            while (Time.time - t0 < 260f)
            {
                yield return new WaitForSeconds(10f);
                int fawns = Count("WF_Deer_Young", bpos, 40f), pups = Count("WF_TimberWolf_Young", bpos, 300f);
                int deer = Count("WF_Deer_M", bpos, 60f) + Count("WF_Deer_F", bpos, 60f);
                string info = Hover(doe) + Diag(doe, stag) + " | " + Hover(wolfF) + Diag(wolfF, wolfM);
                R($"t={Time.time - t0:0}s fawns={fawns} pups={pups} adultDeer={deer} trough={trough.GetComponent<Container>().GetInventory().CountItems("$item_carrot")} carrots | {info}");
                lastDeer = Math.Max(lastDeer, fawns); lastWolf = Math.Max(lastWolf, pups);
            }
            R($"RESULT peak young: fawns={lastDeer} pups={lastWolf}");
        }

        private static string Diag(GameObject f, GameObject m)
        {
            if (f == null) return "";
            var nv = f.GetComponent<ZNetView>(); if (nv == null || !nv.IsValid()) return " [invalid]";
            var z = nv.GetZDO();
            var ai = f.GetComponent<BaseAI>();
            string d = m != null ? Vector3.Distance(f.transform.position, m.transform.position).ToString("0.0") : "-";
            return $" [dist-to-male {d} alerted {(ai != null && ai.IsAlerted())} love {z.GetInt("wf_love".GetStableHashCode())} pregnant {(z.GetLong("wf_pregnant".GetStableHashCode(), 0L) != 0L)} owner {nv.IsOwner()}]";
        }

        private static string Hover(GameObject go)
        {
            if (go == null) return "(gone)";
            var t = go.GetComponent<Tameable>();
            return t != null ? t.GetHoverText().Replace("\n", " / ") : "(no tameable)";
        }

        private static int Count(string prefab, Vector3 pos, float r)
        {
            int hash = prefab.GetStableHashCode();
            return Character.GetAllCharacters().Count(ch => ch != null && !ch.IsDead() && ch.GetComponent<ZNetView>() is ZNetView nv && nv.IsValid() &&
                                                            nv.GetZDO().GetPrefab() == hash && Vector3.Distance(ch.transform.position, pos) < r);
        }
    }
}
