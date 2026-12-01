# WildFauna – developer notes

Wildlife mod for Valheim (BepInEx + Jötunn, netstandard2.1). Player-facing description: `package/README.md`;
overview and how to contribute: `README.md`.

**Clean-room rule:** the feature set was inspired by an existing animal mod, known only from its public description.
Nothing from that mod or any other (models, textures, code, config, data tables) may be used or looked at. All
visuals are own models built in this repository (`art/`) or derived at runtime from vanilla Valheim prefabs.

## Build / test

```
dotnet build -c Release            # bin\WildFauna.dll + bin\WildFauna-<ver>.zip, copies into Gale profiles that already contain it
tools\run-test.ps1 [-Mode all|photos|behaviour|death|family|trophy|temper|ice|soak|perf|join|rejoin|gallery|rig|parts] [-Only Fox,Beaver]
tools\server-test.ps1 -Action start|stop|status [-Fresh]     # own dedicated server (port 2476) for -Mode join / rejoin
tools\net-test.ps1                                           # the whole multiplayer check: join, save, restart, rejoin, client without the mod
tools\run-test.ps1 -Mode behaviour -FullTestbed              # next to every other mod of the Testbed profile (copies)
```

`run-test.ps1` builds the test harness (`tools/TestHarness`, never shipped), assembles a throwaway profile in
`%TEMP%\wildfauna-test` (BepInEx core + Jötunn from the Testbed profile), starts Valheim windowed with its own
`-savedir`, and the harness then creates a test character/world, photographs every animal (side, front, head),
every piece and an icon sheet, runs a breeding/family test with shortened timers and quits. Output (jpg/png +
`report.txt` + `LogOutput.log`) lands in `%TEMP%\wildfauna-test\out-*`. The script refuses to run while any
`valheim.exe` is running and only ever stops its own PID.

Harness notes: the test character is created with `m_firstSpawn = false` (no intro text), the harness unpauses the
game when it loses focus, photos are taken in a frozen "studio" 22 m above the ground in front of a dark backdrop
(AI, physics and structural integrity off; the row ends with the vanilla base animal for colour/size comparison;
shots: side, front, head, rear, rest pose with the animator off, running pose via `forward_speed`), the test player
stands between the two behaviour groups so their ZDOs stay owned and simulated, and `report.txt` logs
fed/alerted/love/pregnant per female every 10 s. Other modes: `death` (kills one male per species, checks the
ragdoll), `family` (world-spawn style family per species), `trophy` (all trophies on wall stands and on the ground),
`rig` (bone hierarchy, mesh thickness per bone, death effects of vanilla prefabs → `rig_*.txt`), `parts`.

## Source map

