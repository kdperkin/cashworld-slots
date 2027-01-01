using UnityEngine;
using UnityEngine.Scripting;

// Keeps the collider classes in the WebGL build. The slot machine builds its buttons from primitives at run time
// (GameObject.CreatePrimitive), and Unity strips collider classes nothing refers to: without this, SPIN and the
// bet buttons cannot be tapped on the web.
[Preserve]
internal static class KeepColliders
{
    [Preserve]
    private static void Keep(GameObject go)
    {
        go.AddComponent<BoxCollider>(); go.AddComponent<SphereCollider>();
        go.AddComponent<CapsuleCollider>(); go.AddComponent<MeshCollider>();
        Physics.Raycast(Vector3.zero, Vector3.forward, out _, 1f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Touch() { if (Time.frameCount < -1) Keep(null); }   // never runs; only keeps the references alive
}
