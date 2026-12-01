using System.Collections.Generic;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Feeding trough: a small container. Animals within feeding range eat food of their diet from it; hungry, calm
    /// animals further away are lured to it. Eating is forwarded to the trough's owner, who removes the item.
    /// </summary>
    public class FaunaTrough : MonoBehaviour
    {
        public GameObject FillVisual;

        internal static readonly List<FaunaTrough> All = new List<FaunaTrough>();
        private Container _container;
        private ZNetView _nview;
        private float _fillCheck;

        private void Awake()
        {
            _container = GetComponent<Container>();
            _nview = GetComponent<ZNetView>();
            if (_nview != null && _nview.GetZDO() != null) _nview.Register<string, ZDOID>("WF_Eat", RPC_Eat);
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            if (FillVisual == null || Time.time < _fillCheck) return;
            _fillCheck = Time.time + 1f;
            var inv = _container != null ? _container.GetInventory() : null;
            bool full = inv != null && inv.NrOfItems() > 0;
            if (FillVisual.activeSelf != full) FillVisual.SetActive(full);
        }

        private bool Valid => _nview != null && _nview.IsValid() && _container != null && _container.GetInventory() != null;

        internal static FaunaTrough FindFor(FaunaLife life, Vector3 pos, float range, out ItemDrop.ItemData item)
        {
            item = null;
            FaunaTrough best = null; float bestD = range * range;
            foreach (var t in All)
            {
                if (t == null || !t.Valid) continue;
                float d = (t.transform.position - pos).sqrMagnitude;
                if (d > bestD) continue;
                foreach (var it in t._container.GetInventory().GetAllItems())
                {
                    if (!life.Likes(it)) continue;
                    best = t; bestD = d; item = it;
                    break;
                }
            }
            return best;
        }

        internal static FaunaTrough Nearest(Vector3 pos, float range)
        {
            FaunaTrough best = null; float bestD = range * range;
            foreach (var t in All)
            {
                if (t == null || !t.Valid) continue;
                float d = (t.transform.position - pos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        internal void Eat(ItemDrop.ItemData item, ZDOID animal)
        {
            if (!Valid || item == null) return;
            _nview.InvokeRPC("WF_Eat", item.m_shared.m_name, animal);
        }

        /// <summary>On the trough's owner: take one item out and, only if there was one, mark the animal as fed.</summary>
        private void RPC_Eat(long sender, string itemName, ZDOID animal)
        {
            if (!_nview.IsOwner() || _container == null) return;
            var inv = _container.GetInventory();
            var it = inv?.GetItem(itemName);
            if (it == null) return;
            inv.RemoveOneItem(it);
            var go = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(animal) : null;
            var life = go != null ? go.GetComponent<FaunaLife>() : null;
            if (life != null) { life.Feed(); return; }
            // the animal is not loaded here: tell its owner
            var zdo = ZDOMan.instance.GetZDO(animal);
            if (zdo != null) ZRoutedRpc.instance.InvokeRoutedRPC(zdo.GetOwner(), animal, "WF_Feed");
        }
    }
}
