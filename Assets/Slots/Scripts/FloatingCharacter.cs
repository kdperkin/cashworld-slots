using UnityEngine;

namespace CashWorld.Slots
{
    /// <summary>
    /// A decorative character that hovers beside the slot machine. On start it scales its model to a target height and
    /// centres it on its spot, then bobs up and down and sways gently. Purely cosmetic: it never touches the reels or the maths.
    /// </summary>
    public class FloatingCharacter : MonoBehaviour
    {
        public float targetHeight = 5.2f;   // world units, roughly the height of the reel window
        public float bobAmount = 0.22f;
        public float bobSpeed = 0.9f;
        public float swayDegrees = 3f;
        public float phase = 0f;            // offsets the motion so the two characters are not in step

        private Vector3 _anchor;
        private Quaternion _baseRotation;

        private void Start()
        {
            FitAndCentre();
            _anchor = transform.position;
            _baseRotation = transform.rotation;
        }

        private void Update()
        {
            float t = Time.time * bobSpeed + phase;
            transform.position = _anchor + Vector3.up * (Mathf.Sin(t) * bobAmount);
            transform.rotation = _baseRotation * Quaternion.Euler(0f, Mathf.Sin(t * 0.6f) * swayDegrees, Mathf.Sin(t * 0.5f) * 1.5f);
        }

        private void FitAndCentre()
        {
            var bounds = Bounds3();
            if (bounds.size.y <= 0.0001f) return;

            transform.localScale *= targetHeight / bounds.size.y;

            // Centre the scaled model on this object's position so the anchor is the middle of the character.
            var target = transform.position;
            var centre = Bounds3().center;
            transform.position = target + (target - centre);
        }

        private Bounds Bounds3()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            var b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in renderers)
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
