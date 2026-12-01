using System;
using System.Collections.Generic;
using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Re-proportions a vanilla rig every frame after the Animator ran: bone offsets are lengthened/shortened and bones
    /// re-scaled, so the vanilla animations drive a differently built animal. Values the Animator did not write this
    /// frame are left alone (no compounding).
    /// </summary>
    public class FaunaSculpt : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public Transform Bone;
            public Vector3 Scale = Vector3.one;
            public float Length = 1f;
            /// <summary>Extra rotation in the bone's own frame (Euler degrees), e.g. a neck carried lower.</summary>
            public Vector3 Rot;
        }

        public List<Entry> Entries = new List<Entry>();
        /// <summary>Body centre bone that is shifted down/up so shortened/lengthened legs still reach the ground.</summary>
        public Transform Center;
        public Vector3 CenterOffset;

        private Vector3[] _lastPos, _lastScale;
        private Quaternion[] _lastRot;
        private Vector3 _lastCenter;
        private bool _init;

        // Captured before the Animator runs: the prefab rest pose already contains the change, so a bone the
        // Animator never writes keeps exactly this value and is not modified again.
        private void Awake() => Init();

        private void Init()
        {
            _init = true;
            _lastPos = new Vector3[Entries.Count];
            _lastScale = new Vector3[Entries.Count];
            _lastRot = new Quaternion[Entries.Count];
            for (int i = 0; i < Entries.Count; i++)
            {
                var b = Entries[i].Bone;
                _lastPos[i] = b != null ? b.localPosition : Vector3.zero;
                _lastScale[i] = b != null ? b.localScale : Vector3.one;
                _lastRot[i] = b != null ? b.localRotation : Quaternion.identity;
            }
            _lastCenter = Center != null ? Center.localPosition : Vector3.zero;
        }

        private void LateUpdate()
        {
            if (!_init) Init();
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                var b = e.Bone;
                if (b == null) continue;
                if (e.Length != 1f)
                {
                    var p = b.localPosition;
                    if (p != _lastPos[i]) { p *= e.Length; b.localPosition = p; _lastPos[i] = p; }
                }
                if (e.Scale != Vector3.one)
                {
                    var s = b.localScale;
                    if (s != _lastScale[i]) { s = Vector3.Scale(s, e.Scale); b.localScale = s; _lastScale[i] = s; }
                }
                if (e.Rot != Vector3.zero)
                {
                    var r = b.localRotation;
                    if (r != _lastRot[i]) { r = r * Quaternion.Euler(e.Rot); b.localRotation = r; _lastRot[i] = r; }
                }
            }
            if (Center != null && CenterOffset != Vector3.zero)
            {
                var p = Center.localPosition;
                if (p != _lastCenter) { p += CenterOffset; Center.localPosition = p; _lastCenter = p; }
            }
        }

        // ------------------------------------------------------------------ prefab setup

        internal static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>
        /// Adds the sculpt component to a creature prefab. Also applies the change to the prefab's rest pose itself
        /// (so icons, the coat painter and attachment points see the final proportions) and computes the
        /// ground correction for changed leg lengths.
        /// </summary>
        internal static FaunaSculpt Setup(GameObject prefab, IEnumerable<BoneMod> mods)
        {
            var visual = prefab.transform.Find("Visual") ?? prefab.transform;
            var list = new List<Entry>();
            foreach (var m in mods)
            {
                var b = Find(visual, m.Bone);
                if (b == null) { WildFaunaPlugin.Log.LogDebug($"{prefab.name}: bone '{m.Bone}' not found"); continue; }
                var existing = list.Find(e => e.Bone == b);
                if (existing != null) { existing.Scale = Vector3.Scale(existing.Scale, m.Scale); existing.Length *= m.Length; existing.Rot += m.Rot; }
                else list.Add(new Entry { Bone = b, Scale = m.Scale, Length = m.Length, Rot = m.Rot });
            }
            if (list.Count == 0) return null;

            // lowest foot before the change
            float footBefore = LowestFoot(visual, prefab.transform);
            foreach (var e in list)
            {
                if (e.Length != 1f) e.Bone.localPosition *= e.Length;
                if (e.Scale != Vector3.one) e.Bone.localScale = Vector3.Scale(e.Bone.localScale, e.Scale);
                if (e.Rot != Vector3.zero) e.Bone.localRotation = e.Bone.localRotation * Quaternion.Euler(e.Rot);
            }
            float footAfter = LowestFoot(visual, prefab.transform);

            var sculpt = visual.gameObject.AddComponent<FaunaSculpt>();
            sculpt.Entries = list;
            var center = Find(visual, "CG") ?? Find(visual, "Hips") ?? Find(visual, "Hip");
            if (center != null && center.parent != null && !float.IsNaN(footBefore) && !float.IsNaN(footAfter))
            {
                // root-space height change of the lowest foot: < 0 when the legs got shorter (feet moved up), so the
                // body has to move down by the same amount (and up for longer legs)
                float dy = footBefore - footAfter;
                if (Mathf.Abs(dy) > 0.002f)
                {
                    var worldDelta = prefab.transform.TransformVector(new Vector3(0f, dy, 0f));
                    sculpt.Center = center;
                    sculpt.CenterOffset = center.parent.InverseTransformVector(worldDelta);
                    center.localPosition += sculpt.CenterOffset;   // rest pose too
                }
            }
            return sculpt;
        }

        private static float LowestFoot(Transform visual, Transform root)
        {
            float min = float.NaN;
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("foot") || n.Contains("toe") || n.Contains("hand"))) continue;
                if (n.EndsWith("_end")) continue;
                float y = root.InverseTransformPoint(t.position).y;
                if (float.IsNaN(min) || y < min) min = y;
            }
            return min;
        }
    }
}
