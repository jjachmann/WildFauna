using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Drives a chain of own tail bones (added by <see cref="BodyBuilder"/> where the vanilla rig has no proper tail,
    /// e.g. the red squirrel on the hare rig): the chain keeps its designed rest curve (upright plume) while the
    /// animal stands or sits, is lowered towards horizontal when it runs and flicks a little at rest. Rotations are
    /// local, so the tail still follows the hips of the vanilla animation.
    /// </summary>
    public class TailRig : MonoBehaviour
    {
        public Transform[] Bones;
        public Quaternion[] Rest;
        public Vector3[] Axis;            // lateral axis in each bone's local frame
        public float Sign = 1f;
        public float RunLower = 60f;
        public float RunSpeed = 4f;

        private Character _ch;
        private float _speed, _angle;

        internal void Setup(Vector3 lateralWorld)
        {
            Rest = new Quaternion[Bones.Length];
            Axis = new Vector3[Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
            {
                Rest[i] = Bones[i].localRotation;
                Axis[i] = Quaternion.Inverse(Bones[i].rotation) * lateralWorld.normalized;
            }
            // which sign lowers the tail (moves the tip down/back)?
            if (Bones.Length > 1)
            {
                var b0 = Bones[0].position; var tip = Bones[Bones.Length - 1].position - b0;
                var turned = Quaternion.AngleAxis(10f, lateralWorld) * tip;
                Sign = turned.y < tip.y ? 1f : -1f;
            }
        }

        private void Awake() => _ch = GetComponentInParent<Character>();

        private void LateUpdate()
        {
            if (Bones == null || Rest == null || Bones.Length == 0) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var v = _ch != null ? _ch.GetVelocity() : Vector3.zero; v.y = 0f;
            _speed = Mathf.Lerp(_speed, v.magnitude, 1f - Mathf.Exp(-dt * 4f));
            float target = Mathf.Clamp01(_speed / RunSpeed) * RunLower + Mathf.Sin(Time.time * 1.7f + GetInstanceID()) * 3f;
            _angle = Mathf.Lerp(_angle, target, 1f - Mathf.Exp(-dt * 5f));
            for (int i = 0; i < Bones.Length; i++)
            {
                if (Bones[i] == null) continue;
                float share = i == 0 ? 0.6f : 0.4f / Mathf.Max(1, Bones.Length - 1);
                Bones[i].localRotation = Rest[i] * Quaternion.AngleAxis(_angle * share * Sign, Axis[i]);
            }
        }
    }
}
