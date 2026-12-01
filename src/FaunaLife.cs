using System;
using System.Collections.Generic;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Life cycle of every WildFauna animal: feeding state, domestication of shy animals, courtship, pregnancy,
    /// birth and the family that comes along with a world-spawned male. Runs on the ZDO owner only.
    /// Hunger uses the vanilla taming variables (<c>ZDOVars.s_tameLastFeeding</c>, <c>s_tameTimeLeft</c>) so the
    /// vanilla hover text (tameness %, hungry/happy) stays correct.
    /// </summary>
    public class FaunaLife : MonoBehaviour
    {
        public string SpeciesId;
        public int SexId;
        public EffectList LoveEffects = new EffectList();
        public EffectList BirthEffects = new EffectList();

        internal static readonly List<FaunaLife> Instances = new List<FaunaLife>();
        /// <summary>True while <c>SpawnSystem.Spawn</c> instantiates a creature (set by a Harmony patch).</summary>
        internal static bool WorldSpawnActive;

        private static readonly int ZLove = "wf_love".GetStableHashCode();
        private static readonly int ZPregnant = "wf_pregnant".GetStableHashCode();
        private static readonly int ZFamily = "wf_family".GetStableHashCode();

        internal SpeciesDef Def;
        internal Sex Sex => (Sex)SexId;
        internal bool IsAdult => Sex != Sex.Young;

        private ZNetView _nview;
        private Character _character;
        private BaseAI _ai;
        private Tameable _tameable;
        private bool _familyPending;
        private int _tick;
        private bool _rpcs;
        private float _eatWait;

        private const float TickSeconds = 10f;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _character = GetComponent<Character>();
            _ai = GetComponent<BaseAI>();
            _tameable = GetComponent<Tameable>();
            Def = Species.Get(SpeciesId);
            if (_tameable != null)
            {
                _tameable.m_fedDuration = Cfg.FedMinutes.Value * 60f;
                if (Def != null) _tameable.m_tamingTime = Def.TamingMinutes * 60f * Cfg.TamingMultiplier.Value * (Sex == Sex.Young ? 0.5f : 1f);
            }
            var grow = GetComponent<Growup>();
            if (grow != null) grow.m_growTime = Cfg.GrowMinutes.Value * 60f;
            if (WorldSpawnActive && Def != null && Sex == Def.Leader) _familyPending = true;   // lone males bring no family
            Instances.Add(this);
            RegisterRpcs();
        }

        private void OnDestroy() => Instances.Remove(this);

        /// <summary>Wild (untamed, living) WildFauna animals within <paramref name="range"/> of a point.</summary>
        internal static int WildNear(Vector3 p, float range)
        {
            int n = 0; float r2 = range * range;
            foreach (var l in Instances)
            {
                if (l == null || l._character == null || l._character.IsDead() || l._character.IsTamed()) continue;
                var d = l.transform.position - p; d.y = 0f;
                if (d.sqrMagnitude >= r2) continue;
                n++;
                // a leader that has just spawned brings its family a moment later: count it already
                if (l._familyPending && l.Def != null && Cfg.FamilyGroups.Value)
                    n += Mathf.RoundToInt((l.Def.FemalesMin + l.Def.FemalesMax + l.Def.YoungMin + l.Def.YoungMax) * 0.5f);
            }
            return n;
        }

        private void Start()
        {
            if (_nview == null || !_nview.IsValid()) return;
            RegisterRpcs();
            InvokeRepeating(nameof(Tick), UnityEngine.Random.Range(2f, TickSeconds), TickSeconds);
            if (_familyPending && _nview.IsOwner()) SpawnFamily();
            // the world spawner marks what it spawns at night only (badgers) to walk off and vanish at dawn, like the
            // night monsters; our animals live there - and the mother's family would stay behind without her
            if (_nview.IsOwner() && _ai is MonsterAI mai && mai.DespawnInDay()) mai.SetDespawnInDay(false);
        }

        private bool Ready => _nview != null && _nview.IsValid() && _nview.IsOwner() && Def != null && _character != null && !_character.IsDead();

        // ------------------------------------------------------------------ feeding

        internal bool IsFed()
        {
            if (_nview == null || !_nview.IsValid()) return false;
            long t = _nview.GetZDO().GetLong(ZDOVars.s_tameLastFeeding, 0L);
            if (t == 0L) return false;
            return (ZNet.instance.GetTime() - new DateTime(t)).TotalSeconds < Cfg.FedMinutes.Value * 60f;
        }

        internal bool Likes(string prefabName) => Def?.Diet != null && Array.IndexOf(Def.Diet, prefabName) >= 0;

        internal bool Likes(ItemDrop.ItemData item)
        {
            if (item?.m_dropPrefab == null) return false;
            return Likes(item.m_dropPrefab.name);
        }

        /// <summary>Marks the animal as fed (any client: forwarded to the owner).</summary>
        internal void Feed()
        {
            if (_nview == null || !_nview.IsValid()) return;
            if (_nview.IsOwner()) _nview.GetZDO().Set(ZDOVars.s_tameLastFeeding, ZNet.instance.GetTime().Ticks);
            else _nview.InvokeRPC("WF_Feed");
        }

        private void RPC_Feed(long sender)
        {
            if (_nview.IsOwner()) _nview.GetZDO().Set(ZDOVars.s_tameLastFeeding, ZNet.instance.GetTime().Ticks);
        }

        /// <summary>Eat from a trough within feeding range, if hungry. Returns true if something was eaten.</summary>
        internal bool TryFeedFromTrough()
        {
            if (IsFed() || Time.time < _eatWait) return false;
            var trough = FaunaTrough.FindFor(this, transform.position, Cfg.TroughFeedRange.Value, out var item);
            if (trough == null) return false;
            _eatWait = Time.time + 3f;       // the answer of a trough that another player's game runs takes a moment
            // the trough's owner takes the food out and then marks this animal as fed (see FaunaTrough.RPC_Eat): with
            // several players two animals can no longer eat the same last carrot
            trough.Eat(item, _nview.GetZDO().m_uid);
            _tameable?.m_sootheEffect.Create(transform.position, transform.rotation);
            return true;
        }

        // ------------------------------------------------------------------ tick

        private void Tick()
        {
            if (!Ready) return;
            _tick++;
            TryFeedFromTrough();
            if (IsAdult && Def.Kind == Kind.Prey) Domesticate();
            if (Cfg.Breeding.Value && Sex == Sex.Female && _tick % 3 == 0) Breed();
        }

        private bool IsAlerted() => _ai != null && _ai.IsAlerted();

        private void Domesticate()
        {
            if (_character.IsTamed() || !IsFed() || IsAlerted() || _tameable == null) return;
            var zdo = _nview.GetZDO();
            float left = zdo.GetFloat(ZDOVars.s_tameTimeLeft, _tameable.m_tamingTime) - TickSeconds;
            zdo.Set(ZDOVars.s_tameTimeLeft, Mathf.Max(0f, left));
            if (left > 0f) { _tameable.m_sootheEffect.Create(transform.position, transform.rotation); return; }
            _character.SetTamed(true);
            _tameable.m_tamedEffect.Create(transform.position, transform.rotation);
            var player = Player.GetClosestPlayer(transform.position, 30f);
            if (player != null) player.Message(MessageHud.MessageType.Center, _character.m_name + " $hud_tamedone");
        }

        // ------------------------------------------------------------------ breeding

        internal bool IsPregnant() => _nview != null && _nview.IsValid() && _nview.GetZDO().GetLong(ZPregnant, 0L) != 0L;

        internal float PregnancyLeftSeconds()
        {
            long t = _nview.GetZDO().GetLong(ZPregnant, 0L);
            if (t == 0L) return 0f;
            double done = (ZNet.instance.GetTime() - new DateTime(t)).TotalSeconds;
            return Mathf.Max(0f, (float)(Cfg.PregnancyMinutes.Value * 60.0 - done));
        }

        private void Breed()
        {
            var zdo = _nview.GetZDO();
            if (IsPregnant())
            {
                if (PregnancyLeftSeconds() <= 0f) GiveBirth();
                return;
            }
            if (IsAlerted()) return;
            bool fed = IsFed();
            if (!fed)
            {
                // wild animals may breed on their own, rarely
                if (!Cfg.WildBreeding.Value || _character.IsTamed() || UnityEngine.Random.value > 0.15f) return;
            }
            else if (UnityEngine.Random.value > 0.66f) return;

            if (CountNear(Def.Id, transform.position, Cfg.PenRange.Value, null) >= Cfg.MaxPerPen.Value) return;
            if (CountNear(Def.Id, transform.position, Cfg.PartnerRange.Value, Sex.Male) == 0) return;

            LoveEffects.Create(transform.position, transform.rotation);
            int love = zdo.GetInt(ZLove) + 1;
            if (love >= Cfg.LovePoints.Value)
            {
                zdo.Set(ZLove, 0);
                zdo.Set(ZPregnant, ZNet.instance.GetTime().Ticks);
            }
            else zdo.Set(ZLove, love);
        }

        private void GiveBirth()
        {
            _nview.GetZDO().Set(ZPregnant, 0L);
            var prefab = ZNetScene.instance.GetPrefab(Def.PrefabName(Sex.Young));
            if (prefab == null) return;
            var dir = -transform.forward;
            var pos = transform.position + dir * Mathf.Max(0.6f, Def.ScaleF * 1.2f);
            var go = Instantiate(prefab, pos, Quaternion.LookRotation(transform.forward));
            var ch = go.GetComponent<Character>();
            if (ch != null)
            {
                ch.SetLevel(Mathf.Max(1, _character.GetLevel()));
                if (_character.IsTamed()) ch.SetTamed(true);
            }
            MarkFamilyDone(go);
            BirthEffects.Create(go.transform.position, Quaternion.identity);
        }

        internal static int CountNear(string species, Vector3 pos, float range, Sex? sex)
        {
            int n = 0; float r2 = range * range;
            foreach (var l in Instances)
            {
                if (l == null || l.SpeciesId != species) continue;
                if (sex.HasValue && l.Sex != sex.Value) continue;
                if (l._character != null && l._character.IsDead()) continue;
                if ((l.transform.position - pos).sqrMagnitude <= r2) n++;
            }
            return n;
        }

        internal static FaunaLife Nearest(string species, Vector3 pos, float range, Sex sex, FaunaLife except)
        {
            FaunaLife best = null; float bestD = range * range;
            foreach (var l in Instances)
            {
                if (l == null || l == except || l.SpeciesId != species || l.Sex != sex) continue;
                float d = (l.transform.position - pos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = l; }
            }
            return best;
        }

        // ------------------------------------------------------------------ family spawn

        private static void MarkFamilyDone(GameObject go)
        {
            var nv = go.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid()) nv.GetZDO().Set(ZFamily, true);
        }

        private void SpawnFamily()
        {
            _familyPending = false;
            var zdo = _nview.GetZDO();
            if (zdo.GetBool(ZFamily)) return;
            zdo.Set(ZFamily, true);
            if (!Cfg.FamilyGroups.Value || Def == null) return;
            int females = UnityEngine.Random.Range(Def.FemalesMin, Def.FemalesMax + 1);
            int young = UnityEngine.Random.Range(Def.YoungMin, Def.YoungMax + 1);
            if (Def.Social == Social.Pack && females == 0) young = Mathf.Min(young, 1);   // a lone pack male rarely has young
            float lead = Def.ScaleFor(Def.Leader);
            SpawnMembers(Def.PrefabName(Sex.Female), females, 2.5f + lead * 1.5f);
            SpawnMembers(Def.PrefabName(Sex.Young), young, 1.5f + lead);
        }

        private void SpawnMembers(string prefabName, int count, float radius)
        {
            if (count <= 0) return;
            var prefab = ZNetScene.instance.GetPrefab(prefabName);
            if (prefab == null) return;
            for (int i = 0; i < count; i++)
            {
                var pos = transform.position + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward *
                          UnityEngine.Random.Range(radius * 0.5f, radius);
                if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(pos, out float h)) pos.y = h + 0.3f;
                else pos.y = transform.position.y + 0.3f;
                var go = Instantiate(prefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                MarkFamilyDone(go);
            }
        }

        // ------------------------------------------------------------------ RPC / hover

        internal void RegisterRpcs()
        {
            if (_rpcs || _nview == null || !_nview.IsValid()) return;
            _nview.Register("WF_Feed", RPC_Feed);
            _rpcs = true;
        }

        internal string HoverInfo()
        {
            if (_nview == null || !_nview.IsValid() || Def == null) return "";
            var sb = new System.Text.StringBuilder();
            if (Sex == Sex.Young)
            {
                var grow = GetComponent<Growup>();
                if (grow != null && _ai != null)
                {
                    float left = grow.m_growTime - (float)_ai.GetTimeSinceSpawned().TotalSeconds;
                    sb.Append("\n").Append(Loc.T("wf_hover_grows", Minutes(left)));
                }
                return sb.ToString();
            }
            sb.Append("\n").Append(Loc.T(Sex == Sex.Male ? "wf_hover_male" : "wf_hover_female"));
            sb.Append(IsFed() ? Loc.T("wf_hover_fed") : Loc.T("wf_hover_hungry"));
            if (Sex == Sex.Female && IsPregnant())
                sb.Append("\n").Append(Loc.T("wf_hover_pregnant", Minutes(PregnancyLeftSeconds())));
            return sb.ToString();
        }

        private static string Minutes(float seconds) => Mathf.Max(1, Mathf.CeilToInt(seconds / 60f)).ToString();
    }
}
