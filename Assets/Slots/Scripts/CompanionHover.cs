using UnityEngine;

namespace CashWorld.Slots
{
    /// <summary>
    /// Gives a decorative companion character (Poseidon, the mermaid) a slow floating motion while the game runs: a gentle
    /// bob, a soft roll and tilt, and a slight breathing swell. The models are single meshes, so the whole body moves
    /// together; separate tail and arm motion would need a rig. Motion only; it never touches the reels or the maths.
    /// Placement and sizing come from the scene builder.
    /// </summary>
    public class CompanionHover : MonoBehaviour
    {
        public float bobAmount = 0.25f;      // world units up and down
        public float bobSpeed = 0.7f;        // radians-per-second factor
        public float rollDegrees = 2.5f;     // soft side-to-side roll
        public float tiltDegrees = 1.5f;     // soft forward-back tilt
        public float breathe = 0.012f;       // fraction of size, gentle swell
        public float phase = 0f;             // offset so the two characters are not in step

        private Vector3 _anchor;
        private Vector3 _baseScale;
        private Quaternion _baseRotation;

        private void Start()
        {
            _anchor = transform.position;
            _baseScale = transform.localScale;
            _baseRotation = transform.rotation;
        }

        private void Update()
        {
            float t = Time.time * bobSpeed + phase;
            transform.position = _anchor + Vector3.up * (Mathf.Sin(t) * bobAmount);
            transform.rotation = _baseRotation * Quaternion.Euler(Mathf.Sin(t * 0.5f) * tiltDegrees, 0f, Mathf.Sin(t * 0.8f) * rollDegrees);
            transform.localScale = _baseScale * (1f + Mathf.Sin(t * 1.1f) * breathe);
        }
    }
}
