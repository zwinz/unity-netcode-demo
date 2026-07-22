using System.Collections;
using UnityEngine;

namespace NetcodeDemo.Gameplay.Effects
{
    /// <summary>
    /// Cheap hit feedback for URP Lit renderers: pulses every child renderer's
    /// <c>_BaseColor</c> toward a flash colour and fades it back, all through a shared
    /// MaterialPropertyBlock so no per-object material is instantiated (renderers stay
    /// batchable). Unlike <see cref="HitFlashEffect"/> — which drives the custom HitFlash
    /// shader — this works with stock URP materials, so it suits imported characters.
    /// Call <see cref="Flash"/> from a hit event.
    /// </summary>
    public class DamageFlash : MonoBehaviour
    {
        [SerializeField] private float _duration = 0.15f;
        [SerializeField, ColorUsage(true, true)] private Color _flashColor = Color.red;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Renderer[] _renderers;
        private Color[] _baseColors;
        private MaterialPropertyBlock _block;
        private Coroutine _routine;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();

            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                var mat = _renderers[i].sharedMaterial;
                _baseColors[i] = (mat != null && mat.HasProperty(BaseColorId)) ? mat.GetColor(BaseColorId) : Color.white;
            }
        }

        public void Flash()
        {
            if (!isActiveAndEnabled) return;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            float elapsed = 0f;
            while (elapsed < _duration)
            {
                elapsed += Time.deltaTime;
                float t = 1f - (elapsed / _duration); // 1 -> 0
                Apply(i => Color.Lerp(_baseColors[i], _flashColor, t));
                yield return null;
            }

            Apply(i => _baseColors[i]); // restore
            _routine = null;
        }

        private void Apply(System.Func<int, Color> color)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color(i));
                _renderers[i].SetPropertyBlock(_block);
            }
        }
    }
}
