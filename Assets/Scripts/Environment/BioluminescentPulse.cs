using UnityEngine;

namespace FishShooter.Environment
{
    [DisallowMultipleComponent]
    public class BioluminescentPulse : MonoBehaviour
    {
        [SerializeField] private float pulseSpeed = 2.0f;
        [SerializeField] private float minIntensity = 0.6f;
        [SerializeField] private float maxIntensity = 2.2f;
        [SerializeField] [ColorUsage(true, true)] private Color emissionColor = Color.cyan;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _propBlock;
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _propBlock = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (_renderers == null || _renderers.Length == 0) return;
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();   // guards the stop/shutdown frame

            float pulse = Mathf.Lerp(minIntensity, maxIntensity, (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f);
            Color finalColor = emissionColor * Mathf.LinearToGammaSpace(pulse);

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].GetPropertyBlock(_propBlock);
                    _propBlock.SetColor(EmissionColorProp, finalColor);
                    _renderers[i].SetPropertyBlock(_propBlock);
                }
            }
        }
    }
}