| File | Purpose |
|---|---|
| `Plugin.cs` | entry point, global config (`Cfg`) |
| `Species.cs` | species table: base creature, biome, stats, coat, bone mods, antlers/tail, diet, drops, spawn |
| `FaunaCreatures.cs` | builds `WF_<Id>_M/_F/_Young` prefabs: stats, AI swap, Tameable, FaunaLife, Growup, drops, spawns, looks |
| `CoatPainter.cs` | procedural coat textures (skins the mesh to rest pose, region masks from bone weights/normals, rasterises in UV space) |
| `Sculpt.cs` | `FaunaSculpt`: per-bone length/scale applied after the Animator every frame, ground correction |
| `BodyPlan.cs` | data model of procedural bodies (`Prof` cross-sections, legs, tufts) + `RigMap` (which vanilla bones play which role) |
| `Bodies.cs` | body plans per species (rabbit, squirrel, foxes, badger, bears, reindeer, beaver) |
| `BodyBuilder.cs` | builds a procedural skinned body + fur atlas on a vanilla rig, own tail bones, ragdoll copy, trophy head mesh |
| `BodySkin.cs` | one continuous skin: distance fields per part, smooth union, surface nets, decimation, UVs/weights/occlusion |
| `Noise.cs` | managed thread-safe Perlin noise for the body/texture code |
| `BodyCache.cs` | disk cache of generated bodies (`BepInEx/cache/WildFauna`, key = assembly id + creature + rig rest pose) |
| `BoneScaleGuard.cs` | resets animated bone scales to the rest pose (procedural bodies) |
| `TailRig.cs` | drives own tail bones (squirrel plume up at rest, lowered when running) |
| `TrophyMount.cs` | turns a procedural trophy head out of the wall on item stands |
| `Parts.cs` | procedural meshes: palmate antlers, bushy tail, ear tufts, antler/fur textures (vanilla-body species) |
| `FaunaAI.cs` | `FaunaAI : AnimalAI` + `BaseAI.IdleMovement` prefix: young follow mother, foraging, trough luring, tamed stay home |
| `FaunaLife.cs` | feeding state, domestication of shy animals, courtship/pregnancy/birth, family spawn, hover info |
| `FaunaTrough.cs` | feeding trough container logic (RPC `WF_Eat` to the owner) |
| `FaunaItems.cs` | meats, cooked meats, hazelnuts, soups, hides, trophies, cooking conversions, tannery recipes |
| `FaunaPieces.cs` | tannery (CraftingStation, procedural frame/tub), feeding trough (Container), rugs |
| `TailPose.cs` | (legacy) bushy tail pose for attached tail meshes |
| `Patches.cs` | `SpawnSystem.Spawn` family flag, `Tameable.GetHoverText` info |
| `Loc.cs` | English/German texts |

## Vanilla hooks (check after Valheim updates)

| Target | Kind | Why |
|---|---|---|
| `BaseAI.IdleMovement` | prefix | custom idle behaviour for `FaunaAI` + partner search / stay-at-trough for tamed predators |
| `SpawnSystem.Spawn` | prefix/finalizer | mark world spawns (family groups) |
| `Tameable.GetHoverText` | postfix | sex / fed / pregnant / growth info |
| `ZDOVars.s_tameLastFeeding`, `s_tameTimeLeft` | shared state | hunger + domestication use the vanilla taming variables |
| Base prefabs `Bjorn`, `Wolf`, `Deer`, `Boar`, `Hare`; items `LoxMeat`, `DeerMeat`, `RawMeat`, `Cooked*`, `Acorn`, `TurnipStew`, `CarrotSoup`, `LoxPelt`, `WolfPelt`, `DeerHide`, `TrollHide`, `Trophy*`; pieces `piece_workbench`, `piece_chest_wood`, `rug_deer`, `rug_wolf`, `rug_fur` | clone sources | renamed/missing ones are skipped with a warning |

### Hand-built models (`art/`, `assets/`, `BodyAsset.cs`)

* `art/` is a headless Blender pipeline (Blender 5.x, e.g. `C:\Tools\blender-5.3.0-windows-x64`):
  `blender --background --factory-startup --python art/build.py -- Reindeer Fox [--fast] [--export] [--low]`.
  `art/species/<name>.py` describes an animal as a few lofts (`Ring`/`Loft`/`sec`/`Frame`/`toes` in
  `art/wf/model.py`) placed on the species' sculpted skeleton (`art/skeletons/*.json`, written by
  `tools/Preview -skeletons`).
* High-poly build (default, `Model.build_hi`): every loft is resampled into a dense, smooth part (monotone cubic
  between the sections, rounded ends), all parts are fused into one skin by a voxel remesh, the skin is smoothed
  where two parts meet (fillet width = `blend` of the parts), cut in half, decimated to the species' `TRIS`
  (12-16k triangles) and mirrored. Thin shells given by outlines (ears) and loose parts (eyes, claws) are added
  unfused. The coat is a 512 px texture painted per texel from 3D rules: which part a texel lies on is looked up
  on the dense skin, fur strands follow each part, sky/ground occlusion is ray-cast. `WF_UVCHECK=1` verifies that
  every triangle samples texels painted for it. `--low` still builds the first-generation faceted models
  (exact boolean union, 256 px).
