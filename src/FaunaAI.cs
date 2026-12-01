using System;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WildFauna
{
    /// <summary>
    /// AI of shy animals (and of all young): vanilla AnimalAI fleeing, plus idle behaviour – young follow their mother,
    /// hungry animals eat suitable food from the ground or walk to a feeding trough, tamed animals stay near a trough.
    /// </summary>
    public class FaunaAI : AnimalAI
    {
        private FaunaLife _life;
        private float _searchTimer;
        private ItemDrop _food;
        private FaunaTrough _trough;
        private static int _itemMask;

        protected override void Awake()
        {
            base.Awake();
            _life = GetComponent<FaunaLife>();
            _searchTimer = Random.Range(1f, 6f);
        }

        /// <summary>Called instead of the vanilla idle movement; false = let vanilla wander.</summary>
        internal bool CustomIdle(float dt)
        {
            if (_life == null || _life.Def == null || m_character == null) return false;
            var pos = transform.position;

            if (_life.Sex == Sex.Young)
            {
                var mother = FaunaLife.Nearest(_life.SpeciesId, pos, 40f, Sex.Female, null);
                if (mother != null)
                {
                    float d = Vector3.Distance(mother.transform.position, pos);
                    if (d > 4f + _life.Def.ScaleF * 2f)
                    {
                        MoveTo(dt, mother.transform.position, 2f + _life.Def.ScaleF, d > 14f);
                        return true;
                    }
                }
            }

            if (!_life.IsFed())
            {
                _searchTimer -= dt;
                if (_searchTimer <= 0f)
                {
                    _searchTimer = Random.Range(6f, 10f);
                    _food = Cfg.EatFromGround.Value ? FindGroundFood(pos, 8f) : null;
                    _trough = null;
                    if (_food == null && Cfg.TroughLureRange.Value > 0f)
                        _trough = FaunaTrough.FindFor(_life, pos, Cfg.TroughLureRange.Value, out _);
                }
                if (_food != null)
                {
                    if (!_food.GetComponent<ZNetView>().IsValid()) { _food = null; return false; }
                    if (MoveTo(dt, _food.transform.position, 0.8f + _life.Def.ScaleFor(_life.Sex) * 0.6f, false))
                    {
                        LookAt(_food.transform.position);
                        if (_food.RemoveOne())
                        {
                            _life.Feed();
                            var hum = m_character as Humanoid;
                            if (hum != null) hum.m_consumeItemEffects.Create(pos, Quaternion.identity);
                        }
                        _food = null;
                    }
                    return true;
                }
                if (_trough != null)
                {
                    if (_trough == null || !_trough.isActiveAndEnabled) { _trough = null; return false; }
                    if (MoveTo(dt, _trough.transform.position, Cfg.TroughFeedRange.Value * 0.5f, false))
                    {
                        LookAt(_trough.transform.position);
                        _life.TryFeedFromTrough();
                        _trough = null;
                    }
                    return true;
                }
            }

            if (SeekPartner(this, _life, dt)) return true;

            if (m_character.IsTamed())
            {
                var home = FaunaTrough.Nearest(pos, 40f);
                if (home != null)
                {
                    RandomMovementArroundPoint(dt, home.transform.position, 9f, false);
                    return true;
                }
            }
            return false;
        }

        private static readonly Func<BaseAI, float, Vector3, float, bool, bool> MoveToFn =
            AccessTools.MethodDelegate<Func<BaseAI, float, Vector3, float, bool, bool>>(
                AccessTools.Method(typeof(BaseAI), "MoveTo", new[] { typeof(float), typeof(Vector3), typeof(float), typeof(bool) }));

        private static readonly Action<BaseAI, float, Vector3, float, bool> AroundFn =
            AccessTools.MethodDelegate<Action<BaseAI, float, Vector3, float, bool>>(
                AccessTools.Method(typeof(BaseAI), "RandomMovementArroundPoint", new[] { typeof(float), typeof(Vector3), typeof(float), typeof(bool) }));

        /// <summary>Tamed WildFauna predators (MonsterAI) stay near the nearest feeding trough, like the shy animals do.</summary>
        internal static bool StayHome(BaseAI ai, float dt)
        {
            var ch = ai.GetComponent<Character>();
            if (ch == null || !ch.IsTamed()) return false;
            var home = FaunaTrough.Nearest(ai.transform.position, 40f);
            if (home == null) return false;
            AroundFn(ai, dt, home.transform.position, 9f, false);
            return true;
        }

        /// <summary>
        /// Courtship approach (any WildFauna AI): a fed, non-pregnant female without a male in partner range walks to
        /// the nearest male of her species within 30 m, so roaming (tamed) animals still find each other.
        /// </summary>
        internal static bool SeekPartner(BaseAI ai, FaunaLife life, float dt)
        {
            if (life == null || life.Def == null || life.Sex != Sex.Female || !Cfg.Breeding.Value) return false;
            if (!life.IsFed() || life.IsPregnant()) return false;
            var pos = ai.transform.position;
            float near = Cfg.PartnerRange.Value * 0.6f;
            if (FaunaLife.CountNear(life.SpeciesId, pos, near, Sex.Male) > 0) return false;
            var male = FaunaLife.Nearest(life.SpeciesId, pos, 30f, Sex.Male, null);
            if (male == null) return false;
            MoveToFn(ai, dt, male.transform.position, near * 0.7f, false);
            return true;
        }

        private ItemDrop FindGroundFood(Vector3 pos, float range)
        {
            if (_itemMask == 0) _itemMask = LayerMask.GetMask("item");
            ItemDrop best = null; float bestD = float.MaxValue;
            foreach (var col in Physics.OverlapSphere(pos, range, _itemMask))
            {
                if (!col.attachedRigidbody) continue;
                var drop = col.attachedRigidbody.GetComponent<ItemDrop>();
                if (drop == null || !_life.Likes(drop.m_itemData) && !_life.Likes(Utils.GetPrefabName(drop.gameObject))) continue;
                var nv = drop.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                float d = (drop.transform.position - pos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = drop; }
            }
            return best;
        }
    }

    [HarmonyPatch(typeof(BaseAI), "IdleMovement")]
    internal static class IdleMovementPatch
    {
        private static bool Prefix(BaseAI __instance, float dt)
        {
            if (__instance is FaunaAI f) return !f.CustomIdle(dt);
            var life = __instance.GetComponent<FaunaLife>();
            if (life == null) return true;
            if (FaunaTemper.Watch(__instance)) return false;
            if (FaunaAI.SeekPartner(__instance, life, dt)) return false;
            if (FaunaAI.StayHome(__instance, dt)) return false;
            return true;
        }
    }
}
