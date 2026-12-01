# Development history before the first release

Notes of the internal builds that led to 0.1.0, newest first (they were the changelog until the
first beta; later steps overrule earlier ones).

## 0.1.0 – temperament, reindeer antlers, new ranges
- **Ranges:** the polar bear now lives only in the Deep North - on land and out on the sea ice (floes and
  shore ice; the world spawner only knows the sea bed below them, so the ice gets its own spawn entry that sets
  the bear down on top of the ice). Arctic foxes also live in the Deep North, reindeer in the Black Forest,
  the Mountains and the Deep North, and the Meadows animals (red fox, roe deer, rabbit, squirrel, badger) in
  the Black Forest as well.
- **Temperament:** the fighting species behave like the real animals instead of attacking on sight. Brown bear,
  wild boar and badger are defensive (they warn, then attack when you come too close or hurt them; mothers with
  young keep a wider distance; a hurt animal's family joins in; they let go when you leave). Timber wolves attack
  as a pack, a lone wolf only defends itself, hurt wolves break off. The polar bear always hunts you, sees you from
  further away and is not afraid of fire. Defensive animals and wolves no longer attack buildings.
  New setting `RealisticTemperament` (default on).
- **Reindeer antlers:** the reindeer no longer wears the vanilla deer antlers but its own - long beams sweeping
  back and up with a flattened, many-pointed top, a brow tine with an upright shovel over the face, a forked bez
  tine and a back spur. Bulls carry them full size, cows small ones, calves none; corpse and trophy show them too.

## 0.1.0 – all thirteen species hand-built
- The remaining six species got their own high-poly models with fur as well, built from photos of the real
  animals: **roe deer** (slender, big ears, black nose and white chin, pale rump patch), **red deer** (deep chest,
  the stag's dark shaggy neck mane, buff rump patch), **wild boar** (wedge-shaped with a huge head, high shoulders
  with a bristle crest, snout disc, tusks, tasselled tail), **timber wolf** (heavy head and neck ruff, dark saddle,
  cream legs and cheeks, paws with toes), **rabbit** (hunched, big haunches, upright ears, white scut) and
  **red squirrel** (tufted ears, cream belly, bushy plume on its own bones, lowered when it runs).
- Young animals keep their markings on the new models: striped boarlets, spotted roe fawns and red deer calves
  (own coats painted for the young; all other females and young wear the male coat in a lighter tint).
- No animal shows a vanilla or generated body any more; deer keep the vanilla antlers, seated on the new skulls.
  Corpses and trophy heads use the new models too.
- Creating the animals now takes ~2 s (nothing is generated at start any more); the DLL grows to about 13 MB.

## 0.1.0 – fur
- The seven hand-built animals now carry real fur like the vanilla bear: about 1 000-1 500 tufts per animal,
  small cards that lie along the hair, stand a little off the skin and end in jagged, cut-out strands. They take
  the colour of the coat under them, so markings stay intact, and give shaggy outlines: the bears all over (longer
  on the brown bear's neck and hump, on bellies and the backs of the legs), the foxes' ruff and brush, the
  reindeer's hanging neck mane, the badger's guard hair over its legs, a sleeker coat on the beaver. Faces, ears,
  lower legs and paws stay smooth.
- The skin under the fur uses fewer triangles, so each animal stays at 12 000-15 000 triangles in all.
- Polar bear and arctic fox are a little darker again: white fur catches more light.

## 0.1.0 – high-poly models
- The seven hand-built animals (reindeer, brown bear, polar bear, red fox, arctic fox, badger, beaver) are now
  smooth high-poly models: 12 000-16 000 triangles instead of 600-1 300, one continuous skin with rounded
  transitions at shoulders, haunches, neck and tail instead of visible facets and seams.
- Fur is painted as fine strands that follow the body (512 px coats instead of 256 px), bellies and the insides
  of the legs are shaded by the ground.
- **Polar bear rebuilt** from photos: long, pear-shaped body that is highest over the hips, long tapering neck,
  small narrow head with a straight profile, massive column legs, huge paws with toes and short black claws,
  cream-white coat that is yellower on legs, belly and rump, grey muzzle, black nose and lips.
- Brown bear: broad skull with a dished face, nose pad, toes with long pale claws. Red fox: winter coat with a
  deep chest, neck ruff and cheek ruff. Arctic fox: compact and fluffy with short rounded ears. Reindeer: broad
  blunt muzzle, hanging neck mane, soft border between the dark face and the pale neck. Badger and beaver:
  cleaner markings, broader beaver tail root.
- Ears are crisp, thin shells again; white animals are a little darker so they no longer glow in bright light.
- The DLL grows to about 6 MB (models and coats are embedded); loading time is unchanged (~5 s for all animals).

## 0.1.0 – hand-built models (Blender)
- Reindeer, brown bear, polar bear, red fox, arctic fox, badger and beaver are now real low-poly models in Valheim's
  own style (600-1300 triangles, clear planes, pixel-art coats with baked shading) instead of generated skins. They
  are built in Blender from reference photos of the real animals and measured against the vanilla animals, skinned to
  the vanilla skeletons (all vanilla animations, corpses and trophies keep working) and shipped inside the DLL.
- Skeleton changes for truer builds: the reindeer carries its neck low and forward, foxes and bears stand narrower.
- Rabbit and red squirrel still use the generated bodies (next in line).

## 0.1.0 – realism pass 2 (one continuous skin, fur, eyes)
- Procedural bodies are no longer separate tubes stuck into each other: trunk, head, legs and tail form **one
  continuous skin** (signed distance fields joined with a smooth union, polygonised and simplified to ~4.5k vertices).
  Thighs and shoulders flow into the flanks, the neck into the head, the tail grows out of the rump; skin weights
  blend between the parts, so the joints deform softly in the vanilla animations.
- Soft fur instead of spiky strands: alpha-cut **hair cards** coloured like the coat around them (bushy fox, arctic
  fox and squirrel tails, the badger's guard-hair fringe over its legs, the reindeer's neck mane, ear tufts).
- **Eyes** are almond-shaped and set into the skull with a dark lid rim; foxes have amber eyes with slit pupils and
  the dark tear line. Baked ambient occlusion darkens folds (armpits, under the jaw) a little.
- Reworked shapes: reindeer (round rump, short hanging tail, sturdier legs, crescent hooves, shorter thick neck),
  badger (shorter blunt-nosed head, low body with a hair fringe, digging claws, cooler grizzled grey), arctic fox
  (winter ruff and fringes instead of a lumpy body), bigger beaver, polar bear paws with dark claws only.
- Fur is fully matte (thin hair at grazing angles no longer reflects the blue sky).
- Building the 39 bodies takes ~15 s on the first start (multi-threaded); they are cached in `BepInEx/cache/WildFauna`
  (~17 MB), so later starts take ~2 s. The cache renews itself after a mod or Valheim update.

## 0.1.0 – overhaul (own bodies, vanilla progression)
- New procedural body system: the rabbit, red squirrel, red fox, arctic fox, badger, brown bear, polar bear, reindeer and
  beaver get bodies of their own built from real-animal measurements (swept cross-sections along the skeleton, own fur
  texture atlas with markings, eyes, cupped ears, manes/tufts, extra tail bones for the squirrel and beaver). Vanilla
  skeletons and animations drive them; nothing of the vanilla creature shows.
- Own corpses: every species dies into a ragdoll with its own size, proportions and look (before, every animal left a
  full-size vanilla corpse). Trophies of the procedural species show their own head (wall stands and ground).
- Progression: the Meadows hare is now a European rabbit (Valheim's hare is a Mistlands animal; the rabbit drops small
  game instead of Mistlands hare meat); the moose is replaced by a beaver (Valheim 1.0 has its own moose in the Deep
  North); bears drop vanilla bear meat (own bear/moose meats removed); polar bear hide tans to 2 wolf pelts.
- Realistic sizes relative to the vanilla animals (roe deer ≈ 0.6× a vanilla deer, brown bear about half Bjørn's size,
  foxes, badgers, squirrels and rabbits at true size).
- Fixes: shortened legs no longer lift the body (wrong ground correction made foxes, raccoons, arctic foxes and
  reindeer stand on stilts); generated textures are calibrated to Valheim's dark albedo (coats were washed out).
- Raccoon replaced by the European badger (the raccoon is an American species, not native to Scandinavia): low
  wedge-shaped body, black underside and legs, white head with black eye stripes, white ear tips, nocturnal clans,
  defends itself like a boar; badger pelt (→ leather scraps), trophy and rug.
- Note: animals and items of the removed hare/moose/raccoon (`WF_Hare_*`, `WF_Moose_*`, `WF_Raccoon_*`, moose/bear meats, raccoon fur) disappear from
  existing worlds.

## 0.1.0 – first build
- First version: thirteen species (male, female, young), family groups, breeding, feeding trough with luring and
  domestication, tannery, rugs, meats, hides, trophies, hazelnuts and two cauldron recipes (English/German).
- Tested in game: all creatures, items and pieces load; family spawn, trough feeding, domestication, courtship,
  pregnancy, birth and growing up work for shy animals (deer) and predators (tamed timber wolves).
- Realism pass: families follow each species' social structure (packs, mother-led groups with lone males, solitary
  animals); the meadow deer is now a roe deer; brown hare without the Mistlands hare's spots; corrected head shapes
  (long fox and moose muzzles, short raccoon/arctic fox muzzles); nocturnal raccoons.
- Capybara removed (not a Nordic animal); new reindeer in the Mountains: stocky, pale-maned, antlers on bulls and
  cows, herds of cows with calves, own hide, trophy and rug.
- Brown bear reworked to look like a real bear and clearly different from Valheim's Bjørn: smooth rounded body
  without Bjørn's spiky fur tufts, larger, massive shoulder hump, big broad head with a short muzzle, small round
  ears, stubby tail, even dark chocolate coat (the polar bear is smooth-furred as well). New polar bear in the Mountains: long body and neck, small long head,
  cream-white coat, mostly meat and fish; own hide (tans to wolf pelts), trophy and rug.
- Red squirrel rebuilt from field-guide facts: tufted ears, round head with a short muzzle, slim body, bushy tail
  standing as a tall fluffy plume behind the back (tip curling forward, hair fringe) that is held out behind when it
  runs, fox-red coat with cream belly.
- Fur is matte everywhere (tails, tufts and coats no longer pick up the vanilla gloss/metal maps), and the fade-out
  distance (LOD) of smaller animals is scaled to their size so foxes, squirrels, raccoons and young don't vanish early.
