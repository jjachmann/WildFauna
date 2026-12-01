using UnityEngine;

namespace WildFauna
{
    /// <summary>
    /// Keeps a procedural tail (squirrel) oriented by the animal's body instead of its hip bone: an upright plume
    /// behind the back while it stands or sits, lowered towards horizontal (held out behind) when it runs.
    /// The tail stays parented to the hips, so it follows the body position.
    /// </summary>
    public class TailPose : MonoBehaviour
    {
        public float RunAngle = 70f;      // degrees the plume tips backwards at full run
        public float RunSpeed = 4f;       // m/s at which the full angle is reached

        private Transform _root;
        private Vector3 _lastPos;
        private float _speed, _angle;

        private void Awake()
        {
            var ch = GetComponentInParent<Character>();
            _root = ch != null ? ch.transform : transform.root;
            _lastPos = _root.position;
        }

        private void LateUpdate()
        {
            if (_root == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var v = (_root.position - _lastPos) / dt; v.y = 0f;
            _lastPos = _root.position;
            _speed = Mathf.Lerp(_speed, v.magnitude, 1f - Mathf.Exp(-dt * 4f));
            float target = Mathf.Clamp01(_speed / RunSpeed) * RunAngle;
            _angle = Mathf.Lerp(_angle, target, 1f - Mathf.Exp(-dt * 5f));
            // rotating about the body's right axis by a negative angle tips the plume's top backwards
            transform.rotation = _root.rotation * Quaternion.Euler(-_angle, 0f, 0f);
        }
    }
}
