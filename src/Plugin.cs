using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// WildFauna – a wildlife expansion: thirteen new animal species (each with male, female and young), family groups
    /// that spawn together, breeding with partners and food, a feeding trough that lures and slowly domesticates
    /// animals, a tannery for hides, meats, trophies, rugs and soups.
    ///
    /// Clean-room implementation: all creatures are derived at runtime from vanilla Valheim creatures (rig and
    /// animations), re-proportioned per bone, re-painted by a procedural coat painter and extended with procedural
    /// parts (palmate antlers, bushy tails). No third-party models, textures or code are used.
    /// </summary>
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency(Jotunn.Main.ModGuid, "2.30.3")]
    // new prefabs and items: server and every client need the mod, in the same minor version
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class WildFaunaPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "jj.valheim.wildfauna";
        public const string ModName = "WildFauna";
        public const string ModVersion = "0.1.0";

        internal static BepInEx.Logging.ManualLogSource Log;
        internal static WildFaunaPlugin Instance;
        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Cfg.Bind(Config);
            Loc.Register();
            Species.BindConfig(Config);

            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll(typeof(WildFaunaPlugin).Assembly);

            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
            // spawn settings may change while the game runs (settings window, values sent by the server)
            Config.SettingChanged += (_, __) => SpawnTuning.Apply();
            SynchronizationManager.OnConfigurationSynchronized += (_, __) => SpawnTuning.Apply();
        }

        private void OnVanillaPrefabsAvailable()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            try
            {
                var t0 = Time.realtimeSinceStartup;
                FaunaItems.Create();
                BodyBuilder.CacheDir = System.IO.Path.Combine(BepInEx.Paths.CachePath, "WildFauna");
                FaunaCreatures.Create();
                FaunaItems.DressTrophies();
                FaunaPieces.Create();
                CoatPainter.ClearCache();
                Log.LogInfo($"WildFauna ready: {FaunaCreatures.Count} creature prefabs, {FaunaItems.Count} items, " +
                            $"{FaunaPieces.Count} pieces ({(Time.realtimeSinceStartup - t0):0.00} s).");
            }
            catch (Exception e)
            {
                Log.LogError("WildFauna setup failed: " + e);
            }
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();
    }

    /// <summary>Global settings (species-specific ones are bound in <see cref="Species.BindConfig"/>).</summary>
    internal static class Cfg
    {
        // Spawning
        internal static ConfigEntry<bool> Spawning;
        internal static ConfigEntry<float> SpawnMultiplier;
        internal static ConfigEntry<int> MaxNearby;
        internal static ConfigEntry<bool> FamilyGroups;

        // Breeding
        internal static ConfigEntry<bool> Breeding;
        internal static ConfigEntry<bool> WildBreeding;
        internal static ConfigEntry<float> PartnerRange;
        internal static ConfigEntry<float> PenRange;
        internal static ConfigEntry<int> MaxPerPen;
        internal static ConfigEntry<int> LovePoints;
        internal static ConfigEntry<float> PregnancyMinutes;
        internal static ConfigEntry<float> GrowMinutes;

        // Feeding / taming
        internal static ConfigEntry<float> TroughFeedRange;
        internal static ConfigEntry<float> TroughLureRange;
        internal static ConfigEntry<float> FedMinutes;
        internal static ConfigEntry<float> TamingMultiplier;
        internal static ConfigEntry<bool> EatFromGround;

        // Visuals / misc
        internal static ConfigEntry<bool> BreedingInfoInHover;
        internal static ConfigEntry<bool> Temperament;

        /// <summary>A setting of the world, not of the player: the server sends its value to every client.</summary>
        internal static ConfigDescription D(string text, AcceptableValueBase range = null) =>
            new ConfigDescription(text, range, new ConfigurationManagerAttributes { IsAdminOnly = true });

        internal static void Bind(ConfigFile c)
        {
            const string s = "1 - Spawning", b = "2 - Breeding", f = "3 - Feeding and taming", m = "4 - Misc";
            Spawning = c.Bind(s, "Enabled", true,
                D("World spawns of WildFauna animals. Off = animals only come from breeding or commands."));
            SpawnMultiplier = c.Bind(s, "SpawnChanceMultiplier", 1f,
                D("Multiplies the spawn chance of every species (0.5 = half as many).",
                    new AcceptableValueRange<float>(0f, 5f)));
            MaxNearby = c.Bind(s, "MaxWildAnimalsNearby", 8,
                D("The world spawns no further WildFauna animal while this many wild ones (tamed animals do not count) live within 120 m of the spot. Keeps the land from filling up where many species share a biome; a family that arrives together may exceed it, and the rare bears come regardless. 0 = no limit.",
                    new AcceptableValueRange<int>(0, 60)));
            FamilyGroups = c.Bind(s, "FamilyGroups", true,
                D("A family leader spawned by the world brings its family along: wolves and foxes a male with females and young; bears, boar, deer, reindeer and badgers a female with young (adult males roam alone); rabbits and beavers a male with females and young; squirrels live alone."));

            Breeding = c.Bind(b, "Enabled", true, D("Animals reproduce: a fed female with a male of her species nearby becomes pregnant."));
            WildBreeding = c.Bind(b, "WildBreeding", false,
                D("Wild (untamed, unfed) animals breed too, very slowly. Off = only tamed animals or animals fed at a feeding trough."));
            PartnerRange = c.Bind(b, "PartnerRange", 8f,
                D("Maximum distance (m) between female and male.", new AcceptableValueRange<float>(2f, 30f)));
            PenRange = c.Bind(b, "PenRange", 20f,
                D("Radius (m) in which animals of the same species are counted against MaxPerPen.",
                    new AcceptableValueRange<float>(5f, 60f)));
            MaxPerPen = c.Bind(b, "MaxPerPen", 8,
                D("No more births when this many animals of the species (adults + young) are within PenRange.",
                    new AcceptableValueRange<int>(2, 50)));
            LovePoints = c.Bind(b, "LovePoints", 3,
                D("Successful courtship checks (one every ~30 s) needed for a pregnancy.",
                    new AcceptableValueRange<int>(1, 20)));
            PregnancyMinutes = c.Bind(b, "PregnancyMinutes", 8f,
                D("Minutes from pregnancy to birth.", new AcceptableValueRange<float>(0.5f, 240f)));
            GrowMinutes = c.Bind(b, "GrowUpMinutes", 30f,
                D("Minutes until a young animal grows up (into a male or female at random).",
                    new AcceptableValueRange<float>(1f, 600f)));

            TroughFeedRange = c.Bind(f, "TroughFeedRange", 6f,
                D("Animals within this distance (m) of a feeding trough eat from it.",
                    new AcceptableValueRange<float>(2f, 20f)));
            TroughLureRange = c.Bind(f, "TroughLureRange", 30f,
                D("Hungry, calm animals within this distance (m) walk to a trough that holds their food. 0 = no luring.",
                    new AcceptableValueRange<float>(0f, 80f)));
            FedMinutes = c.Bind(f, "FedMinutes", 10f,
                D("How long one meal keeps an animal fed.", new AcceptableValueRange<float>(1f, 120f)));
            TamingMultiplier = c.Bind(f, "TamingTimeMultiplier", 1f,
                D("Multiplies the taming time of every species (0.5 = twice as fast).",
                    new AcceptableValueRange<float>(0.05f, 10f)));
            EatFromGround = c.Bind(f, "PreyEatsFromGround", true,
                D("Shy animals (deer, rabbits, foxes …) also eat suitable food lying on the ground, like boars and wolves do in vanilla."));

            Temperament = c.Bind(m, "RealisticTemperament", true,

                D("Fighting animals behave like their real counterparts: brown bear, wild boar and badger leave you alone until you come too close, hurt them or their young (a mother keeps a much wider distance); wolves attack as a pack, a lone wolf only defends itself; the polar bear always hunts you. Off = they all attack on sight like vanilla monsters."));

            BreedingInfoInHover = c.Bind(m, "BreedingInfoInHover", true,
                "Hover text of an animal shows fed/pregnant/growth state.");
        }
    }
}
