using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace WildFauna
{
    /// <summary>Marks creatures instantiated by the world spawner, so a male can bring his family along.</summary>
    [HarmonyPatch(typeof(SpawnSystem), "Spawn")]
    internal static class SpawnSystemSpawnPatch
    {
        private static void Prefix() => FaunaLife.WorldSpawnActive = true;
        private static void Finalizer() => FaunaLife.WorldSpawnActive = false;
    }

    /// <summary>
    /// Keeps the world spawn entries in line with the settings: which species spawn, how often and how many. The
    /// entries are always registered and adjusted here, so values sent by a server or changed in the settings window
    /// take effect at once and for every player alike.
    /// </summary>
    [HarmonyPatch(typeof(SpawnSystem), "Awake")]
    internal static class SpawnTuning
    {
        private static readonly Dictionary<string, (SpeciesDef def, bool leader)> Tracked = new Dictionary<string, (SpeciesDef, bool)>();
        private static readonly List<SpawnSystem.SpawnData> Entries = new List<SpawnSystem.SpawnData>();

        internal static void Track(string name, SpeciesDef def, bool leader) => Tracked[name] = (def, leader);
        internal static SpeciesDef DefOf(string name) => name != null && Tracked.TryGetValue(name, out var t) ? t.def : null;

        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter(Jotunn.Main.ModGuid)]
        private static void Postfix(SpawnSystem __instance)
        {
            if (Entries.Count > 0) return;                   // (one list, shared by every spawn system)
            foreach (var list in __instance.m_spawnLists)
            {
                if (list == null) continue;
                foreach (var d in list.m_spawners)
                    if (d != null && d.m_name != null && Tracked.ContainsKey(d.m_name)) Entries.Add(d);
            }
            Apply();
        }

        internal static void Apply()
        {
            foreach (var d in Entries)
            {
                var (def, leader) = Tracked[d.m_name];
                float chance = Mathf.Clamp(def.ChanceCfg.Value * (leader ? 1f : 0.5f) * Cfg.SpawnMultiplier.Value, 0f, 100f);
                d.m_spawnChance = chance;
                d.m_maxSpawned = Mathf.Max(1, def.MaxCfg.Value);
                d.m_enabled = Cfg.Spawning.Value && def.Enabled.Value && chance > 0f && def.MaxCfg.Value > 0;
            }
        }

        /// <summary>For tests: the entries and what they are set to.</summary>
        internal static string Dump()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var d in Entries) sb.Append(d.m_name).Append('=').Append(d.m_enabled ? d.m_spawnChance.ToString("0.#") : "off").Append('/').Append(d.m_maxSpawned).Append(' ');
            return sb.ToString();
        }
    }

    /// <summary>
    /// A budget for the land: with up to ten species in one biome, every spawn entry on its own is modest, but
    /// together they would fill a forest with dozens of animals. No WildFauna animal spawns where enough wild ones
    /// live already.
    /// </summary>
    [HarmonyPatch(typeof(SpawnSystem), "IsSpawnPointGood")]
    internal static class SpawnBudget
    {
        internal const float Range = 120f;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SpawnSystem.SpawnData spawn, ref Vector3 spawnPoint, ref bool __result)
        {
            if (!__result || spawn == null || spawn.m_prefab == null || !spawn.m_prefab.name.StartsWith("WF_")) return;
            int max = Cfg.MaxNearby.Value;
            if (max <= 0) return;
            var def = SpawnTuning.DefOf(spawn.m_name);
            if (def != null && def.BeyondBudget) return;      // bears: rare, one at a time - herds must not keep them out
            if (FaunaLife.WildNear(spawnPoint, Range) >= max) __result = false;
        }
    }

    /// <summary>
    /// Animals of the sea ice (polar bear): in the far north the ice floes and the shore ice float over ground that
    /// lies below the water, and the world spawner only knows that ground (and takes the ice above it for an
    /// obstacle). For the "_ice" spawn entries a point is good when there is ice above the sea bed, and the animal is
    /// set down on top of it.
    /// </summary>
    [HarmonyPatch(typeof(SpawnSystem), "IsSpawnPointGood")]
    internal static class IceSpawner
    {
        internal const string Suffix = "_ice";
        private static int _mask;

        /// <summary>The surface an animal can stand on above <paramref name="p"/>, if it is ice (or anything else
        /// solid) at or above the water line while the ground itself is under water.</summary>
        internal static bool OnIce(Vector3 p, out float surface)
        {
            surface = 0f;
            var zs = ZoneSystem.instance;
            if (zs == null) return false;
            float water = zs.m_waterLevel;
            if (p.y >= water - 0.2f) return false;                                    // dry ground: the land entry covers it
            if (_mask == 0) _mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            // (own ray: floating ice may be a rigid body, which the game's solid-height query skips)
            if (!Physics.Raycast(new Vector3(p.x, water + 30f, p.z), Vector3.down, out var hit, 31f, _mask)) return false;   // open water
            if (hit.point.y < water - 0.1f || hit.normal.y < 0.75f) return false;     // under water, or too steep to stand on
            if (hit.collider.GetComponent<Heightmap>() != null) return false;
            surface = hit.point.y;
            return true;
        }

        /// <summary>The "_ice" entries get their own check: the game's one calls every point under ice blocked.</summary>
        private static bool Prefix(SpawnSystem.SpawnData spawn, ref Vector3 spawnPoint, ref bool __result)
        {
            if (spawn == null || spawn.m_name == null || !spawn.m_name.EndsWith(Suffix)) return true;
            if (spawn.m_prefab == null || !spawn.m_prefab.name.StartsWith("WF_")) return true;
            __result = false;
            var zs = ZoneSystem.instance;
            if (zs == null) return false;
            var p = spawnPoint;
            zs.GetGroundData(ref p, out _, out var biome, out var area, out _);       // p.y = the sea bed
            if ((spawn.m_biome & biome) == 0 || (spawn.m_biomeArea & area) == 0) return false;
            float alt = p.y - zs.m_waterLevel;
            if (alt < spawn.m_minAltitude || alt > spawn.m_maxAltitude) return false;
            if (!OnIce(p, out float surface)) return false;
            p.y = surface;
            float range = spawn.m_spawnRadiusMin > 0f ? spawn.m_spawnRadiusMin : 40f;
            if (!spawn.m_canSpawnCloseToPlayer && Player.IsPlayerInRange(p, range)) return false;
            if (!spawn.m_insidePlayerBase && EffectArea.IsPointInsideArea(p, EffectArea.Type.PlayerBase)) return false;
            spawnPoint = p;
            __result = true;
            return false;
        }
    }

    /// <summary>Adds sex, feeding, pregnancy and growth info to the hover text of WildFauna animals.</summary>
    [HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText))]
    internal static class TameableHoverPatch
    {
        private static void Postfix(Tameable __instance, ref string __result)
        {
            if (!Cfg.BreedingInfoInHover.Value || string.IsNullOrEmpty(__result)) return;
            var life = __instance.GetComponent<FaunaLife>();
            if (life == null) return;
            string info = life.HoverInfo();
            if (string.IsNullOrEmpty(info)) return;
            // insert after the first line (name + status), before the key hints
            int nl = __result.IndexOf('\n');
            __result = nl < 0 ? __result + info : __result.Substring(0, nl) + info + __result.Substring(nl);
        }
    }
}
