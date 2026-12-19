using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Materials made at run time start from templates in Resources/RuntimeMaterials, so the shaders (and the
    /// shader versions the templates use) are always shipped. A web build drops any shader that is only looked up
    /// by name with Shader.Find, and the effect then fails or draws bright pink.
    /// </summary>
    public static class RuntimeMaterials
    {
        public static Material New(string template, string fallbackShader)
        {
            var t = Resources.Load<Material>("RuntimeMaterials/" + template);
            if (t != null) return new Material(t);
            var s = Shader.Find(fallbackShader);
            if (s == null) { Debug.LogWarning("[CashWorld] missing material template " + template); s = Shader.Find("Sprites/Default"); }
            return new Material(s);
        }
    }
}
