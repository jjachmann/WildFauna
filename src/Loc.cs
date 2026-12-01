using System.Collections.Generic;
using Jotunn.Managers;

namespace WildFauna
{
    /// <summary>English + German texts (Valheim picks the player's game language; everything else falls back to English).</summary>
    internal static class Loc
    {
        private static readonly List<string[]> Rows = new List<string[]>
        {
            // ---------------- creatures: male / female / young
            new[] { "wf_brownbear_m", "Brown Bear", "Braunbär" },
            new[] { "wf_brownbear_f", "Brown Bear Sow", "Braunbärin" },
            new[] { "wf_brownbear_y", "Brown Bear Cub", "Braunbärjunges" },
            new[] { "wf_polarbear_m", "Polar Bear", "Eisbär" },
            new[] { "wf_polarbear_f", "Polar Bear Sow", "Eisbärin" },
            new[] { "wf_polarbear_y", "Polar Bear Cub", "Eisbärjunges" },
            new[] { "wf_fox_m", "Red Fox", "Rotfuchs" },
            new[] { "wf_fox_f", "Vixen", "Füchsin" },
            new[] { "wf_fox_y", "Fox Kit", "Fuchswelpe" },
            new[] { "wf_arcticfox_m", "Arctic Fox", "Polarfuchs" },
            new[] { "wf_arcticfox_f", "Arctic Vixen", "Polarfüchsin" },
            new[] { "wf_arcticfox_y", "Arctic Fox Kit", "Polarfuchswelpe" },
            new[] { "wf_deer_m", "Roe Buck", "Rehbock" },
            new[] { "wf_deer_f", "Roe Doe", "Ricke" },
            new[] { "wf_deer_y", "Roe Fawn", "Rehkitz" },
            new[] { "wf_reddeer_m", "Red Deer Stag", "Rothirsch" },
            new[] { "wf_reddeer_f", "Red Deer Hind", "Rottier" },
            new[] { "wf_reddeer_y", "Red Deer Calf", "Rotwildkalb" },
            new[] { "wf_beaver_m", "Beaver", "Biber" },
            new[] { "wf_beaver_f", "Beaver Female", "Biberweibchen" },
            new[] { "wf_beaver_y", "Beaver Kit", "Biberjunges" },
            new[] { "wf_reindeer_m", "Reindeer Bull", "Rentierbulle" },
            new[] { "wf_reindeer_f", "Reindeer Cow", "Rentierkuh" },
            new[] { "wf_reindeer_y", "Reindeer Calf", "Rentierkalb" },
            new[] { "wf_wildboar_m", "Wild Boar", "Keiler" },
            new[] { "wf_wildboar_f", "Wild Sow", "Bache" },
            new[] { "wf_wildboar_y", "Boarlet", "Frischling" },
            new[] { "wf_rabbit_m", "Rabbit Buck", "Kaninchenbock" },
            new[] { "wf_rabbit_f", "Rabbit Doe", "Kaninchenhäsin" },
            new[] { "wf_rabbit_y", "Kit", "Kaninchenjunges" },
            new[] { "wf_timberwolf_m", "Timber Wolf", "Grauwolf" },
            new[] { "wf_timberwolf_f", "Timber She-Wolf", "Grauwölfin" },
            new[] { "wf_timberwolf_y", "Wolf Pup", "Wolfswelpe" },
            new[] { "wf_squirrel_m", "Squirrel", "Eichhörnchen" },
            new[] { "wf_squirrel_f", "Squirrel Doe", "Eichhörnchen-Weibchen" },
            new[] { "wf_squirrel_y", "Squirrel Kit", "Eichhörnchenjunges" },
            new[] { "wf_badger_m", "Badger Boar", "Dachs" },
            new[] { "wf_badger_f", "Badger Sow", "Dachsfähe" },
            new[] { "wf_badger_y", "Badger Cub", "Jungdachs" },

            // ---------------- meats
            new[] { "wf_wildmeat", "Small game", "Wildfleisch" },
            new[] { "wf_wildmeat_desc", "Meat from small wild animals. Cook it before eating.", "Fleisch kleiner Wildtiere. Vor dem Essen braten." },
            new[] { "wf_cookedwildmeat", "Cooked small game", "Gebratenes Wildfleisch" },
            new[] { "wf_cookedwildmeat_desc", "Simple hunter's fare.", "Einfaches Jägeressen." },
            new[] { "wf_hazelnuts", "Hazelnuts", "Haselnüsse" },
            new[] { "wf_hazelnuts_desc", "A squirrel's winter stock. Edible, and loved by many animals.", "Der Wintervorrat eines Eichhörnchens. Essbar, und viele Tiere mögen sie." },
            new[] { "wf_huntersstew", "Hunter's stew", "Jägereintopf" },
            new[] { "wf_huntersstew_desc", "Small game simmered with carrots and dandelion.", "Wildfleisch, mit Karotten und Löwenzahn geschmort." },
            new[] { "wf_nutporridge", "Nut porridge", "Nussbrei" },
            new[] { "wf_nutporridge_desc", "Sweet, warming and meat-free.", "Süß, wärmend und ohne Fleisch." },

            // ---------------- hides
            new[] { "wf_bearhide", "Brown bear hide", "Braunbärfell" },
            new[] { "wf_polarbearhide", "Polar bear hide", "Eisbärfell" },
            new[] { "wf_foxhide", "Fox fur", "Fuchsfell" },
            new[] { "wf_arcticfoxhide", "Arctic fox fur", "Polarfuchsfell" },
            new[] { "wf_staghide", "Roe deer hide", "Rehfell" },
            new[] { "wf_reddeerhide", "Red deer hide", "Rothirschhaut" },
            new[] { "wf_beaverpelt", "Beaver pelt", "Biberfell" },
            new[] { "wf_reindeerhide", "Reindeer hide", "Rentierfell" },
            new[] { "wf_boarhide", "Wild boar hide", "Wildschweinschwarte" },
            new[] { "wf_rabbithide", "Rabbit fur", "Kaninchenfell" },
            new[] { "wf_timberwolfhide", "Timber wolf pelt", "Grauwolfspelz" },
            new[] { "wf_badgerpelt", "Badger pelt", "Dachsfell" },
            new[] { "wf_hide_desc", "Raw hide. Tan it at a tannery or make a rug from it.", "Rohes Fell. In der Gerberei verarbeiten oder einen Teppich daraus machen." },

            // ---------------- trophies
            new[] { "wf_trophybrownbear", "Brown bear trophy", "Braunbär-Trophäe" },
            new[] { "wf_trophypolarbear", "Polar bear trophy", "Eisbär-Trophäe" },
            new[] { "wf_trophyfox", "Red fox trophy", "Rotfuchs-Trophäe" },
            new[] { "wf_trophyarcticfox", "Arctic fox trophy", "Polarfuchs-Trophäe" },
            new[] { "wf_trophystag", "Roe buck trophy", "Rehbock-Trophäe" },
            new[] { "wf_trophyreddeer", "Red deer trophy", "Rothirsch-Trophäe" },
            new[] { "wf_trophybeaver", "Beaver trophy", "Biber-Trophäe" },
            new[] { "wf_trophyreindeer", "Reindeer trophy", "Rentier-Trophäe" },
            new[] { "wf_trophywildboar", "Wild boar trophy", "Keiler-Trophäe" },
            new[] { "wf_trophyrabbit", "Rabbit trophy", "Kaninchen-Trophäe" },
            new[] { "wf_trophytimberwolf", "Timber wolf trophy", "Grauwolf-Trophäe" },
            new[] { "wf_trophybadger", "Badger trophy", "Dachs-Trophäe" },
            new[] { "wf_trophy_desc", "A hunter's pride. Hang it on an item stand.", "Der Stolz eines Jägers. An einen Gegenstandshalter hängen." },

            // ---------------- pieces
            new[] { "wf_tannery", "Tannery", "Gerberei" },
            new[] { "wf_tannery_desc", "Scrape, soak and stretch raw hides into useful leathers and pelts.", "Rohe Felle schaben, einweichen und spannen – zu brauchbarem Leder und Pelz." },
            new[] { "wf_trough", "Feeding trough", "Futtertrog" },
            new[] { "wf_trough_desc", "Fill it with the food animals like. Fed animals breed, shy ones slowly lose their fear, and hungry ones come from afar.",
                    "Mit Futter füllen, das Tiere mögen. Satte Tiere vermehren sich, scheue verlieren langsam ihre Angst, und hungrige kommen von weit her." },
            new[] { "wf_rug_desc", "A soft rug made from four hides.", "Ein weicher Teppich aus vier Fellen." },
            new[] { "wf_rug_brownbear", "Brown bear rug", "Braunbärfell-Teppich" },
            new[] { "wf_rug_polarbear", "Polar bear rug", "Eisbärfell-Teppich" },
            new[] { "wf_rug_fox", "Fox rug", "Fuchsfell-Teppich" },
            new[] { "wf_rug_arcticfox", "Arctic fox rug", "Polarfuchs-Teppich" },
            new[] { "wf_rug_deer", "Roe deer rug", "Rehfell-Teppich" },
            new[] { "wf_rug_reddeer", "Red deer rug", "Rothirsch-Teppich" },
            new[] { "wf_rug_beaver", "Beaver fur rug", "Biberfell-Teppich" },
            new[] { "wf_rug_reindeer", "Reindeer rug", "Rentierfell-Teppich" },
            new[] { "wf_rug_wildboar", "Wild boar rug", "Wildschwein-Teppich" },
            new[] { "wf_rug_rabbit", "Rabbit fur rug", "Kaninchenfell-Teppich" },
            new[] { "wf_rug_timberwolf", "Timber wolf rug", "Grauwolf-Teppich" },
            new[] { "wf_rug_badger", "Badger fur rug", "Dachsfell-Teppich" },

            // ---------------- hover
            new[] { "wf_hover_male", "<color=#8fc3ff>male</color>, ", "<color=#8fc3ff>männlich</color>, " },
            new[] { "wf_hover_female", "<color=#ffa0c8>female</color>, ", "<color=#ffa0c8>weiblich</color>, " },
            new[] { "wf_hover_fed", "fed", "satt" },
            new[] { "wf_hover_hungry", "hungry", "hungrig" },
            new[] { "wf_hover_pregnant", "<color=#ffd280>pregnant</color> – birth in ~{0} min", "<color=#ffd280>trächtig</color> – Geburt in ~{0} min" },
            new[] { "wf_hover_grows", "grows up in ~{0} min", "wird in ~{0} min erwachsen" },
        };

        internal static void Register()
        {
            var en = new Dictionary<string, string>();
            var de = new Dictionary<string, string>();
            foreach (var r in Rows) { en[r[0]] = r[1]; de[r[0]] = r[2]; }
            var loc = LocalizationManager.Instance.GetLocalization();
            loc.AddTranslation("English", en);
            loc.AddTranslation("German", de);
        }

        internal static string T(string key, params object[] args)
        {
            string s = Localization.instance != null ? Localization.instance.Localize("$" + key) : key;
            return args != null && args.Length > 0 ? string.Format(s, args) : s;
        }
    }
}
