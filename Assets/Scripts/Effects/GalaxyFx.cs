using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Procedural visual effects for Galaxy Raid: flashes, lightning bolts, beams, coin bursts and camera shake.
    /// Everything is built in code, so no art files are needed.
    /// </summary>
    public static class GalaxyFx
    {
        private static Mesh _sphere;
        private static Material _coin;

        public static Mesh SphereMesh
        {
            get
            {
                if (_sphere == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    _sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Object.Destroy(tmp);
                }
                return _sphere;
            }
        }

        public static Material GlowMaterial(Color color, float emission, float alpha = 1f)
        {
            // Copy a template material from Resources: a web build drops shaders that are only looked up by name.
            var m = RuntimeMaterials.New(alpha < 0.999f ? "GlowLitTransparent" : "GlowLit", "Universal Render Pipeline/Lit");
            if (alpha < 0.999f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3100;
            }
            var c = color; c.a = alpha;
            m.SetColor("_BaseColor", c);
#if UNITY_WEBGL && !UNITY_EDITOR
            // The web build draws without the HDR glow, so strong emission turns every orb flat white.
            // Keep the brightness just under white so the colour still shows.
            emission = Mathf.Min(emission, 1.1f);
#endif
            m.SetColor("_EmissionColor", color * emission);
            m.EnableKeyword("_EMISSION");
            return m;
        }

        public static Material LineMaterial(Color color)
        {
            var m = RuntimeMaterials.New("Line", "Sprites/Default");
            m.color = color;
            return m;
        }

        // ---------------- Screen helpers ----------------

        public static bool OnScreen(Vector3 world, float margin = 0.02f)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x > margin && v.x < 1f - margin && v.y > margin && v.y < 1f - margin;
        }

        public static List<FishCreature> AliveOnScreen()
        {
            var list = new List<FishCreature>();
            foreach (var f in FishCreature.Active)
                if (f != null && !f.IsDead && OnScreen(f.transform.position)) list.Add(f);
            return list;
        }

        /// <summary>World point on the swim plane (z = 0) for a viewport position.</summary>
        public static Vector3 ViewportToLane(float x, float y)
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
            var ray = cam.ViewportPointToRay(new Vector3(x, y, 0f));
            var plane = new Plane(-cam.transform.forward, Vector3.zero);
            return plane.Raycast(ray, out float d) ? ray.GetPoint(d) : Vector3.zero;
        }

        // ---------------- Effects ----------------

        public static void Flash(Vector3 pos, float radius, Color color, float duration = 0.5f, float emission = 4f)
        {
            // Flashes now play the CashWorld effect art (jackpot / vortex / singularity by colour) instead of a glowing ball.
            CasinoFx.Burst(pos, radius, color, duration);
        }

        /// <summary>The old glowing-ball flash, kept in case it is wanted somewhere.</summary>
        public static void FlashBall(Vector3 pos, float radius, Color color, float duration = 0.5f, float emission = 4f)
        {
            var go = new GameObject("FX_Flash");
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = SphereMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GlowMaterial(color, emission, 0.55f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<FxFlash>().Init(radius, duration);
        }

        public static void Bolt(Vector3 a, Vector3 b, Color color, float width = 0.25f, float duration = 0.35f, int segments = 10, float jitter = 0.9f)
        {
            var go = new GameObject("FX_Bolt");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial(color);
            lr.positionCount = segments + 1;
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            lr.startColor = color;
            lr.endColor = Color.white;
            lr.numCapVertices = 2;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (i > 0 && i < segments) p += (Vector3)(Random.insideUnitCircle * jitter);
                lr.SetPosition(i, p);
            }
            go.AddComponent<FxFade>().Init(duration, lr);
        }

        public static GameObject Beam(Vector3 from, Vector3 to, Color color, float width, float duration)
        {
            var go = new GameObject("FX_Beam");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial(color);
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = width;
            lr.endWidth = width * 1.4f;
            lr.startColor = Color.white;
            lr.endColor = color;
            lr.numCapVertices = 6;
            go.AddComponent<FxFade>().Init(duration, lr);
            return go;
        }

        public static void CoinBurst(Vector3 pos, int count)
        {
            count = Mathf.Clamp(count, 3, 40);
            if (_coin == null) _coin = GlowMaterial(new Color(1f, 0.8f, 0.15f), 3f);
            var mat = _coin;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FX_Coin");
                go.transform.position = pos;
                go.transform.localScale = new Vector3(0.45f, 0.45f, 0.12f);
                go.AddComponent<MeshFilter>().sharedMesh = SphereMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<FxCoin>().Init(Random.insideUnitSphere * 7f + Vector3.up * 5f);
            }
        }

        public static void Shake(float strength, float duration)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var s = cam.GetComponent<FxCameraShake>();
            if (s == null) s = cam.gameObject.AddComponent<FxCameraShake>();
            s.Kick(strength, duration);
        }
    }

    // ---------------- Small effect components ----------------

    public class FxFlash : MonoBehaviour
    {
        private float _radius, _duration, _t;
        private Material _mat;
        private Color _base, _emit;

        public void Init(float radius, float duration)
        {
            _radius = radius;
            _duration = Mathf.Max(0.05f, duration);
            _mat = GetComponent<Renderer>().sharedMaterial;
            _base = _mat.GetColor("_BaseColor");
            _emit = _mat.GetColor("_EmissionColor");
            transform.localScale = Vector3.one * 0.2f;
        }

        private void Update()
        {
            _t += Time.deltaTime / _duration;
            float grow = Mathf.Sin(Mathf.Clamp01(_t * 1.6f) * Mathf.PI * 0.5f);
            transform.localScale = Vector3.one * (_radius * 2f * grow);
            float fade = 1f - Mathf.Clamp01((_t - 0.35f) / 0.65f);
            var c = _base; c.a = _base.a * fade;
            _mat.SetColor("_BaseColor", c);
            _mat.SetColor("_EmissionColor", _emit * fade);
            if (_t >= 1f) { Destroy(_mat); Destroy(gameObject); }
        }
    }

    public class FxFade : MonoBehaviour
    {
        private float _duration, _t;
        private LineRenderer _lr;
        private Color _a, _b;
        private float _w0, _w1;

        public void Init(float duration, LineRenderer lr)
        {
            _duration = Mathf.Max(0.05f, duration);
            _lr = lr;
            _a = lr.startColor; _b = lr.endColor;
            _w0 = lr.startWidth; _w1 = lr.endWidth;
        }

        private void Update()
        {
            _t += Time.deltaTime / _duration;
            float k = 1f - Mathf.Clamp01(_t);
            if (_lr != null)
            {
                var a = _a; a.a *= k; var b = _b; b.a *= k;
                _lr.startColor = a; _lr.endColor = b;
                _lr.startWidth = _w0 * (0.4f + 0.6f * k);
                _lr.endWidth = _w1 * (0.4f + 0.6f * k);
            }
            if (_t >= 1f)
            {
                if (_lr != null) Destroy(_lr.sharedMaterial);
                Destroy(gameObject);
            }
        }
    }

    public class FxCoin : MonoBehaviour
    {
        private Vector3 _v;
        private float _t;

        public void Init(Vector3 velocity) { _v = velocity; }

        private void Update()
        {
            _t += Time.deltaTime;
            _v += Vector3.down * 14f * Time.deltaTime;
            transform.position += _v * Time.deltaTime;
            transform.Rotate(0f, 720f * Time.deltaTime, 0f, Space.Self);
            transform.localScale = Vector3.Lerp(new Vector3(0.45f, 0.45f, 0.12f), Vector3.zero, Mathf.Clamp01((_t - 0.6f) / 0.4f));
            if (_t > 1f) Destroy(gameObject);
        }
    }

    public class FxCameraShake : MonoBehaviour
    {
        private Vector3 _home;
        private bool _hasHome;
        private float _strength, _left;

        public void Kick(float strength, float duration)
        {
            if (!_hasHome) { _home = transform.localPosition; _hasHome = true; }
            _strength = Mathf.Max(_strength, strength);
            _left = Mathf.Max(_left, duration);
        }

        private void LateUpdate()
        {
            if (!_hasHome) return;
            if (_left > 0f)
            {
                _left -= Time.deltaTime;
                transform.localPosition = _home + (Vector3)(Random.insideUnitCircle * _strength);
                _strength = Mathf.MoveTowards(_strength, 0f, Time.deltaTime * _strength * 2f);
            }
            else
            {
                transform.localPosition = _home;
                _strength = 0f;
            }
        }
    }
}
