using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace WildFauna
{
    internal enum Kind { Prey, Predator }
    internal enum Sex { Male = 1, Female = 2, Young = 3 }
    internal enum AntlerStyle { Keep, None, Palmate }
    internal enum TailStyle { None, Bushy }

    /// <summary>
    /// Social structure as in nature. Pack: the male spawns with his females and young (wolves, foxes).
    /// Matriarch: a female spawns with her young (and other females), adult males roam alone (bears, wild boar,
    /// deer, reindeer, badgers). Solitary: single adults, a female sometimes with young (hares, squirrels).
    /// </summary>
    internal enum Social { Pack, Matriarch, Solitary }

    /// <summary>Colour scheme of a coat; pattern strengths 0..1 are resolved by <see cref="CoatPainter"/>.</summary>
    internal class Coat
    {
        public Color Base, Light, Dark;
        /// <summary>How much of the vanilla texture's shading (fur strokes, folds) survives: 0 = flat colour.</summary>
        public float Detail = 0.9f;
        public float Belly, Chest, Muzzle, Legs, TailTip, EarTips, Mask, TailRings, Saddle, Stripes, Spots, LegsLight;
        /// <summary>Non-readable meshes: colour ramp from the blurred vanilla brightness instead of a tint (removes vanilla markings).</summary>
        public bool Gradient;
        /// <summary>Gradient recolour: how strongly the vanilla brightness spreads over the ramp (1 = Dark..Light, 0 = flat Base).</summary>
        public float Contrast = 1f;

        // ---- markings used by procedural bodies (BodyBuilder); positive = light, negative = dark unless noted
        public float Rump;            // rump patch (roe deer, reindeer, red deer)
        public float Mane;            // neck colour: + light (reindeer), - dark (red deer stag, moose)
        public float Cheeks, Chin;    // white cheeks/lips (fox), white chin
        public float EarBack;         // + dark ear backs (fox)
        public float EarInner = 0.5f; // light inner ear
        public float EarRim;          // + light ear rims
        public float FaceStripes;     // white head with a black stripe from the snout through each eye to the ear (badger)
        public float NoseDark = 1f;   // black nose pad
        public float Hoof;            // + dark hooves / claws
        public float TailUnder;       // + light underside of the tail (rabbit scut, deer)
        public float TailTop;         // + dark top of the tail (rabbit)
        public float EyeRing;         // + light ring around the eye (rabbit, hare)
        public float SockStart = 0.55f;   // where Legs/LegsLight begins along the leg (0 = top, 1 = toe)
        public float Ticking = 0.08f; // agouti grain strength
        public Color? Nose;           // nose colour override
        public Color? Iris;           // iris colour (default dark brown)
        public bool SlitPupil;        // vertical slit pupil (foxes)
        public float TearLine;        // + dark line from the inner eye corner down the muzzle (foxes)
        public float EyeLid = 0.75f;  // dark lid rim around the eye

        public Coat(Color baseCol, Color light, Color dark) { Base = baseCol; Light = light; Dark = dark; }
        public Coat Copy() => (Coat)MemberwiseClone();
        public Coat Tint(float value, float sat = 1f)
        {
            var c = Copy();
            c.Base = Adjust(Base, value, sat); c.Light = Adjust(Light, value, sat); c.Dark = Adjust(Dark, value, sat);
            return c;
        }
        private static Color Adjust(Color col, float v, float s)
        {
            Color.RGBToHSV(col, out var h, out var sa, out var va);
            return Color.HSVToRGB(h, Mathf.Clamp01(sa * s), Mathf.Clamp01(va * v));
        }
    }

    /// <summary>Per-bone change of proportions: Length scales the bone's offset from its parent (= the parent segment).</summary>
    internal struct BoneMod
    {
        public string Bone; public Vector3 Scale; public float Length;
        /// <summary>Extra rotation in the bone's own frame (Euler degrees) - on the wolf/deer/boar rigs z pitches the bone.</summary>
        public Vector3 Rot;
        public BoneMod Turned(float x, float y, float z) { var m = this; m.Rot = new Vector3(x, y, z); return m; }
        public BoneMod(string bone, float scale = 1f, float length = 1f) { Bone = bone; Scale = Vector3.one * scale; Length = length; }
        public BoneMod(string bone, Vector3 scale, float length = 1f) { Bone = bone; Scale = scale; Length = length; }
    }

    internal struct DropDef
    {
        public string Item; public int Min, Max; public float Chance;
        public DropDef(string item, int min, int max, float chance = 100f) { Item = item; Min = min; Max = max; Chance = chance; }
    }

    internal class SpeciesDef
    {
        public string Id, Base;
        public Kind Kind;
        public Heightmap.Biome Biome;
        public Heightmap.BiomeArea Area = Heightmap.BiomeArea.Everything;
        public float MinAlt = 1f, MaxAlt = 1000f;
        /// <summary>Also lives on the sea ice off its biome's coast (polar bear), see <see cref="IceSpawner"/>.</summary>
        public bool OnIce;
        public bool BeyondBudget;      // rare loners that the spawn budget (MaxWildAnimalsNearby) must not crowd out
        public bool InForest = true, OutsideForest = true, Day = true, Night = true;
        public float SpawnChance = 20f, SpawnInterval = 300f;
        public int MaxSpawned = 2;
        public int FemalesMin = 1, FemalesMax = 2, YoungMin, YoungMax = 1;   // family members besides the leader
        /// <summary>Who leads a world-spawned family (see <see cref="WildFauna.Social"/>).</summary>
        public Social Social = Social.Pack;
        public Sex Leader => Social == Social.Pack ? Sex.Male : Sex.Female;

        public float Health, FemaleHealth, YoungHealth;
        public float ScaleM = 1f, ScaleF = 0.9f, ScaleY = 0.45f;
        public float Speed = 1f;
        public float Damage = 1f;
        /// <summary>Fighting species: how they meet people (see <see cref="WildFauna.Temper"/>). ProvokeRange = how
        /// close a person may come (m), ProvokeRangeYoung = the same while young of the species are around (0 = no
        /// difference), ChaseRange = beyond it a provoked animal lets go, FleeHealth = health share below which it
        /// runs instead of fighting on.</summary>
        public Temper Temper = Temper.Defensive;
        public float ProvokeRange = 7f, ProvokeRangeYoung, ChaseRange = 25f, FleeHealth;
        public Pathfinding.AgentType? Agent;

        public Coat CoatM, CoatF, CoatY;
        public List<BoneMod> Bones = new List<BoneMod>();
        public List<BoneMod> BonesF = new List<BoneMod>();   // extra mods for females (on top of Bones)
        public AntlerStyle AntlersM = AntlerStyle.Keep, AntlersF = AntlerStyle.None;
        public float AntlerScale = 1f, AntlerScaleF = 0.65f;   // female antlers relative to the male's (reindeer)
        /// <summary>Hide all mesh parts except the main body (Bjørn: removes the spiky fur-tuft layers).</summary>
        public bool MainMeshOnly;
        /// <summary>Procedural ear tufts (red squirrel).</summary>
        public bool EarTufts;
        public bool NoTusks;
        /// <summary>Procedural body (replaces the vanilla mesh completely), per sex.</summary>
        public System.Func<Sex, BodyPlan> Body;
        public float TuskScaleF = 1f;
        public TailStyle Tail = TailStyle.None;
        public float TailSize = 1f;
        /// <summary>Hand-built models (assets): head enlargement of the young, own tail bones driven by a TailRig.</summary>
        public float YoungHead = 1.18f;
        public bool TailRig; public float TailRunLower = 60f;

        public string[] Diet;
        public float TamingMinutes = 30f;

        public List<DropDef> Drops = new List<DropDef>();      // everybody (adults)
        public List<DropDef> DropsM = new List<DropDef>();     // males only
        public List<DropDef> DropsF = new List<DropDef>();     // females only
        public List<DropDef> DropsY = new List<DropDef>();     // young

        // configuration
        public ConfigEntry<bool> Enabled;
        public ConfigEntry<float> ChanceCfg;
        public ConfigEntry<int> MaxCfg;

        public string Key => "wf_" + Id.ToLowerInvariant();
        public string PrefabName(Sex s) => "WF_" + Id + (s == Sex.Male ? "_M" : s == Sex.Female ? "_F" : "_Young");
        public Coat CoatFor(Sex s) => s == Sex.Male ? CoatM : s == Sex.Female ? (CoatF ?? CoatM) : (CoatY ?? CoatF ?? CoatM);
        public float ScaleFor(Sex s) => s == Sex.Male ? ScaleM : s == Sex.Female ? ScaleF : ScaleY;
        public float HealthFor(Sex s) => s == Sex.Male ? Health : s == Sex.Female ? FemaleHealth : YoungHealth;
    }

    internal static class Species
    {
        private static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        // Bone axes (checked on the vanilla rigs): Head x = height, y = snout length, z = width; Neck/Spine x = along the
        // bone; Tail y = length.
        // Biped-style rigs (wolf, deer, boar) share bone names.
        private static IEnumerable<BoneMod> Legs(float length, float scale = 1f)
        {
            foreach (var side in new[] { "L ", "R " })
                foreach (var b in new[] { "Calf", "HorseLink", "Foot", "Forearm", "Hand" })
                    yield return new BoneMod(side + b, scale, length);
        }
        /// <summary>Bjørn stands very wide (a fantasy bear): real bears carry their legs under the body. The two
        /// factors lift front and hind feet by the same amount, so the ground correction keeps all four on the ground.</summary>
        private static void NarrowBear(SpeciesDef d)
        {
            foreach (var s in new[] { "L", "R" })
            {
                d.Bones.Add(new BoneMod("Back_UpperLeg." + s, 1f, 0.5f));
                d.Bones.Add(new BoneMod("Front_UpperLeg." + s, 1f, 0.646f));
            }
        }

        private static IEnumerable<BoneMod> Ears(float scale)
        {
            yield return new BoneMod("L Ear", scale); yield return new BoneMod("R Ear", scale);
        }
        private static IEnumerable<BoneMod> HareEars(float scale)
        {
            yield return new BoneMod("Ear.l", scale); yield return new BoneMod("Ear.r", scale);
        }

        private static readonly string[] Grazer = { "Raspberry", "Blueberries", "Cloudberry", "Carrot", "Turnip", "Onion", "Dandelion", "Barley", "Flax", "WF_Hazelnuts" };
        private static readonly string[] Nibbler = { "Carrot", "Turnip", "Dandelion", "Raspberry", "Blueberries", "BeechSeeds", "Acorn", "BirchSeeds", "WF_Hazelnuts", "Barley" };
        private static readonly string[] Rooter = { "Mushroom", "MushroomYellow", "Raspberry", "Blueberries", "Carrot", "Turnip", "Onion", "Acorn", "BeechSeeds", "WF_Hazelnuts" };
        private static readonly string[] Gnawer = { "BirchSeeds", "BeechSeeds", "Acorn", "Carrot", "Turnip", "Dandelion", "WF_Hazelnuts", "Thistle" };
        private static readonly string[] Digger = { "Mushroom", "MushroomYellow", "Raspberry", "Blueberries", "Carrot", "Turnip", "Acorn", "BeechSeeds", "WF_Hazelnuts", "RawMeat", "NeckTail" };
        private static readonly string[] Omnivore = { "Honey", "Raspberry", "Blueberries", "Cloudberry", "RawMeat", "DeerMeat", "FishRaw", "WF_WildMeat", "WF_Hazelnuts" };
        private static readonly string[] SmallHunter = { "RawMeat", "DeerMeat", "NeckTail", "WF_WildMeat", "FishRaw", "Raspberry", "Blueberries" };
        private static readonly string[] BigHunter = { "RawMeat", "DeerMeat", "LoxMeat", "WF_WildMeat", "BjornMeat", "WolfMeat" };
        private static readonly string[] PolarHunter = { "FishRaw", "RawMeat", "DeerMeat", "WolfMeat", "LoxMeat", "SerpentMeat", "WF_WildMeat" };

        internal static readonly List<SpeciesDef> All = Build();

        // Sizes: real shoulder heights relative to the vanilla rigs (player ~1.8 m; vanilla deer ≈ red deer size,
        // vanilla wolf ~1.45× a real wolf, Bjørn a fantasy bear ~2× a real brown bear).
        // Balance: every species stays within its biome's vanilla tier (no later-biome meat/hides/materials, no
        // animal that vanilla introduces later - e.g. the hare is Mistlands, the moose Deep North).
        private static List<SpeciesDef> Build()
        {
            var list = new List<SpeciesDef>();

            // ---------------------------------------------------------------- Brown bear (Black Forest)
            // Eurasian brown bear (researched): shoulder 0.9-1.5 m, head-body 1.6-2.5 m; muscular shoulder hump,
            // broad head with a dished face, small round ears, tail hidden in the fur, even chocolate-brown coat with
            // darker legs. A real bear, clearly smaller and plainer than Valheim's fantasy Bjørn. Sow with 1-2 cubs.
            var bear = new SpeciesDef
            {
                Id = "BrownBear", Base = "Bjorn", Kind = Kind.Predator, Biome = Heightmap.Biome.BlackForest,
                Social = Social.Matriarch, SpawnChance = 8f, SpawnInterval = 600f, MaxSpawned = 1, BeyondBudget = true,
                FemalesMin = 0, FemalesMax = 0, YoungMin = 1, YoungMax = 2,
                Health = 340f, FemaleHealth = 260f, YoungHealth = 45f,
                ScaleM = 0.56f, ScaleF = 0.48f, ScaleY = 0.22f, Speed = 1f, Damage = 0.8f,
                CoatM = new Coat(C(96, 66, 42), C(132, 100, 70), C(48, 34, 24))
                { Legs = 0.75f, SockStart = 0.35f, Belly = -0.3f, Muzzle = 0.45f, EarTips = 0.2f, Hoof = 0.6f, Detail = 0.8f, Ticking = 0.06f, Nose = C(30, 24, 20) },
                Body = Bodies.BrownBear, Diet = Omnivore, TamingMinutes = 50f,
                // avoids people; attacks when surprised at close range, when hurt, and above all a she-bear with cubs
                Temper = Temper.Defensive, ProvokeRange = 8f, ProvokeRangeYoung = 16f, ChaseRange = 28f,
            };
            NarrowBear(bear);
            bear.CoatF = bear.CoatM.Tint(1.08f, 0.92f);
            bear.CoatY = bear.CoatM.Tint(1.12f, 0.88f);
            bear.Drops.Add(new DropDef("BjornMeat", 2, 3));
            bear.DropsM.Add(new DropDef("WF_BearHide", 1, 2));
            bear.DropsF.Add(new DropDef("WF_BearHide", 1, 1));
            bear.DropsM.Add(new DropDef("WF_TrophyBrownBear", 1, 1, 15f));
            bear.DropsY.Add(new DropDef("BjornMeat", 0, 1));
            list.Add(bear);

            // ---------------------------------------------------------------- Polar bear (Deep North, land and sea ice)
            // Shoulder 1.3-1.6 m: long neck, small narrow head with a Roman nose, no hump (hindquarters as high as
            // the shoulders), tiny ears, cream-white coat, black nose and claws. Sow with cubs, males alone.
            var pbear = new SpeciesDef
            {
                Id = "PolarBear", Base = "Bjorn", Kind = Kind.Predator, Biome = Heightmap.Biome.DeepNorth, OnIce = true,
                Social = Social.Matriarch, SpawnChance = 6f, SpawnInterval = 600f, MaxSpawned = 1, BeyondBudget = true,
                FemalesMin = 0, FemalesMax = 0, YoungMin = 1, YoungMax = 2,
                Health = 440f, FemaleHealth = 340f, YoungHealth = 60f,
                ScaleM = 0.66f, ScaleF = 0.56f, ScaleY = 0.24f, Speed = 1.05f, Damage = 1.1f,
                CoatM = new Coat(C(236, 230, 212), C(248, 246, 238), C(196, 184, 152))
                { Saddle = 0.25f, Belly = 0.2f, Hoof = 0.45f, NoseDark = 1f, Nose = C(18, 16, 16), EarInner = 0.1f, Detail = 0.6f, Ticking = 0.04f },
                Body = Bodies.PolarBear, Diet = PolarHunter, TamingMinutes = 60f,
                Temper = Temper.Hunter,       // the one bear that hunts people: always attacks, no fear of fire
            };
            NarrowBear(pbear);
            pbear.CoatF = pbear.CoatM.Tint(1.01f, 0.9f);
            pbear.CoatY = pbear.CoatM.Tint(1.02f, 0.6f);
            pbear.Bones.Add(new BoneMod("Neck", 1f, 1.25f));        // long neck
            pbear.Bones.Add(new BoneMod("Head", 1f, 1.3f));
            pbear.Bones.Add(new BoneMod("Spine_02", 1f, 1.1f));     // long body
            pbear.Drops.Add(new DropDef("BjornMeat", 3, 4));
            pbear.DropsM.Add(new DropDef("WF_PolarBearHide", 1, 2));
            pbear.DropsF.Add(new DropDef("WF_PolarBearHide", 1, 1));
            pbear.DropsM.Add(new DropDef("WF_TrophyPolarBear", 1, 1, 15f));
            pbear.DropsY.Add(new DropDef("BjornMeat", 0, 1));
            list.Add(pbear);

            // ---------------------------------------------------------------- Red fox (Meadows)
            // Shoulder 35-40 cm, head-body 70-90 cm, tail 0.7× body (bushy, white tip); slender, long pointed snout,
            // big black-backed ears, white cheeks/chin/chest, black stockings. Pair with kits.
            var fox = new SpeciesDef
            {
                Id = "Fox", Base = "Wolf", Kind = Kind.Prey, Biome = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest,
                SpawnChance = 18f, MaxSpawned = 2, FemalesMin = 0, FemalesMax = 1, YoungMin = 0, YoungMax = 2,
                Health = 18f, FemaleHealth = 15f, YoungHealth = 5f,
                ScaleM = 0.4f, ScaleF = 0.37f, ScaleY = 0.2f, Speed = 1.05f,
                CoatM = new Coat(C(196, 98, 43), C(242, 238, 230), C(34, 28, 25))
                { Belly = 0.85f, Chest = 1f, Cheeks = 1f, Chin = 1f, EarBack = 1f, Legs = 0.95f, SockStart = 0.45f, TailTip = 1f, EarInner = 0.7f, Detail = 0.8f,
                  Iris = C(196, 138, 46), SlitPupil = true, TearLine = 0.7f },
                Body = Bodies.Fox, Diet = SmallHunter, TamingMinutes = 25f,
            };
            fox.CoatF = fox.CoatM.Tint(1.04f, 0.92f);
            fox.CoatY = fox.CoatM.Tint(0.8f, 0.7f); fox.CoatY.Legs = 0.5f; fox.CoatY.TailTip = 0.5f;
            fox.Bones.AddRange(Legs(0.86f));
            foreach (var b in new[] { "L Thigh", "R Thigh" }) fox.Bones.Add(new BoneMod(b, 1f, 0.8f));
            foreach (var b in new[] { "L UpperArm", "R UpperArm" }) fox.Bones.Add(new BoneMod(b, 1f, 0.66f));   // narrow build: legs closer together than the wolf's
            fox.Drops.Add(new DropDef("WF_WildMeat", 1, 1));
            fox.Drops.Add(new DropDef("WF_FoxHide", 1, 1));
            fox.DropsM.Add(new DropDef("WF_TrophyFox", 1, 1, 10f));
            list.Add(fox);

            // ---------------------------------------------------------------- Arctic fox (Mountain, Deep North)
            // Shoulder 25-30 cm; compact, short legs and muzzle, small round ears, very bushy tail, white winter coat
            // (the Mountains are snow country). Kits are grey-brown.
            var afox = new SpeciesDef
            {
                Id = "ArcticFox", Base = "Wolf", Kind = Kind.Prey, Biome = Heightmap.Biome.Mountain | Heightmap.Biome.DeepNorth,
                SpawnChance = 15f, MaxSpawned = 2, FemalesMin = 0, FemalesMax = 1, YoungMin = 0, YoungMax = 2,
                Health = 40f, FemaleHealth = 34f, YoungHealth = 10f,
                ScaleM = 0.32f, ScaleF = 0.3f, ScaleY = 0.18f, Speed = 1.05f,
                CoatM = new Coat(C(238, 238, 234), C(250, 250, 248), C(170, 172, 178))
                { Belly = 0.3f, EarInner = 0.3f, Nose = C(28, 26, 26), Detail = 0.5f, Ticking = 0.03f, Iris = C(150, 108, 52), SlitPupil = true },
                Body = Bodies.ArcticFox, Diet = SmallHunter, TamingMinutes = 30f,
            };
            afox.CoatY = new Coat(C(120, 104, 90), C(200, 190, 176), C(70, 62, 56)) { Belly = 0.6f, Detail = 0.7f };
            afox.Bones.AddRange(Legs(0.72f));
            foreach (var b in new[] { "L Thigh", "R Thigh" }) afox.Bones.Add(new BoneMod(b, 1f, 0.8f));
            foreach (var b in new[] { "L UpperArm", "R UpperArm" }) afox.Bones.Add(new BoneMod(b, 1f, 0.66f));   // narrow build
            afox.Drops.Add(new DropDef("WolfMeat", 1, 1));
            afox.Drops.Add(new DropDef("WF_ArcticFoxHide", 1, 1));
            afox.DropsM.Add(new DropDef("WF_TrophyArcticFox", 1, 1, 10f));
            list.Add(afox);

            // ---------------------------------------------------------------- Roe deer: buck / doe / fawn (Meadows)
            // Europe's small deer, shoulder 63-83 cm (vanilla deer ≈ red deer size): foxy red summer coat, black nose
            // with white chin, white rump patch, big ears, short three-tined antlers, spotted fawns. Does with fawns,
            // bucks alone. Vanilla deer body, re-proportioned and re-coloured.
            var deer = new SpeciesDef
            {
                Id = "Deer", Base = "Deer", Kind = Kind.Prey, Biome = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest,
                Social = Social.Matriarch, SpawnChance = 20f, MaxSpawned = 2, FemalesMin = 0, FemalesMax = 1, YoungMin = 1, YoungMax = 2,
                Health = 20f, FemaleHealth = 16f, YoungHealth = 5f,
                ScaleM = 0.58f, ScaleF = 0.55f, ScaleY = 0.3f, Speed = 1.05f,
                CoatM = new Coat(C(166, 88, 46), C(236, 228, 212), C(58, 40, 28))
                { Belly = 0.55f, Muzzle = 0.7f, TailTip = 1f, Chest = 0.15f, Detail = 0.85f },
                AntlersM = AntlerStyle.Keep, AntlersF = AntlerStyle.None, AntlerScale = 0.7f,
                Diet = Grazer, TamingMinutes = 25f,
            };
            deer.CoatF = deer.CoatM.Tint(1.05f, 0.92f);
            deer.CoatY = deer.CoatM.Tint(1.02f, 1f);
            deer.CoatY.Spots = 1f;
            deer.Bones.AddRange(Ears(1.25f));
            deer.Bones.Add(new BoneMod("Head", new Vector3(1f, 0.88f, 1f)));   // short face
            deer.Bones.Add(new BoneMod("Neck1", 1f, 0.9f));
            deer.BonesF.Add(new BoneMod("Neck", 0.95f));
            deer.Drops.Add(new DropDef("DeerMeat", 1, 1));
            deer.DropsM.Add(new DropDef("WF_StagHide", 1, 1));
            deer.DropsF.Add(new DropDef("DeerHide", 1, 1));
            deer.DropsM.Add(new DropDef("WF_TrophyStag", 1, 1, 12f));
            deer.DropsY.Add(new DropDef("DeerMeat", 0, 1));
            list.Add(deer);

            // ---------------------------------------------------------------- Red deer (Black Forest)
            // Shoulder 95-130 cm (the vanilla deer's size class): red-brown with a dark neck mane on stags, buff rump,
            // big many-tined antlers. Hinds in groups with calves, stags apart.
            var red = new SpeciesDef
            {
                Id = "RedDeer", Base = "Deer", Kind = Kind.Prey, Biome = Heightmap.Biome.BlackForest,
                Social = Social.Matriarch, SpawnChance = 14f, MaxSpawned = 2, FemalesMin = 1, FemalesMax = 3, YoungMin = 0, YoungMax = 2,
                Health = 60f, FemaleHealth = 45f, YoungHealth = 12f,
                ScaleM = 1.06f, ScaleF = 0.92f, ScaleY = 0.5f, Speed = 1.05f,
                CoatM = new Coat(C(140, 66, 38), C(210, 172, 128), C(62, 36, 24))
                { Belly = 0.5f, Saddle = 0.25f, TailTip = 0.7f, Chest = -0.6f, Detail = 0.9f },   // negative chest = dark mane
                AntlersM = AntlerStyle.Keep, AntlersF = AntlerStyle.None, AntlerScale = 1.3f,
                Diet = Grazer, TamingMinutes = 35f,
            };
            red.CoatF = red.CoatM.Tint(1.1f, 0.85f); red.CoatF.Chest = 0f;
            red.CoatY = red.CoatM.Tint(1.12f, 0.95f); red.CoatY.Chest = 0f; red.CoatY.Spots = 0.8f;
            red.Bones.Add(new BoneMod("Neck", new Vector3(1f, 1.15f, 1.15f)));
            red.Drops.Add(new DropDef("DeerMeat", 2, 3));
            red.Drops.Add(new DropDef("WF_RedDeerHide", 1, 1));
            red.DropsM.Add(new DropDef("WF_TrophyRedDeer", 1, 1, 12f));
            red.DropsY.Add(new DropDef("DeerMeat", 0, 1));
            list.Add(red);

            // ---------------------------------------------------------------- Eurasian beaver (Swamp, Black Forest waters)
            // Replaces the moose: Valheim 1.0 has its own moose in the Deep North, so an early-biome moose would
            // spoil progression. Beaver (researched): head-body 74-100 cm, shoulder ~30 cm, pear-shaped, small head and
            // ears, short legs with webbed hind feet, flat scaly paddle tail; chestnut coat. Lives in families by water.
            var beaver = new SpeciesDef
            {
                Id = "Beaver", Base = "Boar", Kind = Kind.Prey, Biome = Heightmap.Biome.Swamp | Heightmap.Biome.BlackForest,
                MaxAlt = 8f, Social = Social.Pack, SpawnChance = 12f, MaxSpawned = 2, FemalesMin = 0, FemalesMax = 1, YoungMin = 0, YoungMax = 2,
                Health = 45f, FemaleHealth = 40f, YoungHealth = 10f,
                ScaleM = 0.7f, ScaleF = 0.67f, ScaleY = 0.34f, Speed = 0.75f,
                CoatM = new Coat(C(104, 70, 44), C(140, 110, 82), C(46, 44, 42))
                { Belly = 0.35f, TailTop = 1f, TailUnder = -1f, Hoof = 0.8f, Muzzle = 0.2f, Detail = 0.8f, Nose = C(36, 30, 28) },
                Body = Bodies.Beaver, Diet = Gnawer, TamingMinutes = 25f,
            };
            beaver.CoatF = beaver.CoatM.Tint(1.04f, 0.95f);
            beaver.CoatY = beaver.CoatM.Tint(1.08f, 0.9f);
            foreach (var side in new[] { "L ", "R " })
                foreach (var b in new[] { "UpperArm", "Forearm", "Hand", "Calf", "HorseLink", "Foot" })
                    beaver.Bones.Add(new BoneMod(side + b, 1f, 0.58f));     // very short legs
            beaver.Drops.Add(new DropDef("WF_WildMeat", 1, 2));
            beaver.Drops.Add(new DropDef("WF_BeaverPelt", 1, 1));
            beaver.DropsM.Add(new DropDef("WF_TrophyBeaver", 1, 1, 10f));
            list.Add(beaver);

            // ---------------------------------------------------------------- Reindeer (Black Forest, Mountain, Deep North)
            // Shoulder 90-125 cm: stocky with short legs, broad hairy muzzle, small ears, white neck mane, belly and
            // rump, dark legs, big hooves. The only deer where cows carry antlers too. Herds of cows with calves.
            var rein = new SpeciesDef
            {
                Id = "Reindeer", Base = "Deer", Kind = Kind.Prey, Biome = Heightmap.Biome.BlackForest | Heightmap.Biome.Mountain | Heightmap.Biome.DeepNorth,
                Social = Social.Matriarch, SpawnChance = 12f, SpawnInterval = 450f, MaxSpawned = 2,
                FemalesMin = 2, FemalesMax = 4, YoungMin = 1, YoungMax = 3,
                Health = 90f, FemaleHealth = 70f, YoungHealth = 15f,
                ScaleM = 0.88f, ScaleF = 0.78f, ScaleY = 0.42f, Speed = 1f,
                CoatM = new Coat(C(138, 126, 112), C(232, 226, 212), C(62, 53, 46))
                { Mane = 1f, Belly = 0.9f, Rump = 0.9f, TailUnder = 1f, Legs = 0.75f, SockStart = 0.4f, Muzzle = -0.35f, Hoof = 1f, Chest = 0.6f, Detail = 0.85f },
                // own reindeer antlers, part of the model (on their own bone); the vanilla deer antlers are hidden
                AntlersM = AntlerStyle.None, AntlersF = AntlerStyle.None, AntlerScaleF = 0.6f,
                Body = Bodies.Reindeer, Diet = Grazer, TamingMinutes = 18f,
            };
            rein.CoatF = rein.CoatM.Tint(1.05f, 0.85f);
            rein.CoatY = new Coat(C(120, 92, 66), C(190, 172, 146), C(66, 50, 36)) { Belly = 0.6f, Legs = 0.4f, Hoof = 1f, Detail = 0.85f };
            rein.Bones.AddRange(Legs(0.84f));                                           // short legs
            // shorter neck than the red-deer rig, carried low and forward (the head barely above the withers); the head
            // bone is turned back up so the animations keep their look direction
            rein.Bones.Add(new BoneMod("Neck", 1f, 0.85f).Turned(0f, 0f, -28f)); rein.Bones.Add(new BoneMod("Neck1", 1f, 0.78f));
            rein.Bones.Add(new BoneMod("Head").Turned(0f, 0f, 16f));
            rein.Drops.Add(new DropDef("DeerMeat", 2, 3));
            rein.Drops.Add(new DropDef("WF_ReindeerHide", 1, 1));
            rein.DropsM.Add(new DropDef("WF_TrophyReindeer", 1, 1, 12f));
            rein.DropsY.Add(new DropDef("DeerMeat", 0, 1));
            list.Add(rein);

            // ---------------------------------------------------------------- Wild boar (Black Forest)
            // Shoulder 75-95 cm, the same species as Valheim's meadow boar: here the old, dark forest boars - sounders
            // of sows with striped piglets, adult boars alone.
            var boar = new SpeciesDef
            {
                Id = "WildBoar", Base = "Boar", Kind = Kind.Predator, Biome = Heightmap.Biome.BlackForest,
                Social = Social.Matriarch, SpawnChance = 14f, MaxSpawned = 2, FemalesMin = 1, FemalesMax = 2, YoungMin = 2, YoungMax = 4,
                Health = 130f, FemaleHealth = 95f, YoungHealth = 18f,
                ScaleM = 1.15f, ScaleF = 1f, ScaleY = 0.45f, Speed = 1.05f, Damage = 2.4f, TuskScaleF = 0.45f,
                CoatM = new Coat(C(76, 64, 54), C(118, 104, 90), C(36, 30, 26)) { Saddle = 0.9f, Belly = 0.3f, Legs = 0.6f, Detail = 1f },
                Diet = Rooter, TamingMinutes = 35f,
                // charges when you come too close or wound it; a sow with piglets much sooner
                Temper = Temper.Defensive, ProvokeRange = 6f, ProvokeRangeYoung = 11f, ChaseRange = 20f,
            };
            boar.CoatF = boar.CoatM.Tint(1.12f, 0.9f);
            boar.CoatY = new Coat(C(150, 104, 66), C(212, 180, 130), C(70, 48, 32)) { Stripes = 1f, Detail = 0.7f };   // striped boarlets
            boar.Bones.Add(new BoneMod("Spine2", new Vector3(1f, 1.15f, 1.08f)));
            boar.Bones.Add(new BoneMod("Head", new Vector3(1f, 1.12f, 0.95f)));   // long wedge-shaped snout
            boar.Drops.Add(new DropDef("RawMeat", 2, 3));
            boar.Drops.Add(new DropDef("WF_BoarHide", 1, 1));
            boar.DropsM.Add(new DropDef("WF_TrophyWildBoar", 1, 1, 12f));
            boar.DropsY.Add(new DropDef("RawMeat", 0, 1));
            list.Add(boar);

            // ---------------------------------------------------------------- European rabbit (Meadows)
            // Not a hare: Valheim's hare is a Mistlands animal, so the Meadows get the small wild rabbit with its own
            // procedural body (hare rig only for the hopping animations). Researched: head-body ~40 cm, ears 6.5-8 cm
            // (about head length, no black tips), short hind legs, crouched rounded build, grey-brown agouti back,
            // pale belly, tail dark on top with a bright white scut. Lives in warrens: a buck with his does.
            var rab = new SpeciesDef
            {
                Id = "Rabbit", Base = "Hare", Kind = Kind.Prey, Biome = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest,
                Social = Social.Pack, SpawnChance = 22f, MaxSpawned = 3, FemalesMin = 1, FemalesMax = 2, YoungMin = 0, YoungMax = 2,
                Health = 6f, FemaleHealth = 6f, YoungHealth = 2f,
                ScaleM = 0.4f, ScaleF = 0.4f, ScaleY = 0.24f, Speed = 0.95f,
                CoatM = new Coat(C(139, 118, 96), C(222, 214, 200), C(66, 54, 44))
                {
                    Belly = 0.75f, Chest = 0.3f, Chin = 0.6f, TailUnder = 1f, TailTop = 0.85f, EyeRing = 0.35f, EarTips = 0.2f,
                    EarInner = 0.35f, Muzzle = 0.15f, NoseDark = 0.5f, Nose = C(122, 92, 82), Ticking = 0.14f, Detail = 0.85f,
                },
                Body = Bodies.Rabbit, Diet = Nibbler, TamingMinutes = 12f,
            };
            rab.CoatF = rab.CoatM.Tint(1.04f, 0.95f);
            rab.CoatY = rab.CoatM.Tint(1.06f, 0.9f);
            // compact rabbit instead of the tall Mistlands hare: shorter back and neck
            rab.Bones.Add(new BoneMod("Spine1", 1f, 0.85f)); rab.Bones.Add(new BoneMod("Spine2", 1f, 0.8f));
            rab.Bones.Add(new BoneMod("Neck", 1f, 0.85f)); rab.Bones.Add(new BoneMod("Head", 1f, 0.9f));
            rab.Drops.Add(new DropDef("WF_WildMeat", 1, 1));
            rab.Drops.Add(new DropDef("WF_RabbitHide", 1, 1));
            rab.DropsM.Add(new DropDef("WF_TrophyRabbit", 1, 1, 10f));
            list.Add(rab);

            // ---------------------------------------------------------------- Timber wolf (Plains)
            var wolf = new SpeciesDef
            {
                Id = "TimberWolf", Base = "Wolf", Kind = Kind.Predator, Biome = Heightmap.Biome.Plains,
                SpawnChance = 12f, MaxSpawned = 2, FemalesMin = 1, FemalesMax = 2, YoungMin = 0, YoungMax = 1,
                Health = 170f, FemaleHealth = 140f, YoungHealth = 30f,
                ScaleM = 1.08f, ScaleF = 0.98f, ScaleY = 0.48f, Speed = 1.05f, Damage = 1.7f,
                CoatM = new Coat(C(128, 112, 92), C(214, 204, 186), C(50, 44, 38))
                { Saddle = 1f, Belly = 0.8f, Chest = 0.6f, Muzzle = 0.7f, TailTip = -0.8f, Detail = 0.95f },
                Diet = BigHunter, TamingMinutes = 40f,
                // a pack attacks, a lone wolf keeps away and only defends itself; hurt wolves break off
                Temper = Temper.Pack, ProvokeRange = 5f, ChaseRange = 32f, FleeHealth = 0.3f,
            };
            wolf.CoatF = wolf.CoatM.Tint(1.1f, 0.85f);
            wolf.CoatY = wolf.CoatM.Tint(0.8f, 0.8f); wolf.CoatY.Saddle = 0.3f;
            wolf.Bones.Add(new BoneMod("Spine2", new Vector3(1f, 1.1f, 1.05f)));   // heavy shoulders
            wolf.Bones.Add(new BoneMod("Neck", new Vector3(1f, 1.1f, 1.12f)));
            wolf.Drops.Add(new DropDef("WolfMeat", 1, 2));
            wolf.Drops.Add(new DropDef("WF_TimberWolfHide", 1, 1));
            wolf.DropsM.Add(new DropDef("WF_TrophyTimberWolf", 1, 1, 12f));
            list.Add(wolf);

            // ---------------------------------------------------------------- Red squirrel (Meadows, forest)
            // Head-body 19-25 cm, tail 15-20 cm and very bushy (held up over the back at rest, streaming when it
            // runs), round head with big eyes, small ears with long dark tufts, slim body, chestnut back with a sharp
            // cream belly. Own body on the hare rig plus own tail bones. Solitary, eats nuts and seeds.
            var sq = new SpeciesDef
            {
                Id = "Squirrel", Base = "Hare", Kind = Kind.Prey, Biome = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest,
                OutsideForest = false, Social = Social.Solitary, SpawnChance = 20f, MaxSpawned = 2, FemalesMin = 0, FemalesMax = 0, YoungMin = 0, YoungMax = 2,
                Health = 5f, FemaleHealth = 5f, YoungHealth = 2f,
                ScaleM = 0.25f, ScaleF = 0.25f, ScaleY = 0.15f, Speed = 1.05f,
                CoatM = new Coat(C(170, 72, 32), C(242, 232, 214), C(86, 38, 20))
                { Belly = 1f, Chest = 1f, Chin = 0.9f, EyeRing = 0.3f, EarInner = 0.2f, Muzzle = 0.1f, Detail = 0.7f, Ticking = 0.05f, Nose = C(60, 34, 26) },
                Body = Bodies.Squirrel, Diet = Nibbler, TamingMinutes = 10f,
                TailRig = true, TailRunLower = 65f,       // the plume stands up at rest and streams behind when it runs
            };
            sq.CoatF = sq.CoatM.Tint(1.04f, 0.95f);
            sq.CoatY = sq.CoatM.Tint(1.06f, 0.9f);
            sq.Bones.Add(new BoneMod("Spine1", 1f, 0.88f)); sq.Bones.Add(new BoneMod("Spine2", 1f, 0.85f));
            sq.Bones.Add(new BoneMod("Neck", 1f, 0.8f));
            foreach (var s in new[] { "l", "r" })
            {
                sq.Bones.Add(new BoneMod("BackLowerLeg." + s, 1f, 0.9f));
                sq.Bones.Add(new BoneMod("FrontLowerLeg." + s, 1f, 1.05f));          // slender forelegs (it holds food in them)
            }
            sq.Drops.Add(new DropDef("WF_Hazelnuts", 1, 3));
            sq.Drops.Add(new DropDef("LeatherScraps", 1, 1));
            sq.DropsY.Add(new DropDef("WF_Hazelnuts", 0, 1));
            list.Add(sq);

            // ---------------------------------------------------------------- European badger (Meadows forest edges, nocturnal)
            // Replaces the raccoon (an American species, not native to Scandinavia). Researched: head-body 56-90 cm,
            // shoulder 25-30 cm, low wedge-shaped body widest at the hips, short neck, small head with a long pointed
            // snout, short legs with long digging claws, short tail; grizzled silver-grey back and flanks, black belly,
            // chest and legs, white head with a black stripe from the snout through each eye to the ear, white ear tips.
            // Clans in setts, mostly nocturnal. Like Valheim's boar it stands its ground when cornered.
            var badger = new SpeciesDef
            {
                Id = "Badger", Base = "Boar", Kind = Kind.Predator, Biome = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest,
                OutsideForest = false, Day = false,   // nocturnal
                Social = Social.Matriarch, SpawnChance = 14f, MaxSpawned = 2, FemalesMin = 0, FemalesMax = 1, YoungMin = 1, YoungMax = 3,
                Health = 22f, FemaleHealth = 20f, YoungHealth = 5f,
                ScaleM = 0.55f, ScaleF = 0.52f, ScaleY = 0.27f, Speed = 0.8f, Damage = 0.9f,   // ~ a vanilla boar's gore
                CoatM = new Coat(C(130, 130, 136), C(238, 238, 236), C(22, 21, 22))
                {
                    FaceStripes = 1f, Belly = -1f, Chest = -1f, Legs = 1f, SockStart = 0f, EarTips = -1f, EarBack = 1f, EarInner = 0f,
                    Chin = 0.6f, TailUnder = 0.6f, Hoof = 0.7f, Nose = C(20, 18, 18), Detail = 0.85f, Ticking = 0.24f,
                },
                Body = Bodies.Badger, Diet = Digger, TamingMinutes = 22f,
                // shy; bites only when cornered or hurt and runs when it gets the worst of it
                Temper = Temper.Defensive, ProvokeRange = 3f, ProvokeRangeYoung = 5f, ChaseRange = 10f, FleeHealth = 0.5f,
            };
            badger.CoatF = badger.CoatM.Tint(1.03f, 1f);
            badger.CoatY = badger.CoatM.Tint(1.05f, 0.9f);
            foreach (var side in new[] { "L ", "R " })
                foreach (var b in new[] { "UpperArm", "Forearm", "Hand", "Calf", "HorseLink", "Foot" })
                    badger.Bones.Add(new BoneMod(side + b, 1f, 0.6f));     // short legs
            badger.Drops.Add(new DropDef("WF_WildMeat", 1, 1));
            badger.Drops.Add(new DropDef("WF_BadgerPelt", 1, 1));
            badger.DropsM.Add(new DropDef("WF_TrophyBadger", 1, 1, 10f));
            list.Add(badger);

            foreach (var s in list)
                if (s.FemaleHealth <= 0f) s.FemaleHealth = s.Health;
            return list;
        }

        internal static SpeciesDef Get(string id) => All.Find(s => s.Id == id);

        internal static void BindConfig(ConfigFile c)
        {
            foreach (var s in All)
            {
                string sec = "Species - " + s.Id;
                s.Enabled = c.Bind(sec, "Enabled", true, Cfg.D("Spawn this species in the world (prefabs always exist so saved animals keep working)."));
                s.ChanceCfg = c.Bind(sec, "SpawnChance", s.SpawnChance,
                    Cfg.D("Spawn chance (%) per spawn check (every " + s.SpawnInterval + " s per area).",
                        new AcceptableValueRange<float>(0f, 100f)));
                s.MaxCfg = c.Bind(sec, "MaxFamilies", s.MaxSpawned,
                    Cfg.D("Maximum number of family leaders (and of lone males) the spawner keeps around.", new AcceptableValueRange<int>(0, 10)));
            }
        }
    }
}
