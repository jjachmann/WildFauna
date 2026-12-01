using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Vanilla animations also key bone scale (Bjørn's clips shrink its bones, the wolf's ears are squashed), which
    /// distorts a procedural body skinned to the same bones. After the Animator ran, every bone of our body gets its
    /// rest scale back (plus a sculpt factor, if any). Positions and rotations stay animated.
    /// </summary>
    public class BoneScaleGuard : MonoBehaviour
    {
        public Transform[] Bones;
        public Vector3[] Rest;

        internal void Setup(Transform[] bones)
        {
            Bones = bones;
            Rest = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++) Rest[i] = bones[i] != null ? bones[i].localScale : Vector3.one;
        }

        private void LateUpdate()
        {
            if (Bones == null) return;
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i];
                if (b != null && b.localScale != Rest[i]) b.localScale = Rest[i];
            }
        }
    }
}
