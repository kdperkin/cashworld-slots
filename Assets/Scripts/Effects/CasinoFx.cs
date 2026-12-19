using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The CashWorld effects, rendered from the Meshy effect models into sprites (Resources/FX):
    ///   Laser        - Azure Thunder Cannon: the cannon's shot
    ///   Singularity  - Chromatic Singularity: a hit spark, lightning and blue specials
    ///   CashBlast    - Cash Blast: coins and bills burst out of every catch (bigger win = bigger blast)
    ///   Jackpot      - Jackpot Burst: big wins, bosses, supernova and awaken attacks
    ///   Vortex       - Neon Vortex of Stars: vortex specials, bonus triggers, boss portals
    ///   Meteor       - Inferno Meteor Burst: rockets and meteor attacks
    /// Sprites play as camera-facing cards that pop, spin and fade - cheap enough for phones and WebGL.
    /// </summary>
    public static class CasinoFx
    {
        public enum Kind { Laser, Singularity, CashBlast, Jackpot, Vortex, Meteor }

        private static readonly string[] Files =
            { "FX_Azure_Thunder_Cannon", "FX_Chromatic_Singularity", "FX_Cash_Blast", "FX_Jackpot_Burst", "FX_Neon_Vortex_of_Stars", "FX_Inferno_Meteor_Burst" };

        private static readonly Dictionary<Kind, Material> Mats = new Dictionary<Kind, Material>();
        private static Mesh _quad;

        public static Material Mat(Kind k)
        {
            if (Mats.TryGetValue(k, out var m) && m != null) return m;
            var tex = Resources.Load<Texture2D>("FX/" + Files[(int)k]);
            m = RuntimeMaterials.New("FxSprite", "CashWorld/FxSprite");
            m.name = "FX " + k; m.mainTexture = tex;
            Mats[k] = m;
            return m;
        }

        public static float Aspect(Kind k)
        {
            var t = Mat(k).mainTexture;
            return t != null ? t.width / (float)t.height : 1f;
        }

        public static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "FxQuad" };
                _quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
                _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
                _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        /// <summary>Plays an effect once. height in world units (a small character is about 2).</summary>
        public static FxSprite Play(Kind k, Vector3 pos, float height, float life,
            float scaleFrom = 0.35f, float scaleTo = 1f, float spin = 0f, float roll = 0f, Color? tint = null, float bright = 1.25f, Vector3? drift = null)
        {
            var go = new GameObject("FX_" + k);
            go.transform.position = pos;
            var fx = go.AddComponent<FxSprite>();
            fx.Init(k, height, life, scaleFrom, scaleTo, spin, roll, tint ?? Color.white, tint.HasValue ? 0.45f : 0f, bright, drift ?? Vector3.zero);
            return fx;
        }

        // ---------------- Game moments ----------------

        /// <summary>A shot landed. Small and quick: the big show is saved for wins.</summary>
        public static void HitSpark(Vector3 pos)
        {
            Play(Kind.Singularity, pos, 3.2f, 0.38f, 0.45f, 1.1f, Random.Range(-260f, 260f), Random.Range(0f, 360f), null, 1.1f);
        }

        /// <summary>
        /// The portal that swallows a caught character. bodySize = the character's on-screen size in world units.
        /// A spinning neon vortex opens a bit wider than the body, with a bright core flash.
        /// </summary>
        public static void Portal(Vector3 pos, float bodySize, bool boss)
        {
            float size = Mathf.Max(boss ? 16f : 6.5f, bodySize * (boss ? 1.4f : 2.2f));
            float life = boss ? 1.6f : 1.1f;
            Play(Kind.Vortex, pos, size, life, 0.15f, 1.15f, boss ? 260f : 420f, Random.Range(0f, 360f), null, 1.35f);
            Play(Kind.Singularity, pos, size * 0.6f, life * 0.8f, 0.2f, 1.1f, -300f, Random.Range(0f, 360f), null, 1.4f);
            GalaxyFx.Shake(boss ? 0.35f : 0.08f, boss ? 0.5f : 0.15f);
        }

        /// <summary>A catch. multiple = win / bet. The cash blast is sized to the character and grows with the win; big ones add the jackpot burst and a shake.</summary>
        public static void Win(Vector3 pos, float multiple, bool boss, float bodySize = 2f)
        {
            float m = Mathf.Max(1f, multiple);
            float size = Mathf.Clamp(Mathf.Max(5f, bodySize * 1.5f) + Mathf.Log(m, 2f) * 1.4f, 5f, boss ? 26f : 16f);
            // the cash erupts from the top of the portal so both stay visible
            Play(Kind.CashBlast, pos + Vector3.up * size * 0.5f, size, 1.3f, 0.3f, 1.15f, 0f, Random.Range(-8f, 8f), null, 1.35f, Vector3.up * 1.2f);
            GalaxyFx.CoinBurst(pos, Mathf.RoundToInt(6 + Mathf.Log(m, 2f) * 4 + (boss ? 20 : 0)));
            if (boss || m >= 30f)
            {
                float big = boss ? Mathf.Max(18f, bodySize * 1.4f) : Mathf.Clamp(8f + Mathf.Log(m, 2f), 9f, 16f);
                Play(Kind.Jackpot, pos, big, 1.5f, 0.2f, 1.05f, 25f, 0f, null, 1.35f);
                if (boss) Play(Kind.Vortex, pos, big * 1.2f, 1.6f, 0.4f, 1.3f, 220f, 0f, null, 0.9f);
                GalaxyFx.Shake(boss ? 0.45f : 0.22f, boss ? 0.6f : 0.3f);
            }
        }

        /// <summary>Picks the effect that matches a flash colour (old GalaxyFx.Flash calls): warm = jackpot, green = vortex, blue = singularity.</summary>
        public static void Burst(Vector3 pos, float radius, Color color, float duration)
        {
            Color.RGBToHSV(color, out float h, out float s, out _);
            bool warm = h < 0.14f || h > 0.92f;
            Kind k = s < 0.25f ? Kind.Singularity
                   : warm ? (radius >= 4f ? Kind.Jackpot : Kind.Singularity)
                   : (h > 0.22f && h < 0.45f) ? Kind.Vortex
                   : Kind.Singularity;
            float spin = k == Kind.Vortex ? 300f : k == Kind.Singularity ? 160f : 20f;
            Color? tint = (k == Kind.Singularity && warm) ? color : (Color?)null;   // small warm hits: an orange spark
            Play(k, pos, radius * 2f, Mathf.Max(0.35f, duration * 1.4f), 0.35f, 1.05f, spin, Random.Range(0f, 360f), tint, 1.2f);
        }

        /// <summary>Adds the Azure Thunder laser bolt to a shot. It points along the shot's flight.</summary>
        public static void AttachLaser(GameObject shot, float length = 6f)
        {
            var v = new GameObject("LaserBolt");
            v.transform.SetParent(shot.transform, false);
            var fx = v.AddComponent<FxSprite>();
            fx.InitAttached(Kind.Laser, length / Aspect(Kind.Laser), 1.35f, 0f, -length * 0.42f);
        }

        /// <summary>Adds the Inferno Meteor look to a rocket. The fireball leads, the smoke trails.</summary>
        public static void AttachMeteor(GameObject rocket, float length = 4.2f)
        {
            var v = new GameObject("MeteorBody");
            v.transform.SetParent(rocket.transform, false);
            var fx = v.AddComponent<FxSprite>();
            fx.InitAttached(Kind.Meteor, length / Aspect(Kind.Meteor), 1.3f, 180f, -length * 0.38f, true);
        }
    }

    /// <summary>One playing effect card. Faces the camera; pops in, spins and fades out, or rides along with a shot.</summary>
    public class FxSprite : MonoBehaviour
    {
        // serialized so copies made with Instantiate (every shot copies the laser bolt) keep their settings
        [SerializeField] private CasinoFx.Kind _kind;
        [SerializeField] private float _height, _life, _from, _to, _spin, _roll, _bright, _tintAmount;
        [SerializeField] private Color _tint = Color.white;
        [SerializeField] private Vector3 _drift;
        [SerializeField] private bool _attached, _useUp;
        [SerializeField] private float _rollOffset, _back;
        private float _t;
        private float _sizeScale = 1f;
        private MeshRenderer _r;
        private MaterialPropertyBlock _mpb;
        private Transform _cam;
        private static readonly int TintId = Shader.PropertyToID("_Tint"), BrightId = Shader.PropertyToID("_Bright"), TintAmountId = Shader.PropertyToID("_TintAmount");

        private void Build(CasinoFx.Kind k)
        {
            _kind = k;
            gameObject.AddComponent<MeshFilter>().sharedMesh = CasinoFx.Quad;
            _r = gameObject.AddComponent<MeshRenderer>();
            _r.sharedMaterial = CasinoFx.Mat(k);
            _r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _r.receiveShadows = false;
            _mpb = new MaterialPropertyBlock();
            var c = Camera.main; _cam = c != null ? c.transform : null;
        }

        public void Init(CasinoFx.Kind k, float height, float life, float from, float to, float spin, float roll, Color tint, float tintAmount, float bright, Vector3 drift)
        {
            Build(k);
            _height = height; _life = Mathf.Max(0.05f, life); _from = from; _to = to; _spin = spin; _roll = roll;
            _tint = tint; _tintAmount = tintAmount; _bright = bright; _drift = drift;
            Apply(0f);
        }

        public void SetSizeScale(float s) { _sizeScale = Mathf.Max(0.1f, s); }

        public void InitAttached(CasinoFx.Kind k, float height, float bright, float rollOffset, float back, bool useUp = false)
        {
            Build(k);
            _attached = true; _height = height; _bright = bright; _rollOffset = rollOffset; _back = back; _useUp = useUp;
            _life = 1f; _from = _to = 1f;
            Apply(0f);
        }

        private void LateUpdate()
        {
            if (_r == null) _r = GetComponent<MeshRenderer>();
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (_cam == null) { var c = Camera.main; if (c != null) _cam = c.transform; }
            if (_attached) { FollowParent(); return; }
            _t += Time.deltaTime;
            float k = _t / _life;
            if (k >= 1f) { Destroy(gameObject); return; }
            transform.position += _drift * Time.deltaTime;
            _roll += _spin * Time.deltaTime;
            Apply(k);
        }

        private void Apply(float k)
        {
            if (_cam == null) { var c = Camera.main; if (c != null) _cam = c.transform; }
            float aspect = CasinoFx.Aspect(_kind);
            float s = _attached ? 1f : Mathf.LerpUnclamped(_from, _to, EaseOutBack(Mathf.Clamp01(k / 0.35f)));
            transform.localScale = new Vector3(_height * aspect * s, _height * s, 1f);
            if (!_attached && _cam != null) transform.rotation = _cam.rotation * Quaternion.Euler(0f, 0f, _roll);
            float a = _attached ? 1f : Mathf.Clamp01(k / 0.06f) * (1f - Mathf.Clamp01((k - 0.55f) / 0.45f));
            _mpb.SetColor(TintId, new Color(_tint.r, _tint.g, _tint.b, a));
            _mpb.SetFloat(BrightId, _bright);
            _mpb.SetFloat(TintAmountId, _tintAmount);
            _r.SetPropertyBlock(_mpb);
        }

        private void FollowParent()
        {
            var p = transform.parent;
            if (p == null || _cam == null) { Apply(0f); return; }
            Vector3 dir = _useUp ? p.up : p.forward;
            Vector3 local = _cam.InverseTransformDirection(dir);
            float ang = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg + _rollOffset;
            Vector3 lossy = p.lossyScale;
            transform.rotation = _cam.rotation * Quaternion.Euler(0f, 0f, ang);
            // the bolt's tip sits at the shot; the rest trails behind it
            float hgt = _height * _sizeScale;
            transform.position = p.position + dir.normalized * _back * _sizeScale;
            float aspect = CasinoFx.Aspect(_kind);
            transform.localScale = new Vector3(hgt * aspect / Mathf.Max(0.0001f, lossy.x), hgt / Mathf.Max(0.0001f, lossy.y), 1f / Mathf.Max(0.0001f, lossy.z));
            _mpb.SetColor(TintId, Color.white); _mpb.SetFloat(BrightId, _bright); _mpb.SetFloat(TintAmountId, 0f);
            _r.SetPropertyBlock(_mpb);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
