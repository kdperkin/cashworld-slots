using UnityEngine;

namespace CashWorld.Slots
{
    /// <summary>
    /// Sizes and centres a decorative full-body character (Poseidon, the mermaid) for the static display beside the
    /// slot machine. Called by the scene builder, so the scale and position are baked into the scene. Nothing animates,
    /// and nothing here touches the reels or the maths.
    /// </summary>
    public static class FloatingCharacter
    {
        /// <summary>Scales the whole model so it is targetHeight tall, then centres it on its position.</summary>
        public static void FitAndCentre(GameObject go, float targetHeight)
        {
            var bounds = Bounds3(go);
            if (bounds.size.y <= 0.0001f) return;

            go.transform.localScale *= targetHeight / bounds.size.y;

            var target = go.transform.position;
            var centre = Bounds3(go).center;
            go.transform.position = target + (target - centre);
        }

        private static Bounds Bounds3(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            var b = new Bounds(go.transform.position, Vector3.zero);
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
