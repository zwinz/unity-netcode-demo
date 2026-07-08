using System.Collections;
using UnityEngine;

namespace NetcodeDemo.Gameplay.Effects
{
    /// <summary>
    /// Drives the NetcodeDemo/HitFlash shader's _FlashAmount through a
    /// MaterialPropertyBlock, so it never instantiates a per-object material and the
    /// renderer stays batchable. Call <see cref="Flash"/> from a hit event — e.g. a
    /// server-issued ClientRpc when damage lands — to pulse and fade the flash.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class HitFlashEffect : MonoBehaviour
    {
        [SerializeField] private float _duration = 0.12f;
        [SerializeField, ColorUsage(true, true)] private Color _flashColor = Color.white;

        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private Coroutine _routine;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
        }

        /// <summary>Trigger a one-shot hit flash that fades over <see cref="_duration"/>.</summary>
        public void Flash()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            float elapsed = 0f;
            while (elapsed < _duration)
            {
                elapsed += Time.deltaTime;
                SetFlash(1f - (elapsed / _duration)); // full flash, fading out
                yield return null;
            }

            SetFlash(0f);
            _routine = null;
        }

        private void SetFlash(float amount)
        {
            _renderer.GetPropertyBlock(_block);
            _block.SetColor(FlashColorId, _flashColor);
            _block.SetFloat(FlashAmountId, Mathf.Clamp01(amount));
            _renderer.SetPropertyBlock(_block);
        }
    }
}
