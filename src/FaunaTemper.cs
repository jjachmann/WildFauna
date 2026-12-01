using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// How an animal that can fight meets people, as its real counterpart does.
    /// Defensive: leaves people alone until they come too close, hurt it or hurt one of its kind (brown bear, wild
    /// boar, badger - a sow or a she-bear with young keeps a much wider distance).
    /// Pack: dangerous in company - two or more adults attack on sight, a lone animal only defends itself, and all of
    /// them go for a badly wounded wanderer (wolves).
    /// Hunter: people are prey, always (polar bear).
    /// </summary>
    internal enum Temper { Defensive, Pack, Hunter }

    /// <summary>
    /// Temperament of the fighting species. The vanilla MonsterAI attacks every enemy it senses; here a calm animal
    /// simply is no enemy of people (and of their tamed animals) until something provokes it.
    /// </summary>
    public class FaunaTemper : MonoBehaviour
    {
        internal static readonly Dictionary<Character, FaunaTemper> ByChar = new Dictionary<Character, FaunaTemper>();
        internal static readonly Dictionary<BaseAI, FaunaTemper> ByAI = new Dictionary<BaseAI, FaunaTemper>();

        private static readonly Action<BaseAI, Vector3> LookAtFn =
            AccessTools.MethodDelegate<Action<BaseAI, Vector3>>(AccessTools.Method(typeof(BaseAI), "LookAt", new[] { typeof(Vector3) }));
        private static readonly System.Reflection.MethodInfo SetAlertedFn = AccessTools.Method(typeof(BaseAI), "SetAlerted", new[] { typeof(bool) });

        private Character _ch; private BaseAI _ai; private FaunaLife _life; private ZNetView _nview;
        private SpeciesDef _def;
        private float _until;                 // hostile to people until this time
        private float _timer, _groupTimer, _nextWarn;
        private bool _pack, _young, _warned;
        private Player _watched;

        private SpeciesDef Def => _def ?? (_def = _life != null ? Species.Get(_life.SpeciesId) : null);

        /// <summary>For tests: hostile to people right now?</summary>
        internal bool Provoked => Time.time < _until;

        private void Awake()
        {
            _ch = GetComponent<Character>(); _ai = GetComponent<BaseAI>(); _life = GetComponent<FaunaLife>(); _nview = GetComponent<ZNetView>();
            if (_ch != null) ByChar[_ch] = this;
            if (_ai != null) ByAI[_ai] = this;
            _timer = UnityEngine.Random.Range(0f, 0.5f);
            // (here and not on the prefab: the setting may come from the server, after the prefabs were made)
            if (Cfg.Temperament.Value && _ai is MonsterAI fighter && Def != null)
            {
                if (Def.Temper == Temper.Hunter)
                {
                    // people are prey: sees them from far away and no camp fire keeps it off
                    fighter.m_viewRange = Mathf.Max(fighter.m_viewRange, 45f);
                    fighter.m_afraidOfFire = false; fighter.m_avoidFire = false;
                }
                else
                {
                    fighter.m_attackPlayerObjects = false;      // no interest in buildings
                    fighter.m_fleeIfLowHealth = Def.FleeHealth;
                }
            }
        }

        private static readonly int ZProvoked = "wf_provoked".GetStableHashCode();
        private bool _rpc;

        private void Start() => RegisterRpc();

        private void RegisterRpc()
        {
            if (_rpc || _nview == null || !_nview.IsValid()) return;
            _nview.Register<ZDOID, float>("WF_Provoke", RPC_Provoke);
            _rpc = true;
        }

        private void RPC_Provoke(long sender, ZDOID by, float seconds)
        {
            if (!_nview.IsOwner()) return;
            var go = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(by) : null;
            var ch = go != null ? go.GetComponent<Character>() : null;
            if (ch != null) Provoke(ch, seconds);
            else if (_ch != null && !_ch.IsTamed()) { _until = Mathf.Max(_until, Time.time + Mathf.Clamp(seconds, 0f, 60f)); _watched = null; Persist(); }
        }

        /// <summary>Keeps the end of the provocation with the animal (world time), so another player's game that takes
        /// the animal over mid-fight knows about it. Written only when it moves by a few seconds.</summary>
        private void Persist()
        {
            if (_nview == null || !_nview.IsValid() || !_nview.IsOwner() || ZNet.instance == null) return;
            long want = ZNet.instance.GetTime().AddSeconds(Mathf.Max(0f, _until - Time.time)).Ticks;
            var zdo = _nview.GetZDO();
            if (want - zdo.GetLong(ZProvoked, 0L) > 3 * TimeSpan.TicksPerSecond) zdo.Set(ZProvoked, want);
        }

        private void Restore()
        {
            if (ZNet.instance == null) return;
            long end = _nview.GetZDO().GetLong(ZProvoked, 0L);
            if (end == 0L) return;
            double left = (new DateTime(end) - ZNet.instance.GetTime()).TotalSeconds;
            if (left > 0.0 && left < 120.0) _until = Mathf.Max(_until, Time.time + (float)left);
        }

        private void OnDestroy()
        {
            if (_ch != null) ByChar.Remove(_ch);
            if (_ai != null) ByAI.Remove(_ai);
        }

        /// <summary>Does this animal treat <paramref name="b"/> as an enemy (given that the vanilla factions say so)?</summary>
        internal bool HostileTo(Character b)
        {
            if (!Cfg.Temperament.Value || _ch == null || _ch.IsTamed()) return true;
            if (!b.IsPlayer() && !b.IsTamed()) return true;          // other wildlife and monsters: the vanilla factions
            var def = Def;
            if (def == null || Time.time < _until) return true;
            switch (def.Temper)
            {
                case Temper.Hunter: return true;
                case Temper.Pack: return _pack;
                default: return false;
            }
        }

        internal void Provoke(Character by, float seconds)
        {
            if (by == null || _ch == null || _ch.IsTamed()) return;
            if (!by.IsPlayer() && !by.IsTamed()) return;
            if (_nview != null && _nview.IsValid() && !_nview.IsOwner())
            {
                // this game does not run the animal (another player's does): tell its owner
                RegisterRpc();
                _nview.InvokeRPC("WF_Provoke", by.GetZDOID(), seconds);
                return;
            }
            _until = Mathf.Max(_until, Time.time + seconds);
            _watched = null;
            Persist();
        }

        /// <summary>An animal was hurt: it and every fighter of its kind nearby turn on the attacker (the she-bear
        /// defends her cubs, the sounder its piglets, the pack its members).</summary>
        internal static void Defend(FaunaLife victim, Character attacker)
        {
            if (victim == null || attacker == null || ByChar.Count == 0) return;
            var pos = victim.transform.position;
            foreach (var t in ByChar.Values)
            {
                if (t == null || t._life == null || t._life.SpeciesId != victim.SpeciesId) continue;
                if ((t.transform.position - pos).sqrMagnitude > 25f * 25f) continue;
                t.Provoke(attacker, 30f);
            }
        }

        /// <summary>Idle behaviour while somebody stands inside the warning distance: stop and stare.</summary>
        internal static bool Watch(BaseAI ai)
        {
            if (!ByAI.TryGetValue(ai, out var t) || t._watched == null) return false;
            ai.StopMoving();
            LookAtFn(ai, t._watched.GetEyePoint());
            return true;
        }

        private void Alert(bool on)
        {
            try { SetAlertedFn?.Invoke(_ai, new object[] { on }); } catch (Exception) { }
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            if (!Cfg.Temperament.Value || _ch == null || _ai == null || _nview == null || !_nview.IsValid() || !_nview.IsOwner()) return;
            if (_ch.IsDead() || _ch.IsTamed()) { _watched = null; return; }
            var def = Def;
            if (def == null) return;
            var pos = transform.position; float now = Time.time;

            _groupTimer -= 0.5f;
            if (_groupTimer <= 0f)
            {
                _groupTimer = 2f;
                Restore();
                _young = def.ProvokeRangeYoung > 0f && FaunaLife.CountNear(def.Id, pos, 18f, Sex.Young) > 0;
                if (def.Temper == Temper.Pack)
                    _pack = FaunaLife.CountNear(def.Id, pos, 25f, Sex.Male) + FaunaLife.CountNear(def.Id, pos, 25f, Sex.Female) >= 2;
            }
            if (def.Temper == Temper.Hunter) return;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.PassiveMobs)) { _watched = null; return; }

            float range = _young ? def.ProvokeRangeYoung : def.ProvokeRange;
            var p = Player.GetClosestPlayer(pos, Mathf.Max(def.ChaseRange, range * 2f));
            if (p == null || p.IsDead() || p.InGhostMode() || p.InDebugFlyMode()) { Relax(); return; }
            float d = Vector3.Distance(p.transform.position, pos) - p.GetRadius() - _ch.GetRadius();
            if (now < _until)
            {
                // as long as the intruder stays around the fight goes on; once out of reach the animal lets go
                if (d < def.ChaseRange) { _until = Mathf.Max(_until, now + 8f); Persist(); }
                _watched = null;
                return;
            }
            bool sensed = d < 2f || _ai.CanSenseTarget(p);
            if (sensed && p.IsCrouching() && !_ai.IsAlerted()) range *= 0.75f;      // a careful approach gets closer
            if (sensed && d < range) { Provoke(p, 15f); _warned = false; return; }
            if (sensed && def.Temper == Temper.Pack && d < 30f && p.GetHealthPercentage() < 0.4f) { Provoke(p, 15f); return; }
            if (sensed && d < range * 1.9f && !(def.Temper == Temper.Pack && _pack))
            {
                // warning: the animal has noticed you - it stops, stares and sounds off
                _watched = p;
                if (now > _nextWarn) { _nextWarn = now + 25f; Alert(true); _warned = true; }
            }
            else Relax();
        }

        private void Relax()
        {
            _watched = null;
            if (_warned) { _warned = false; if (Time.time >= _until) Alert(false); }
        }
    }

    /// <summary>Calm animals are no enemies of people and their tamed animals (the other direction stays vanilla:
    /// they can always be attacked).</summary>
    [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.IsEnemy), typeof(Character), typeof(Character))]
    internal static class IsEnemyTemperPatch
    {
        private static void Postfix(Character a, Character b, ref bool __result)
        {
            if (!__result || FaunaTemper.ByChar.Count == 0) return;
            if (FaunaTemper.ByChar.TryGetValue(a, out var t) && !t.HostileTo(b)) __result = false;
        }
    }

    /// <summary>Hurting a WildFauna animal provokes it and the fighters of its kind around it.</summary>
    [HarmonyPatch(typeof(BaseAI), "OnDamaged")]
    internal static class OnDamagedTemperPatch
    {
        private static void Postfix(BaseAI __instance, Character attacker)
        {
            if (attacker == null || FaunaTemper.ByChar.Count == 0 || !Cfg.Temperament.Value) return;
            var life = __instance.GetComponent<FaunaLife>();
            if (life != null) FaunaTemper.Defend(life, attacker);
        }
    }
}
