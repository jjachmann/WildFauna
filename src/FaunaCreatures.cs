using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace WildFauna
{
    /// <summary>Builds the creature prefabs (male, female, young per species) from vanilla creatures.</summary>
    internal static class FaunaCreatures
    {
        internal static int Count;
        /// <summary>Procedural male bodies per species (trophy heads are made from them).</summary>
        internal static readonly Dictionary<string, (BodyBuilder.Built Body, GameObject Prefab, float Scale)> Males =
            new Dictionary<string, (BodyBuilder.Built, GameObject, float)>();
        private static Material _antlerMat;
        private static readonly Dictionary<string, Material> CoatCache = new Dictionary<string, Material>();

        internal static void Create()
        {
            var boar = PrefabManager.Instance.GetPrefab("Boar");
            var tameTemplate = boar != null ? boar.GetComponent<Tameable>() : null;
            var procTemplate = boar != null ? boar.GetComponent<Procreation>() : null;
            var deer = PrefabManager.Instance.GetPrefab("Deer");
            var preyFaction = deer != null && deer.GetComponent<Character>() != null
                ? deer.GetComponent<Character>().m_faction : Character.Faction.AnimalsVeg;

            var total = System.Diagnostics.Stopwatch.StartNew();
            foreach (var def in Species.All)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var male = Build(def, Sex.Male, tameTemplate, procTemplate, preyFaction, null, null);
                    var female = Build(def, Sex.Female, tameTemplate, procTemplate, preyFaction, null, null);
                    Build(def, Sex.Young, tameTemplate, procTemplate, preyFaction, male, female);
                }
                catch (Exception e)
                {
                    WildFaunaPlugin.Log.LogError($"Creating species {def.Id} failed: {e}");
                }
                WildFaunaPlugin.Log.LogDebug($"{def.Id}: {sw.ElapsedMilliseconds} ms");
            }
            WildFaunaPlugin.Log.LogInfo($"Created {Count} creatures in {total.ElapsedMilliseconds} ms");
        }

        private static GameObject Build(SpeciesDef def, Sex sex, Tameable tameTemplate, Procreation procTemplate,
            Character.Faction preyFaction, GameObject grownMale, GameObject grownFemale)
        {
            var basePrefab = PrefabManager.Instance.GetPrefab(def.Base);
            if (basePrefab == null) { WildFaunaPlugin.Log.LogWarning($"Base creature {def.Base} missing – {def.Id} skipped."); return null; }
            string name = def.PrefabName(sex);
            var go = PrefabManager.Instance.CreateClonedPrefab(name, basePrefab);
            float scale = def.ScaleFor(sex);
            go.transform.localScale = Vector3.one * scale;
            // LOD thresholds are tuned for the vanilla size: a smaller animal would fade out (dither) far too early
            if (scale < 1f)
                foreach (var lg in go.GetComponentsInChildren<LODGroup>(true))
                {
                    var lods = lg.GetLODs();
                    for (int i = 0; i < lods.Length; i++) lods[i].screenRelativeTransitionHeight *= Mathf.Max(0.15f, scale);
                    lg.SetLODs(lods);
                }

            // ---------------- character stats
            var ch = go.GetComponent<Character>();
            ch.m_name = "$" + def.Key + (sex == Sex.Male ? "_m" : sex == Sex.Female ? "_f" : "_y");
            ch.m_health = def.HealthFor(sex);
            float sp = def.Speed * Mathf.Sqrt(Mathf.Clamp(scale, 0.2f, 2f));
            if (sex == Sex.Young) sp *= 0.9f;
            ch.m_walkSpeed *= sp; ch.m_runSpeed *= sp; ch.m_speed *= sp; ch.m_swimSpeed *= Mathf.Max(0.6f, sp);
            ch.m_group = "WF_" + def.Id;

            bool prey = def.Kind == Kind.Prey || sex == Sex.Young;
            if (prey) ch.m_faction = preyFaction;

            // ---------------- AI
            BaseAI ai = go.GetComponent<BaseAI>();
            if (prey && !(ai is FaunaAI))
                ai = ReplaceAI(go, ai);
            if (ai != null && def.Agent.HasValue) ai.m_pathAgentType = def.Agent.Value;
            if (ai is MonsterAI mai)
            {
                mai.m_enableHuntPlayer = false;
                mai.m_consumeItems = Diet(def);
                mai.m_consumeSearchRange = 8f;
            }
            if (ai != null)
            {
                ai.m_afraidOfFire = prey || ai.m_afraidOfFire;
                ai.m_avoidFire = true;
            }
            if (!prey && ai is MonsterAI fighter)
            {
                go.AddComponent<FaunaTemper>();      // (sets the character of the species on every animal, see there)
            }

            // ---------------- remove vanilla breeding, add our life cycle
            foreach (var p in go.GetComponents<Procreation>()) UnityEngine.Object.DestroyImmediate(p);
            foreach (var g in go.GetComponents<Growup>()) UnityEngine.Object.DestroyImmediate(g);

            var tame = go.GetComponent<Tameable>();
            if (tame == null)
            {
                tame = go.AddComponent<Tameable>();
                if (tameTemplate != null)
                {
                    tame.m_petEffect = tameTemplate.m_petEffect;
                    tame.m_sootheEffect = tameTemplate.m_sootheEffect;
                    tame.m_tamedEffect = tameTemplate.m_tamedEffect;
                }
            }
            tame.m_tamingTime = def.TamingMinutes * 60f * Cfg.TamingMultiplier.Value * (sex == Sex.Young ? 0.5f : 1f);
            tame.m_fedDuration = Cfg.FedMinutes.Value * 60f;
            tame.m_commandable = !prey;
            tame.m_saddle = null; tame.m_saddleItem = null;
            tame.m_randomStartingName = new List<string>();

            var life = go.AddComponent<FaunaLife>();
            life.SpeciesId = def.Id;
            life.SexId = (int)sex;
            if (procTemplate != null)
            {
                life.LoveEffects = procTemplate.m_loveEffects;
                life.BirthEffects = procTemplate.m_birthEffects;
            }

            if (sex == Sex.Young && grownMale != null && grownFemale != null)
            {
                var grow = go.AddComponent<Growup>();
                grow.m_growTime = Cfg.GrowMinutes.Value * 60f;
                grow.m_inheritTame = true;
                grow.m_grownPrefab = grownMale;
                grow.m_altGrownPrefabs = new List<Growup.GrownEntry>
                {
                    new Growup.GrownEntry { m_prefab = grownMale, m_weight = 1f },
                    new Growup.GrownEntry { m_prefab = grownFemale, m_weight = 1f },
                };
            }

            // ---------------- damage of predators
            if (!prey && def.Damage != 1f && go.GetComponent<Humanoid>() is Humanoid hum)
                ScaleAttacks(hum, def.Damage, name);

            // ---------------- looks
            var mods = new List<BoneMod>(def.Bones);
            if (sex == Sex.Female) mods.AddRange(def.BonesF);
            if (sex == Sex.Young && def.Body == null && !BodyBuilder.HasAsset(def.Id)) mods.Add(new BoneMod("Head", 1.25f));   // big-headed young
            var built = Dress(go, def, sex, mods);
            if (built != null && sex == Sex.Male) Males[def.Id] = (built, go, scale);
            Ragdoll(go, def, sex, scale, mods, built, name);

            // ---------------- registration
            // Jötunn only replaces the drop table when ours is not empty: without this the young of species that drop
            // nothing would keep the loot of the vanilla creature they are cloned from (a rabbit kit the Mistlands hare's)
            var loot = go.GetComponent<CharacterDrop>();
            if (loot != null) loot.m_drops = new List<CharacterDrop.Drop>();
            ch.m_defeatSetGlobalKey = ""; ch.m_boss = false;
            var cfg = new CreatureConfig { Name = ch.m_name, Group = ch.m_group };
            cfg.DropConfigs = Drops(def, sex).ToArray();
            // the family leader (male in packs, female otherwise) spawns with the family; in matriarchal and solitary
            // species adult males roam alone and spawn on their own, at half the chance
            bool leader = sex == def.Leader;
            bool loneMale = sex == Sex.Male && def.Social != Social.Pack;
            if (leader || loneMale)       // always registered: SpawnTuning switches and scales the entries by the (server's) settings
            {
                float chance = def.ChanceCfg.Value * (leader ? 1f : 0.5f);
                SpawnConfig World(string suffix, float minAlt, float maxAlt, float maxTilt) => new SpawnConfig
                {
                    Name = name + suffix,
                    Biome = def.Biome, BiomeArea = def.Area,
                    SpawnChance = Mathf.Clamp(chance * Cfg.SpawnMultiplier.Value, 0f, 100f),
                    SpawnInterval = def.SpawnInterval, MaxSpawned = Mathf.Max(1, def.MaxCfg.Value),
                    MinGroupSize = 1, MaxGroupSize = 1, SpawnDistance = 40f,
                    SpawnAtDay = def.Day, SpawnAtNight = def.Night,
                    MinAltitude = minAlt, MaxAltitude = maxAlt,
                    SpawnInForest = def.InForest, SpawnOutsideForest = def.OutsideForest,
                    MaxTilt = maxTilt, HuntPlayer = false, GroundOffset = 0.5f,
                };
                var spawns = new List<SpawnConfig> { World("_world", def.MinAlt, def.MaxAlt, 30f) };
                // sea ice: the ground there is the sea bed, IceSpawner lifts the spawn point onto the ice above it
                if (def.OnIce) spawns.Add(World(IceSpawner.Suffix, -60f, def.MinAlt, 60f));
                cfg.SpawnConfigs = spawns.ToArray();
                foreach (var sc in spawns) SpawnTuning.Track(sc.Name, def, leader);
            }
            CreatureManager.Instance.AddCreature(new CustomCreature(go, true, cfg));
            Count++;
            return go;
        }

        // ------------------------------------------------------------------ helpers

        private static List<ItemDrop> Diet(SpeciesDef def)
        {
            var list = new List<ItemDrop>();
            foreach (var n in def.Diet)
            {
                var p = PrefabManager.Instance.GetPrefab(n);
                var d = p != null ? p.GetComponent<ItemDrop>() : null;
                if (d != null) list.Add(d);
            }
            return list;
        }

        private static IEnumerable<DropConfig> Drops(SpeciesDef def, Sex sex)
        {
            IEnumerable<DropDef> src = sex == Sex.Young ? def.DropsY
                : def.Drops.Concat(sex == Sex.Male ? def.DropsM : def.DropsF);
            foreach (var d in src)
            {
                if (PrefabManager.Instance.GetPrefab(d.Item) == null) continue;
                bool trophy = d.Item.StartsWith("WF_Trophy");
                yield return new DropConfig
                {
                    Item = d.Item, MinAmount = d.Min, MaxAmount = d.Max, Chance = d.Chance,
                    LevelMultiplier = !trophy, OnePerPlayer = false
                };
            }
        }

        private static readonly FieldInfo[] AIFields = typeof(BaseAI)
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => f.IsPublic || f.GetCustomAttribute<SerializeField>() != null).ToArray();

        /// <summary>Swaps the creature's AI for <see cref="FaunaAI"/>, keeping all serialized BaseAI settings.</summary>
        private static BaseAI ReplaceAI(GameObject go, BaseAI old)
        {
            var values = new Dictionary<FieldInfo, object>();
            if (old != null)
            {
                foreach (var f in AIFields) values[f] = f.GetValue(old);
                UnityEngine.Object.DestroyImmediate(old);
            }
            var ai = go.AddComponent<FaunaAI>();
            foreach (var kv in values) kv.Key.SetValue(ai, kv.Value);
            ai.m_timeToSafe = 5f;
            return ai;
        }

        private static void ScaleAttacks(Humanoid hum, float factor, string name)
        {
            var list = new List<GameObject>();
            foreach (var arr in new[] { hum.m_defaultItems, hum.m_randomWeapon })
            {
                if (arr == null) continue;
                foreach (var it in arr)
                {
                    if (it == null) continue;
                    var clone = PrefabManager.Instance.CreateClonedPrefab(name + "_" + it.name, it);
                    var shared = clone.GetComponent<ItemDrop>().m_itemData.m_shared;
                    shared.m_damages.Modify(factor);
                    PrefabManager.Instance.AddPrefab(clone);
                    list.Add(clone);
                }
            }
            if (hum.m_defaultItems != null)
                hum.m_defaultItems = list.Take(hum.m_defaultItems.Length).ToArray();
            if (hum.m_randomWeapon != null && hum.m_randomWeapon.Length > 0)
                hum.m_randomWeapon = list.Skip(hum.m_defaultItems?.Length ?? 0).ToArray();
        }

        // ------------------------------------------------------------------ visuals

        private static BodyBuilder.Built Dress(GameObject go, SpeciesDef def, Sex sex, List<BoneMod> mods)
        {
            var root = go.transform;
            var visual = root.Find("Visual") ?? root;
            BodyBuilder.Built built = null;
            if (def.Body != null || BodyBuilder.HasAsset(def.Id))
            {
                FaunaSculpt.Setup(go, mods);
                // hand-built model when the species has one, else the procedural body
                try { built = BodyBuilder.BuildAsset(go, def, sex, MainMaterial(visual), go.name); }
                catch (Exception e) { WildFaunaPlugin.Log.LogError($"Body model for {go.name} failed: {e}"); }
                if (built == null && def.Body != null)
                    try { built = BodyBuilder.Build(go, def.Base, def.Body(sex), def.CoatFor(sex), MainMaterial(visual), go.name, sex == Sex.Male); }
                    catch (Exception e) { WildFaunaPlugin.Log.LogError($"Procedural body for {go.name} failed: {e}"); }
                if (built != null)
                {
                    Antlers(go, def, sex, visual, root, built);
                    return built;
                }
                // fall back to the re-coloured vanilla body below (proportions already applied)
                mods = new List<BoneMod>();
            }

            // main body only (drops extra layers such as Bjørn's fur tufts)
            if (def.MainMeshOnly)
            {
                var all = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToList();
                var main = all.OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
                foreach (var r in all) if (r != main) r.gameObject.SetActive(false);
            }

            // proportions
            if (mods.Count > 0) FaunaSculpt.Setup(go, mods);
            Antlers(go, def, sex, visual, root, null);
            // (see Antlers)
            Rest(go, def, sex, visual, root);
            return null;
        }

        private static void Antlers(GameObject go, SpeciesDef def, Sex sex, Transform visual, Transform root, BodyBuilder.Built built)
        {
            var style = sex == Sex.Male ? def.AntlersM : sex == Sex.Female ? def.AntlersF : AntlerStyle.None;
            float antlerScale = def.AntlerScale * (sex == Sex.Female ? def.AntlerScaleF : 1f);
            var antlers = visual.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Antlers")).ToList();
            if (antlers.Count > 0)
            {
                if (style == AntlerStyle.Keep)
                {
                    foreach (var a in antlers) a.transform.localScale *= antlerScale;
                    // the vanilla prefab ships with every antler variant inactive – show the first one; starred
                    // animals still swap to the bigger variants through LevelEffects
                    var main = antlers.OrderBy(a => a.name).First();
                    main.gameObject.SetActive(true);
                    main.enabled = true;
                    foreach (var le in go.GetComponentsInChildren<LevelEffects>(true))
                        if (le.m_baseEnableObject == null) le.m_baseEnableObject = main.gameObject;
                }
                else
                {
                    var anchor = antlers[0].transform;
                    float extent = MeshExtent(antlers[0]);
                    foreach (var a in antlers) a.gameObject.SetActive(false);
                    // starred deer switch antler variants on via LevelEffects – keep them off
                    foreach (var le in go.GetComponentsInChildren<LevelEffects>(true))
                    {
                        if (le.m_baseEnableObject != null && antlers.Any(a => a.gameObject == le.m_baseEnableObject)) le.m_baseEnableObject = null;
                        foreach (var ls in le.m_levelSetups)
                            if (ls.m_enableObject != null && antlers.Any(a => a.gameObject == ls.m_enableObject)) ls.m_enableObject = null;
                    }
                    if (style == AntlerStyle.Palmate) AddPalmateAntlers(anchor, root, extent);
                }
            }

            if (built != null && antlers.Count > 0)
            {
                // seat the antlers on the procedural skull
                var delta = root.TransformPoint(built.AntlerAnchor) - antlers[0].transform.position;
                foreach (var a in antlers) a.transform.position += delta;
                foreach (Transform ch in antlers[0].transform.parent) if (ch.name.StartsWith("WF_Antler")) ch.position += delta;
            }
        }

        private static void Rest(GameObject go, SpeciesDef def, Sex sex, Transform visual, Transform root)
        {
            // tusks
            if (def.NoTusks || (sex == Sex.Female && def.TuskScaleF < 0.6f) || sex == Sex.Young)
                foreach (var r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name.StartsWith("Fangs")) r.gameObject.SetActive(false);

            // bushy tail
            if (def.Tail == TailStyle.Bushy)
            {
                var tail = FaunaSculpt.Find(visual, "Tail");
                var head = FaunaSculpt.Find(visual, "Head");
                if (tail != null && head != null)
                {
                    float len = Vector3.Distance(head.position, tail.position);
                    var coat = def.CoatFor(sex).Copy();
                    coat.Base = Color.Lerp(coat.Base, coat.Light, 0.12f);   // long tail hair reads a little lighter
                    var mat = Parts.MaterialFrom(MainMaterial(visual), Parts.FurTexture(coat, go.name + "_tailfur"), go.name + "_tail");
                    Parts.Attach("WF_Tail", tail.parent ?? tail, root, tail.position,   // on the hips: independent of tail-bone scaling
                         len * 0.95f * def.TailSize, Parts.BushyTail(go.name.GetHashCode()), mat, Quaternion.identity).AddComponent<TailPose>();
                }
            }

            // ear tufts (red squirrel): at the tip of each ear, darker than the coat
            if (def.EarTufts)
            {
                var coat = def.CoatFor(sex);
                var tuftCoat = coat.Copy(); tuftCoat.Base = Color.Lerp(coat.Base, coat.Dark, 0.55f);
                var tuftMat = Parts.MaterialFrom(MainMaterial(visual), Parts.FurTexture(tuftCoat, go.name + "_tuftfur"), go.name + "_tuft");
                foreach (var side in new[] { "l", "r" })
                {
                    var e0 = FaunaSculpt.Find(visual, "Ear." + side);
                    var e1 = FaunaSculpt.Find(visual, "ear1." + side);
                    if (e0 == null || e1 == null) continue;
                    var seg = e1.position - e0.position;
                    var tip = e1.position + seg * 0.25f;   // on the ear, not above it
                    float len = Mathf.Max(0.01f, seg.magnitude * 0.75f);
                    Parts.Attach("WF_EarTuft" + side.ToUpperInvariant(), e1, root, tip, len,
                        Parts.EarTuft(side == "r", go.name.GetHashCode() + side[0]), tuftMat, Quaternion.identity);
                }
            }

            // coat
            Paint(go, def, sex, visual);
        }

        /// <summary>
        /// Own ragdoll per creature: vanilla spawns its full-size vanilla corpse (death effects do not inherit the
        /// creature's scale) with the vanilla look. The clone gets the creature's scale, proportions and body.
        /// </summary>
        private static void Ragdoll(GameObject go, SpeciesDef def, Sex sex, float scale, List<BoneMod> mods, BodyBuilder.Built built, string name)
        {
            var ch = go.GetComponent<Character>();
            if (ch == null || ch.m_deathEffects?.m_effectPrefabs == null) return;
            var effects = ch.m_deathEffects.m_effectPrefabs;
            for (int i = 0; i < effects.Length; i++)
            {
                var e = effects[i];
                if (e?.m_prefab == null || e.m_prefab.GetComponentInChildren<global::Ragdoll>(true) == null) continue;
                try
                {
                    var rag = PrefabManager.Instance.CreateClonedPrefab(name + "_ragdoll", e.m_prefab);
                    rag.transform.localScale = e.m_prefab.transform.localScale * scale;
                    var rd = rag.GetComponentInChildren<global::Ragdoll>(true);
                    foreach (var m in mods)
                    {
                        var b = FaunaSculpt.Find(rag.transform, m.Bone);
                        if (b == null) continue;
                        if (m.Length != 1f) b.localPosition *= m.Length;
                        if (m.Scale != Vector3.one) b.localScale = Vector3.Scale(b.localScale, m.Scale);
                        if (m.Rot != Vector3.zero) b.localRotation = b.localRotation * Quaternion.Euler(m.Rot);
                    }
                    foreach (var j in rag.GetComponentsInChildren<Joint>(true)) j.autoConfigureConnectedAnchor = true;
                    if (built != null)
                    {
                        var smr = BodyBuilder.Apply(rag, built);
                        if (smr != null && rd != null) rd.m_mainModel = smr;
                    }
                    else
                    {
                        // same look as the living animal: renderer by renderer (painted coat, hidden parts, antlers)
                        var src = go.GetComponentsInChildren<Renderer>(true).GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First());
                        foreach (var r in rag.GetComponentsInChildren<Renderer>(true))
                        {
                            if (!src.TryGetValue(r.name, out var s)) continue;
                            r.gameObject.SetActive(s.gameObject.activeSelf);
                            r.enabled = s.enabled;
                            r.sharedMaterials = s.sharedMaterials;
                            r.transform.localScale = s.transform.localScale;
                        }
                    }
                    PrefabManager.Instance.AddPrefab(rag);
                    var copy = new EffectList.EffectData
                    {
                        m_prefab = rag, m_enabled = e.m_enabled, m_variant = e.m_variant, m_attach = e.m_attach, m_follow = e.m_follow,
                        m_inheritParentRotation = e.m_inheritParentRotation, m_inheritParentScale = e.m_inheritParentScale,
                        m_multiplyParentVisualScale = e.m_multiplyParentVisualScale, m_randomRotation = e.m_randomRotation, m_scale = e.m_scale,
                        m_childTransform = e.m_childTransform,
                    };
                    var arr = (EffectList.EffectData[])effects.Clone();
                    arr[i] = copy;
                    ch.m_deathEffects = new EffectList { m_effectPrefabs = arr };
                    effects = arr;
                }
                catch (Exception ex) { WildFaunaPlugin.Log.LogWarning($"Ragdoll for {name} failed: {ex.Message}"); }
            }
        }

        private static float MeshExtent(MeshRenderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return 0.5f;
            var s = Vector3.Scale(mf.sharedMesh.bounds.size, r.transform.lossyScale);
            return Mathf.Max(0.1f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
        }

        private static void AddPalmateAntlers(Transform anchor, Transform root, float vanillaExtent)
        {
            if (_antlerMat == null)
            {
                var template = anchor.GetComponent<MeshRenderer>().sharedMaterial;
                _antlerMat = Parts.MaterialFrom(template, Parts.AntlerTexture(), "WF_AntlerMat");
            }
            float worldScale = vanillaExtent * 1.15f;
            float half = vanillaExtent * 0.1f;
            var parent = anchor.parent;
            var right = root.right;
            Parts.Attach("WF_AntlerR", parent, root, anchor.position + right * half, worldScale, Parts.PalmateAntler(false, 11), _antlerMat, Quaternion.identity);
            Parts.Attach("WF_AntlerL", parent, root, anchor.position - right * half, worldScale, Parts.PalmateAntler(true, 23), _antlerMat, Quaternion.identity);
        }

        private static Material MainMaterial(Transform visual)
        {
            foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMaterial != null && !smr.name.StartsWith("Fangs")) return smr.sharedMaterial;
            return visual.GetComponentInChildren<Renderer>(true)?.sharedMaterial;
        }

        private static void Paint(GameObject go, SpeciesDef def, Sex sex, Transform visual)
        {
            var coat = def.CoatFor(sex);
            // find the body renderer (largest skinned mesh) and its main material
            SkinnedMeshRenderer body = null;
            foreach (var smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.StartsWith("Fangs") || smr.sharedMesh == null || smr.sharedMaterial == null) continue;
                if (body == null || smr.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = smr;
            }
            if (body == null) return;
            var orig = body.sharedMaterials;
            var replace = new Dictionary<Material, Material>();
            for (int slot = 0; slot < orig.Length; slot++)
            {
                var m = orig[slot];
                if (m == null || replace.ContainsKey(m)) continue;
                string key = def.Id + "_" + sex + "_" + m.name;
                if (!CoatCache.TryGetValue(key, out var nm))
                {
                    var tex = CoatPainter.PaintCreature(body, slot, m, coat, go.transform, go.name + "_coat");
                    if (tex == null) continue;
                    nm = new Material(m) { name = go.name + "_coat" };
                    nm.SetTexture("_MainTex", tex);
                    if (nm.HasProperty("_Color")) nm.SetColor("_Color", Color.white);
                    // matte fur: Bjørn glows and is fully metallic (gold sheen), the hare is very glossy
                    Parts.Matte(nm);
                    // Bjørn's pixel-snapped noise makes an even coat look blocky
                    if (coat.Gradient)
                    {
                        nm.DisableKeyword("_SNAPNOISETOPIXEL_ON");
                        if (nm.HasProperty("_SnapNoiseToPixel")) nm.SetFloat("_SnapNoiseToPixel", 0f);
                    }
                    CoatCache[key] = nm;
                }
                replace[m] = nm;
            }
            if (replace.Count == 0) return;
            // every renderer that used one of the body materials gets the painted one (bears have several parts)
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Fangs") || r.name.StartsWith("WF_")) continue;
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && replace.TryGetValue(mats[i], out var nm)) { mats[i] = nm; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
