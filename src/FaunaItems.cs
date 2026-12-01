using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace WildFauna
{
    /// <summary>Meats, hides, trophies, nuts and soups. Visuals are vanilla items re-coloured by <see cref="CoatPainter"/>.</summary>
    internal static class FaunaItems
    {
        internal static int Count;
        internal const string TanneryStation = "piece_wf_tannery";

        private static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        private struct Food { public float Hp, St, Regen, Time; public Food(float hp, float st, float rg, float t) { Hp = hp; St = st; Regen = rg; Time = t; } }

        internal static void Create()
        {
            // ---------------- meat
            Item("WF_WildMeat", "RawMeat", "wf_wildmeat", C(170, 74, 64), 0.9f);
            Item("WF_CookedWildMeat", "CookedMeat", "wf_cookedwildmeat", C(150, 92, 56), 0.95f, food: new Food(25, 8, 2, 1100));
            Cook("WF_WildMeat", "WF_CookedWildMeat", 20f);

            Item("WF_Hazelnuts", "Acorn", "wf_hazelnuts", C(150, 98, 54), 0.9f, food: new Food(8, 14, 1, 600), weight: 0.1f);
            Item("WF_HuntersStew", "TurnipStew", "wf_huntersstew", C(140, 82, 46), 0.9f, food: new Food(42, 14, 3, 1800),
                station: CraftingStations.Cauldron, amount: 2,
                reqs: new[] { new RequirementConfig("WF_CookedWildMeat", 2), new RequirementConfig("Carrot", 1), new RequirementConfig("Dandelion", 3) });
            Item("WF_NutPorridge", "CarrotSoup", "wf_nutporridge", C(190, 150, 96), 0.85f, food: new Food(14, 48, 2, 1500),
                station: CraftingStations.Cauldron, amount: 2,
                reqs: new[] { new RequirementConfig("WF_Hazelnuts", 4), new RequirementConfig("Carrot", 2), new RequirementConfig("Dandelion", 2) });

            // ---------------- hides (colour = species coat)
            Hide("WF_BearHide", "LoxPelt", "wf_bearhide", "BrownBear", 2f);
            Hide("WF_PolarBearHide", "LoxPelt", "wf_polarbearhide", "PolarBear", 2f);
            Hide("WF_FoxHide", "WolfPelt", "wf_foxhide", "Fox", 0.5f);
            Hide("WF_ArcticFoxHide", "WolfPelt", "wf_arcticfoxhide", "ArcticFox", 0.5f);
            Hide("WF_StagHide", "DeerHide", "wf_staghide", "Deer", 1f);
            Hide("WF_RedDeerHide", "DeerHide", "wf_reddeerhide", "RedDeer", 1f);
            Hide("WF_BeaverPelt", "WolfPelt", "wf_beaverpelt", "Beaver", 0.8f);
            Hide("WF_ReindeerHide", "DeerHide", "wf_reindeerhide", "Reindeer", 1.2f);
            Hide("WF_BoarHide", "LoxPelt", "wf_boarhide", "WildBoar", 1.5f);
            Hide("WF_RabbitHide", "WolfPelt", "wf_rabbithide", "Rabbit", 0.3f);
            Hide("WF_TimberWolfHide", "WolfPelt", "wf_timberwolfhide", "TimberWolf", 1f);
            Hide("WF_BadgerPelt", "WolfPelt", "wf_badgerpelt", "Badger", 0.6f);

            // ---------------- tannery: hide -> material
            Tan("WF_BearHide", 1, "TrollHide", 1);
            Tan("WF_PolarBearHide", 1, "WolfPelt", 2);
            Tan("WF_FoxHide", 1, "LeatherScraps", 2);
            Tan("WF_ArcticFoxHide", 1, "WolfPelt", 1);
            Tan("WF_StagHide", 1, "DeerHide", 2);
            Tan("WF_RedDeerHide", 1, "DeerHide", 2);
            Tan("WF_BeaverPelt", 1, "LeatherScraps", 3);
            Tan("WF_ReindeerHide", 1, "DeerHide", 2);
            Tan("WF_BoarHide", 1, "LeatherScraps", 3);
            Tan("WF_RabbitHide", 1, "LeatherScraps", 1);
            Tan("WF_TimberWolfHide", 1, "WolfPelt", 2);
            Tan("WF_BadgerPelt", 1, "LeatherScraps", 2);
            Tan("TrollHide", 2, "LeatherScraps", 5);

            // ---------------- trophies
            Trophy("WF_TrophyBrownBear", "TrophyBjorn", "wf_trophybrownbear", "BrownBear", 0.9f);
            Trophy("WF_TrophyPolarBear", "TrophyBjorn", "wf_trophypolarbear", "PolarBear", 1f);
            Trophy("WF_TrophyFox", "TrophyWolf", "wf_trophyfox", "Fox", 0.6f);
            Trophy("WF_TrophyArcticFox", "TrophyWolf", "wf_trophyarcticfox", "ArcticFox", 0.6f);
            Trophy("WF_TrophyStag", "TrophyDeer", "wf_trophystag", "Deer", 1.05f);
            Trophy("WF_TrophyRedDeer", "TrophyDeer", "wf_trophyreddeer", "RedDeer", 1.25f);
            Trophy("WF_TrophyBeaver", "TrophyBoar", "wf_trophybeaver", "Beaver", 0.75f);
            Trophy("WF_TrophyReindeer", "TrophyDeer", "wf_trophyreindeer", "Reindeer", 1.15f);
            Trophy("WF_TrophyWildBoar", "TrophyBoar", "wf_trophywildboar", "WildBoar", 1.3f);
            Trophy("WF_TrophyRabbit", "TrophyHare", "wf_trophyrabbit", "Rabbit", 0.8f);
            Trophy("WF_TrophyTimberWolf", "TrophyWolf", "wf_trophytimberwolf", "TimberWolf", 1.12f);
            Trophy("WF_TrophyBadger", "TrophyBoar", "wf_trophybadger", "Badger", 0.6f);
        }

        // ------------------------------------------------------------------ helpers

        private static CustomItem Item(string name, string basePrefab, string key, Color color, float detail,
            Food? food = null, float weight = -1f, string station = null, int amount = 1, RequirementConfig[] reqs = null,
            string descKey = null)
        {
            if (PrefabManager.Instance.GetPrefab(basePrefab) == null)
            {
                WildFaunaPlugin.Log.LogWarning($"Base item {basePrefab} missing – {name} not created.");
                return null;
            }
            var cfg = new ItemConfig { Name = "$" + key, Description = "$" + (descKey ?? key + "_desc") };
            if (station != null && reqs != null)
            {
                cfg.CraftingStation = station;
                cfg.Requirements = reqs;
                cfg.Amount = amount;
            }
            var item = new CustomItem(name, basePrefab, cfg);
            var shared = item.ItemDrop.m_itemData.m_shared;
            if (weight > 0f) shared.m_weight = weight;
            if (food.HasValue)
            {
                var f = food.Value;
                shared.m_itemType = ItemDrop.ItemData.ItemType.Consumable;
                shared.m_food = f.Hp; shared.m_foodStamina = f.St; shared.m_foodRegen = f.Regen; shared.m_foodBurnTime = f.Time;
                shared.m_foodEitr = 0f;
            }
            Repaint(item.ItemPrefab, color, detail, name);
            ItemManager.Instance.AddItem(item);
            Count++;
            return item;
        }

        /// <summary>The coat colour for a hide or rug: the vanilla hide textures are dark themselves, so the coat of
        /// a dark animal (wild boar) is lifted until its strongest channel reaches a readable level.</summary>
        internal static Color Readable(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            const float floor = 0.42f;
            if (max >= floor || max < 1e-3f) return c;
            float k = floor / max;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        private static void Hide(string name, string basePrefab, string key, string species, float weight)
        {
            var s = Species.Get(species);
            var col = Readable(s != null ? s.CoatM.Base : Color.gray);
            Item(name, basePrefab, key, col, 0.95f, weight: weight, descKey: "wf_hide_desc");
        }

        /// <summary>Species id -> name of its trophy item.</summary>
        private static readonly Dictionary<string, string> TrophyOf = new Dictionary<string, string>();

        private static void Trophy(string name, string basePrefab, string key, string species, float scale)
        {
            TrophyOf[species] = name;
            var s = Species.Get(species);
            var col = s != null ? s.CoatM.Base : Color.gray;
            var item = Item(name, basePrefab, key, col, 1f, descKey: "wf_trophy_desc");
            if (item == null) return;
            // keep the stand attachment, just resize the head itself
            foreach (Transform ch in item.ItemPrefab.transform)
                if (ch.name != "attach" && ch.GetComponent<Collider>() == null) ch.localScale *= scale;
            var attach = item.ItemPrefab.transform.Find("attach");
            if (attach != null) attach.localScale *= scale;
            item.ItemDrop.m_itemData.m_shared.m_icons = new[] { Icon(item.ItemPrefab) ?? item.ItemDrop.m_itemData.m_shared.m_icons[0] };
        }

        /// <summary>
        /// Trophies of species with a procedural body show that body's head (life-size, with ears, eyes and a neck
        /// stump, reindeer with antlers) instead of the re-coloured vanilla trophy model.
        /// </summary>
        internal static void DressTrophies()
        {
            foreach (var kv in FaunaCreatures.Males)
            {
                if (!TrophyOf.TryGetValue(kv.Key, out string itemName)) continue;
                var prefab = PrefabManager.Instance.GetPrefab(itemName);
                if (prefab == null || kv.Value.Body.TrophyMesh == null) continue;
                try { DressTrophy(prefab, kv.Value.Body, kv.Value.Prefab, kv.Value.Scale); }
                catch (System.Exception e) { WildFaunaPlugin.Log.LogWarning($"Trophy head for {itemName} failed: {e.Message}"); }
            }
        }

        private static void DressTrophy(GameObject prefab, BodyBuilder.Built body, GameObject creature, float scale)
        {
            var attachRoot = prefab.transform.Find("attach") ?? prefab.transform;
            var attach = attachRoot.Find("attachobj") ?? attachRoot;     // item stands show only this part when it exists
            var old = attach.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToList();
            var vb = new Bounds(); bool any = false;
            foreach (var r in old)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy && r.gameObject.activeSelf == false) continue;
                if (!any) { vb = r.bounds; any = true; } else vb.Encapsulate(r.bounds);
            }
            foreach (var r in old) r.enabled = false;

            var mesh = body.TrophyMesh;
            // life size, but a small animal's head stays readable on a wall and a bear's does not fill the room
            float len = Mathf.Max(0.01f, mesh.bounds.size.z);
            float life = Mathf.Clamp(len * scale, 0.3f, 1.1f) / len;
            var head = new GameObject("WF_TrophyHead");
            head.layer = attach.gameObject.layer;
            head.transform.SetParent(attach, false);
            // level in item space (snout +z, ears +y); on an item stand TrophyMount turns it out of the wall
            head.transform.localRotation = Quaternion.Inverse(attachRoot.localRotation);
            head.AddComponent<TrophyMount>();
            head.transform.localScale = Vector3.one * (life / Mathf.Max(1e-4f, Mathf.Abs(attach.lossyScale.y)));
            head.transform.localPosition = Vector3.zero;     // neck stump at the mounting point
            head.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = head.AddComponent<MeshRenderer>();
            mr.sharedMaterial = body.Material;
            // the vanilla collider fits the vanilla head: use our head's box instead
            foreach (var col in attachRoot.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            var box = head.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center; box.size = mesh.bounds.size;

            // antlers (reindeer): the creature's active antler meshes, moved into trophy space
            var toTrophy = body.TrophyFromRoot * creature.transform.worldToLocalMatrix;
            foreach (var a in creature.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!a.name.StartsWith("Antlers") && !a.name.StartsWith("WF_Antler")) continue;
                if (!a.gameObject.activeSelf || !a.enabled) continue;
                var mf = a.GetComponent<MeshFilter>(); if (mf == null) continue;
                var m = toTrophy * a.transform.localToWorldMatrix;
                var g = new GameObject("WF_TrophyAntler");
                g.transform.SetParent(head.transform, false);
                g.transform.localPosition = m.GetColumn(3);
                g.transform.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                g.transform.localScale = new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude);
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = a.sharedMaterials;
            }
            var drop = prefab.GetComponent<ItemDrop>();
            var icon = Icon(prefab);
            if (drop != null && icon != null) drop.m_itemData.m_shared.m_icons = new[] { icon };
        }

        private static void Cook(string from, string to, float time)
        {
            foreach (var st in new[] { CookingStations.CookingStation, CookingStations.IronCookingStation })
                ItemManager.Instance.AddItemConversion(new CustomItemConversion(new CookingConversionConfig
                {
                    FromItem = from, ToItem = to, CookTime = st == CookingStations.IronCookingStation ? time * 0.6f : time, Station = st
                }));
        }

        private static void Tan(string from, int fromAmount, string to, int toAmount)
        {
            var cfg = new RecipeConfig
            {
                Name = $"Recipe_WF_Tan_{from}_{to}",
                Item = to,
                Amount = toAmount,
                CraftingStation = TanneryStation,
                Requirements = new[] { new RequirementConfig(from, fromAmount) }
            };
            ItemManager.Instance.AddRecipe(new CustomRecipe(cfg));
        }

        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();

        internal static void Repaint(GameObject prefab, Color color, float detail, string name)
        {
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty("_MainTex") || m.GetTexture("_MainTex") == null) continue;
                    var src = m.GetTexture("_MainTex");
                    string key = src.GetInstanceID() + "_" + ColorUtility.ToHtmlStringRGB(color) + "_" + detail;
                    if (!TexCache.TryGetValue(key, out var tex))
                    {
                        tex = CoatPainter.Recolor(src, color, detail, name + "_tex", 512);
                        TexCache[key] = tex;
                    }
                    if (tex == null) continue;
                    var nm = new Material(m) { name = name + "_mat" };
                    nm.SetTexture("_MainTex", tex);
                    if (nm.HasProperty("_Color")) nm.SetColor("_Color", Color.white);
                    mats[i] = nm; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            var drop = prefab.GetComponent<ItemDrop>();
            if (drop != null)
            {
                var icon = Icon(prefab);
                if (icon != null) drop.m_itemData.m_shared.m_icons = new[] { icon };
            }
        }

        internal static Sprite Icon(GameObject prefab)
        {
            try
            {
                return RenderManager.Instance.Render(new RenderManager.RenderRequest(prefab)
                {
                    Rotation = RenderManager.IsometricRotation, Width = 128, Height = 128
                });
            }
            catch (System.Exception e)
            {
                WildFaunaPlugin.Log.LogDebug("Icon render failed for " + prefab.name + ": " + e.Message);
                return null;
            }
        }
    }
}
