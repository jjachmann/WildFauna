# WildFauna

Bring the wilds of Valheim to life: **thirteen new animal species**, each with a **male, a female and young**. Families
roam the land together, animals **breed** when they are fed and have a partner nearby, shy animals can be **lured and
slowly tamed at a feeding trough**, and every hunt yields **meat, hides and trophies** for a **tannery**, **rugs** and
**soups**.

> **Beta.** First public version: it works in my own tests (single player and a dedicated server), but it has not
> been played by many people yet - see *Known limits of the beta*. Please report what you find (see *Bugs & feature wishes*). In-game texts follow the game language (English and
> German included).

![All thirteen species side by side](images/wildfauna-all.jpg)

## Animals

| Species | Biome | Behaviour | Drops |
|---|---|---|---|
| Brown Bear / Sow / Cub | Black Forest | defensive: attacks when you come close or hurt it; a sow with cubs much sooner | bear meat (vanilla), brown bear hide, trophy |
| Polar Bear / Sow / Cub | Deep North, on land and on the sea ice | hunts you, always; no fear of fire | bear meat (vanilla), polar bear hide, trophy |
| Red Fox / Vixen / Kit | Meadows, Black Forest | shy | small game, fox fur, trophy |
| Arctic Fox / Vixen / Kit | Mountain, Deep North | shy | wolf meat, arctic fox fur, trophy |
| Roe Buck / Roe Doe / Roe Fawn | Meadows, Black Forest | shy | deer meat, roe deer hide (doe: deer hide), trophy |
| Red Deer Stag / Hind / Calf | Black Forest | shy | deer meat, red deer hide, trophy |
| Beaver / Female / Kit | Swamp and Black Forest shores | shy, families | small game, beaver pelt, trophy |
| Reindeer Bull / Cow / Calf | Black Forest, Mountain, Deep North | shy, herds | deer meat, reindeer hide, trophy |
| Wild Boar / Sow / Boarlet | Black Forest | defensive: charges when you come close or hurt it; a sow with boarlets much sooner | raw meat, wild boar hide, trophy |
| Rabbit Buck / Doe / Kit | Meadows, Black Forest | shy, warrens | small game, rabbit fur, trophy |
| Timber Wolf / She-Wolf / Pup | Plains | a pack attacks on sight, a lone wolf only defends itself; breaks off when badly hurt | wolf meat, timber wolf pelt, trophy |
| Red Squirrel / Doe / Kit | Meadows and Black Forest, in forests | shy | hazelnuts, leather scraps |
| Badger Boar / Sow / Cub | Meadows and Black Forest, in forests, at night | shy: bites only when cornered or hurt, runs when it loses | small game, badger pelt, trophy |

Trophies drop from males only.

![Brown bear, sow and cub](images/wildfauna-brownbear.jpg)
![Polar bear, sow and cub](images/wildfauna-polarbear.jpg)
![Reindeer bull, cow and calf](images/wildfauna-reindeer.jpg)
![Red fox, vixen and kit](images/wildfauna-fox.jpg)
![Roe buck, doe and fawn](images/wildfauna-roedeer.jpg)
![Timber wolf, she-wolf and pup](images/wildfauna-wolf.jpg)

**Temperament.** The animals that can fight behave like their real counterparts instead of attacking everything on
sight. Brown bear, wild boar and badger leave you alone as long as you keep your distance (about 8 m, 6 m and 3 m;
sneaking gets you a little closer): step inside twice that distance and the animal stops, stares at you and sounds
off - come closer still, or hurt it, and it attacks. A sow or she-bear with young keeps about twice the distance, and
hurting one animal brings its whole family down on you. Walk away and it lets go again. Wolves are dangerous in
company: two or more attack on sight, a lone wolf keeps to itself, and any wolf goes for a badly wounded wanderer.
The polar bear is the exception - to it you are prey: it attacks whenever it notices you, from further away than
the others, and fire does not keep it off. Tamed animals are unaffected. `RealisticTemperament = false` turns all of
this off (everything that can fight then attacks on sight, as before).

