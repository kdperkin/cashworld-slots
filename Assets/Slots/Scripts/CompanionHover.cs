using UnityEngine;

namespace CashWorld.Slots
{
    /// <summary>
    /// Gives a decorative companion character (Poseidon, the mermaid) a slow, gentle hover while the game runs, so they
    /// look like they float beside the machine. Motion only; it never touches the reels or the maths. Placement and
    /// sizing come from the scene builder (FloatingCharacter.FitAndCentre).
    /// </summary>
    public class CompanionHover : MonoBehaviour
    {
        public float bobAmount = 0.2f;       // world units up and down
        public float bobSpeed = 0.8f;        // cycles per ~6 seconds
        public float swayDegrees = 3f;       // gentle side-to-side turn
        public float phase = 0f;             // offset so the two characters are not in step

        private Vector3 _anchor;
        private Quaternion _baseRotation;

        private void Start()
        {
            _anchor = transform.position;
            _baseRotation = transform.rotation;
        }

        private void Update()
        {
            float t = Time.time * bobSpeed + phase;
            transform.position = _anchor + Vector3.up * (Mathf.Sin(t) * bobAmount);
            transform.rotation = _baseRotation * Quaternion.Euler(0f, Mathf.Sin(t * 0.6f) * swayDegrees, 0f);
        }
    }
}