* Species: `art/species/<id>.py` (`_bear.py`, `_deer.py`, `_hare.py` hold the shared builders). The hare rig rests
  facing backwards (the animation turns it): rabbit and squirrel are modelled towards -y (`FACING = -1`,
  `Frame(..., facing=-1)`, `sec(..., n=-Y)`), their x < 0 half carries the `.r` bones. A species with an asset uses
  it whether or not it has a procedural `Body` (which remains the fallback for rabbit and squirrel only).
* Own coats for young or females: a species module may define `coat_y` / `coat_f`; they are painted on the same
  model (`Model.paint_variant`, same shading, tuft tiles recoloured) and shipped as `assets/<Species>_Y.png` /
  `_F.png`, which the loader prefers over the tinted male coat.
* Antlers that belong to a model (reindeer): loose lofts skinned to an own bone `WF_BoneAntler` on the head. The
  loader binds the mesh at full size and then scales that bone per sex (male 1, female `AntlerScaleF`, young ~0),
  so one asset serves all three; the trophy keeps every triangle of that bone, wherever it reaches. Loose lofts
  may bring their own density (`loft.spacing`, `loft.dense_sides`).
* Temperament (`src/FaunaTemper.cs`, `SpeciesDef.Temper/ProvokeRange/...`): a Harmony postfix on the static
  `BaseAI.IsEnemy` makes a calm animal no enemy of players and tamed animals; proximity, damage (`BaseAI.OnDamaged`,
  also for family members) and pack size switch it to hostile for a while. `run-test.ps1 -Mode temper` checks every
  case against the AI's target; `-Mode gallery` shoots the photo series (levelled lawn, no depth of field).
* Sea ice (`IceSpawner` in `src/Patches.cs`, `SpeciesDef.OnIce`): in the Deep North the floes (`ice1`, a rigid body)
  and the shore ice (`IceShore_1`, `ice_rock1`) float over ground below the water. `SpawnSystem.IsSpawnPointGood`
  works on the terrain only and calls points under ice blocked, so the extra `_ice` spawn entry (altitude -60..1)
  is checked by a prefix of its own: biome and depth from the sea bed, then a ray for something solid at the water
  line, and the spawn point is lifted onto it. `run-test.ps1 -Mode ice` travels to a Deep North shore, lists every
  WildFauna spawn entry and runs the game's check for the polar bear entries (the harness switches world spawns
  off in all other modes).