**Own models.** All thirteen species are hand-built, smooth high-detail models (11 000-15 000 triangles each, about
five times a vanilla animal), made from photos of the real animals: painted coats, paws with toes and claws, hooves,
tusks, and a coat of fur tufts with cut-out strands like the vanilla bear's. They are driven by the vanilla
skeletons and animations, so they walk, run, attack and die like Valheim creatures, but nothing of the vanilla
creature is visible - the corpse and the trophy head included (roe and red deer keep the vanilla antlers, the
reindeer carries its own: long swept-back beams with a brow shovel, smaller on the cows). Extra bones where
the base skeleton has none (squirrel plume, beaver paddle, badger tail).
Sizes follow the real animals (a roe deer is much smaller than Valheim's deer, a real brown bear smaller than Bjørn).

**Fits the vanilla progression.** No animal appears earlier than vanilla introduces its kind (Valheim's hare belongs
to the Mistlands and its moose to the Deep North, so the Meadows get a rabbit and the swamps a beaver), and no drop or
food is above its biome's tier (bears drop vanilla bear meat; hides tan into materials of the same biome).

## Families and breeding

* Families follow nature: **wolves, foxes, rabbits and beavers** roam as a male with his female(s) and young; **brown and
  polar bears, wild boar, roe deer, red deer, reindeer and badgers** as a mother with her young (wild boar, red deer and
  reindeer in groups of females), while adult males roam alone; **squirrels** live alone.
* A **female** that is **fed** (tamed and not hungry, or fed at a trough) becomes pregnant after some courtship when a
  **male of her species** is close by (she walks to a male up to 30 m away). After the pregnancy a young animal is born.
* Young follow their mother and **grow up** into a male or a female.
* Births stop when too many animals of the species live in one place (configurable).
* Hovering over an animal shows its sex, whether it is fed, pregnancy and growth.

## Feeding trough

Build it with the hammer (Misc, needs a workbench) and fill it with food the animals like – berries, carrots, turnips,
dandelions, barley, nuts, mushrooms or meat depending on the species. Animals next to the trough eat from it, hungry calm
animals from further away **walk to it**, and shy animals that are fed regularly slowly **lose their fear** (they become
tame). Tamed animals stay near their trough. Shy animals also eat suitable food lying on the ground.

## Tannery, rugs and food

* **Tannery** (hammer → Crafting, needs a workbench): turns raw hides into useful materials, e.g. brown bear hide → troll hide, polar bear hide → wolf pelts,
  roe/red deer/reindeer hide → deer hides, arctic fox and timber wolf pelts → wolf pelts, beaver and small furs → leather scraps.
* **Rugs** (hammer → Furniture): one rug per hide type, 4 hides each.
* **Meat**: small game can be cooked on the cooking stations (bears give vanilla bear meat).
* **Cauldron**: Hunter's stew (cooked small game, carrot, dandelion) and nut porridge (hazelnuts, carrot, dandelion).

## Configuration

Everything is in `BepInEx/config/jj.valheim.wildfauna.cfg`: spawning on/off and a global spawn multiplier, family
groups, breeding (partner range, pen size, courtship, pregnancy and grow-up times, optional slow breeding of wild
animals), trough ranges, feeding and taming times, and per species: enabled, spawn chance and number of families.

`MaxWildAnimalsNearby` (default 8) is the budget of the land: the world spawns no further WildFauna animal while that
many wild ones live within 120 m of the spot. Tamed animals do not count, a family that arrives together may
exceed it, and the rare bears come regardless. Raise it for a busier world, set 0 for no limit.

## Multiplayer

Works on dedicated servers. The server and every player need the mod in the same version -
the server turns away anyone without it. All settings of the world (spawning, breeding, feeding and taming,
temperament, the species) come from the server and apply to every player; changes take effect without a restart.
Only `BreedingInfoInHover` is each player's own.

## Known limits of the beta

* Tested in single player and with one player on a dedicated server (joining, feeding, taming, breeding, a server
  restart). Several players around the same animals and games hosted by a player have not been tested yet.
* Frame times were measured on one mid-range gaming laptop only. The models are detailed (11 000-15 000 triangles);
  if a weak graphics card struggles, lower `MaxWildAnimalsNearby`.
* Spawn rates are a first balance. `SpawnChanceMultiplier`, `MaxWildAnimalsNearby` and the per-species settings
  let you tune them - feedback is welcome.

## Compatibility

* All prefabs are prefixed `WF_` / `piece_wf_`, so it can run next to other animal mods.
* Removing the mod removes its animals, items and pieces from the world (as with any content mod) - nothing else is
  touched.
* Clean-room implementation: own models and textures on Valheim's own skeletons and animations - no third-party
  models, textures or code.

## Dependencies
| Dependency | Version | Required |
|---|---|---|
| [BepInExPack Valheim](https://valheim.hexium.gg/mods/denikson/BepInExPack_Valheim) | 5.4.2360 or newer | yes |
| [Jötunn](https://valheim.hexium.gg/mods/ValheimModding/Jotunn) | 2.30.3 or newer | yes |
| Valheim | 1.0 | yes |
| ConfigurationManager (e.g. shudnal) | any | optional, for F1 editing |

## Bugs & feature wishes
Found a bug or have an idea? Please open an issue on [GitHub](https://github.com/jjachmann/WildFauna/issues) or report it on [WildFauna on Hexium](https://valheim.hexium.gg/mods/ElrondAImladris/WildFauna) – every report helps. For bugs, the mod version, what you did and the part of `BepInEx/LogOutput.log` around the error help most.

## Source & contributions
WildFauna is open source: [github.com/jjachmann/WildFauna](https://github.com/jjachmann/WildFauna). Contributions are welcome – bug reports, balance feedback, translations, new species, models or code. Open an issue to talk about an idea, or send a pull request.

## Created and tested with the help of AI
This mod – code, models and textures – was created and tested with the help of AI. The models were built from scratch after photos of the real animals; no photo and no third-party asset is part of the mod.

## License
MIT – see `LICENSE`.
