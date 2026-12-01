using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Procedural trophy head: on an item stand it faces out of the wall with the ears up, no matter how the vanilla
    /// trophy it was cloned from orients its attach point (the stand adds per-item offsets). On the ground it is just
    /// the item's model.
    /// </summary>
    public class TrophyMount : MonoBehaviour
    {
        private void Start()
        {
            if (GetComponentInParent<ItemStand>() == null || transform.parent == null || transform.parent.parent == null) return;
            var mount = transform.parent.parent;       // stand attach point ← item visual ← this head
            transform.rotation = mount.rotation * Quaternion.Euler(90f, 0f, 0f);
            // the mounting point sits inside the plaque: neck stump just in front of the board
            transform.position = mount.position + transform.forward * 0.12f;
        }
    }
}