* Multiplayer: `[NetworkCompatibility(EveryoneMustHaveMod, Minor)]` on the plugin; every setting of the world is
  bound with `Cfg.D(...)` (admin only = Jötunn sends the server's value to the clients). Nothing that depends on a
  setting is baked into a prefab: spawn entries are always registered and switched/scaled by `SpawnTuning`
  (`src/Patches.cs`, on `SpawnSystem.Awake` and on every settings change), taming/feeding/growing times and the
  temperament traits are set on each animal when it wakes (`FaunaLife.Awake`, `FaunaTemper.Awake`).
  Test: `server-test.ps1 -Action start -Fresh`, `run-test.ps1 -Mode join` (behaviour test as a client; the server's
  settings differ from the defaults on purpose), wait for a world save, stop and start the server,
  `run-test.ps1 -Mode rejoin` (everything still there?), `run-test.ps1 -Mode join -NoMod` (must be turned away).
* Spawn budget (`SpawnBudget` in `src/Patches.cs`, `FaunaLife.WildNear`): a postfix on `IsSpawnPointGood` refuses
  WildFauna spawns while `MaxWildAnimalsNearby` wild animals live within 120 m; a leader whose family has not
  arrived yet counts with its expected family; species marked `BeyondBudget` (the bears) are exempt, or herds
  would keep them out for good. Without the budget ten species in the Black Forest added up to 54 animals around a
  player who stays three days (vanilla: 6-13), with it about 15. `run-test.ps1 -Mode soak [-Days 8]
  [-Only BlackForest,DeepNorth]` measures it per biome: on
  arrival, after walking 450 m, after three days in one place (played fast: the clock is pushed on in steps of
  ten seconds and the game's own spawn check runs after each). `-Mode perf` compares frame times with vanilla
  animals.
* Who runs what in multiplayer: every ZDO write and every `Instantiate` is behind an owner check. What another
  player's game owns is reached by RPC: `WF_Feed` (animal, marks it fed), `WF_Eat` (trough: its owner takes the
  item out and only then feeds the animal), `WF_Provoke` (animal: a relative was hurt). The end of a provocation
  is also kept in the ZDO (`wf_provoked`, world time) so a new owner carries on. Known approximation: the spawn
  budget counts the animals loaded on the game that runs the spawner. A dedicated server owns and runs whatever
  lies around the world's origin while no player is near - `net-test.ps1` works at the start temple for that reason.
* Inherited from the vanilla creature a species is cloned from, and therefore reset on every prefab: the drop
  table (Jötunn only replaces it when ours is not empty), `m_defeatSetGlobalKey`, `m_boss`; and on every animal
  the despawn-at-dawn flag the world spawner sets on night spawns (`FaunaLife.Start`).
* Release: `RELEASE-<version>.md` is the upload checklist (Hexium, team ElrondAImladris). README images live in
  `images/`; the package step swaps `images/<file>` for the public links in `images/urls.json` and drops image
  lines without a link. The harness prints `LOOT`, `TEXT` and `VANILLA` lines on every run (drop tables, missing
  translations, the vanilla hides for comparison).
* Fur (`Model.add_fur`, species function `fur(P, N, part, info)` = tuft length per texel, `FUR_SPACING`,
  `FUR_LIFT`; `--nofur` skips it): tuft roots are picked by Poisson-disk sampling over the painted texels, every
  tuft is one quad along the fur direction, lifted off the skin, with the skin's normal (lit like the coat) and
  the bone weights of the nearest skin vertex. Their tiles (16 coat colours by k-means x 4 strand shapes, 16 x 32
  texels, alpha cut-out) live in the top eighth of the texture, which the body UVs leave free. The asset carries
  the anchor `furcards`; the loader then draws both sides (`_Cull 0`, `_Cutoff 0.5`).
  Every build renders a contact sheet to `art/out/<name>.png`, including a side-by-side with the vanilla animal;
  `art/probe.py` prints section data of the dense parts for debugging folds.
* `--export` writes `assets/<Species>.wfa` (split vertices in Unity root space, UVs, weights by bone name, own bones,
  anchor points `antler`/`trophy`/`nose`) and `assets/<Species>_M.png`; both are embedded in the DLL. `BodyAsset.cs`
  binds them to the prefab's rig (females/young: tinted coat, young: enlarged head) and multiplies the coat by
  `CoatPainter.Albedo` - paint in natural colours, the mod darkens them to Valheim's range (bright albedo blooms).
  A species without an asset falls back to the procedural body.
* Reference material lives outside the repo in `..\WildFauna-ref` (not shipped): `vanilla/` = vanilla animals dumped
  by `run-test.ps1 -Mode ref` (OBJ, textures, material settings) as the quality benchmark (`art/render_vanilla.py`,
  `art/measure.py`), `photos/` = freely licensed Wikimedia Commons photos with sources (`fetch-photos.ps1`).
* `BoneMod.Turned(x, y, z)` adds a rotation in the bone's own frame (reindeer neck); on wolf/deer/boar rigs z pitches.

### Procedural bodies (`BodyBuilder`, `BodySkin`)

* Every part (body, head, ears, legs, tail, extras) is a sweep of superelliptic cross-sections along a (centripetal)
  Catmull-Rom line through the rig's bones in the **sculpted rest pose** (root space); skin weights follow the bone
  that owns each segment, blended at the joints; flanks blend into the leg bones, the lower head into `Jaw`.
* `BodySkin`: the thick parts become signed distance fields (nearest cross-section; near sharp bends the nearby
  section slabs are blended in), joined with a smooth union (`LegBlend`, `HeadBlend`, `TailBlend`; legs are cut at
  the trunk's centre line), evaluated on a coarse-then-fine grid (multi-threaded), polygonised with surface nets,
  simplified by quadric half-edge collapse to `SkinVerts`, then projected back onto the surface. Each triangle takes
  the UV of one part (vertices are duplicated where needed; parts the point lies beyond the end of, and legs/head
  near blended joints, lose to the trunk). Texture seam of every part = belly midline (u range has a margin).
  Ears stay explicit thin sweeps. Vertex occlusion from the field is rasterised into the atlas (lighter one wins
  where texels are shared).
* Fur = alpha-cut hair cards (one 64×128 strand tile per tufted part kind, 8 bands along the part, transparent
  texels keep the strand colour). The creature shader renders **Cull Off** with `_Cutoff` 0.88, so cards are
  single-sided; `_Glossiness` is set to ~0 (thin cards otherwise mirror the sky). `Noise` is a managed, thread-safe
  Perlin noise (the body code runs on worker threads).
* Offline preview: `tools/Preview` compiles the body code against a small UnityEngine stand-in and renders contact
  sheets from the rig dumps in `tools/Preview/rigs` (`-Mode rig` of the harness) – no game start needed.
  `dotnet run -c Release -- -only Fox,Badger -sex M,F,Y -lineup -atlas -out <dir>`; switches `WF_DEBUG`, `WF_PROBE`,
  `WF_NOTUFTS`, `WF_NOAO`, `WF_UVDEBUG`, `WF_CULL` (see `Program.cs`).
* All profile sizes are in **units of the rig's torso length** (hip joint → neck base): Hare ≈ 0.66 (after the rabbit's
  bone mods), Wolf 0.92, Deer 1.03, Boar 0.79, Bjørn 2.75. Plans tuned before this rule use `Thicken()`.
* UVs: u = around, v = along, one atlas rectangle per part kind (512²); the painter evaluates markings per texel from
  (part, station, angle). Generated textures are multiplied by `CoatPainter.Albedo` (0.6) – Valheim's own albedos are
  dark, real-world colours look washed out next to vanilla animals.
* The hare rig's rest pose faces −z and sits upright; frames are derived from the bones, never from root forward.
* Vanilla animations key bone **scale** (and the wolf's ear bones are cloth-simulated) → `BoneScaleGuard`, ears on
  the wolf rig follow the head. Thin ear shells get radial normals (derivative normals shaded them black).
* Ragdolls: every WF creature gets its own clone of the vanilla ragdoll (scale, bone lengths, body or painted
  materials) – death effects do not inherit the creature's scale. Some ragdolls (boar) keep `Ragdoll` on a child.
* Trophies: a static head + neck stump mesh replaces the vanilla trophy model under `attach` (`attachobj` when present);
  item stands add per-item offsets, so `TrophyMount` aligns the head to the stand at runtime.

Head bone axes on the vanilla wolf/deer/boar rigs: x = height, y = snout length, z = width (neck/spine: x = along the bone, tail: y).
Bone names used by `Species.cs` come from the vanilla rigs (biped style `L Calf`, `Head`, `Tail`… for wolf/deer/boar;
`Ear.l`, `Tail` for hare). Bjørn consists of a main body (`Asora`) plus four fur-tuft layers (`Cube.001`, `Cube.002`, `Plane`, `Sphere`); the bears set
`MainMeshOnly` to hide the tufts (found with `run-test.ps1 -Mode parts -Only "WF_BrownBear_M,Bjorn"`).
Hare and Bjørn meshes are not CPU-readable → uniform recolour only (no pattern painting). The recolour
normalises by the 65th brightness percentile (Bjørn's texture has large dark unused areas), and painted coat
materials drop emission, metal and gloss maps (Bjørn's material is fully metallic with a grey emission).

## Dependencies

| Package | Version |
|---|---|
| BepInExPack_Valheim | 5.4.2360 |
| Jötunn | 2.30.3 |
