using System;
using Unity.Netcode;
using UnityEngine;
using NetcodeDemo.Gameplay.Effects;

namespace NetcodeDemo.Gameplay.Combat
{
    /// <summary>
    /// Server-authoritative health. Current HP lives in a server-writable
    /// <see cref="NetworkVariable{T}"/> so every client sees the same value. Only the
    /// server may apply damage; when HP reaches zero the server despawns the object.
    /// A one-shot hit flash is broadcast to all peers for feedback.
    /// </summary>
    public class Health : NetworkBehaviour
    {
        [SerializeField] private int _maxHealth = 30;

        private readonly NetworkVariable<int> _current = new();

        /// <summary>Fires on every peer when HP changes: (current, max).</summary>
        public event Action<int, int> Changed;

        public int Max => _maxHealth;
        public int Current => _current.Value;
        public bool IsDead => _current.Value <= 0;

        public override void OnNetworkSpawn()
        {
            _current.OnValueChanged += HandleChanged;
            if (IsServer) _current.Value = _maxHealth;

            // Surface the initial value to late-joining listeners.
            Changed?.Invoke(_current.Value, _maxHealth);
        }

        public override void OnNetworkDespawn()
        {
            _current.OnValueChanged -= HandleChanged;
        }

        /// <summary>Server-only. Applies damage and despawns on death.</summary>
        public void TakeDamage(int amount)
        {
            if (!IsServer || IsDead || amount <= 0) return;

            _current.Value = Mathf.Max(0, _current.Value - amount);
            PlayHitFxRpc();

            if (_current.Value <= 0) NetworkObject.Despawn(true);
        }

        /// <summary>Server -> everyone: pulse the local damage flash.</summary>
        [Rpc(SendTo.Everyone)]
        private void PlayHitFxRpc()
        {
            if (TryGetComponent<DamageFlash>(out var flash)) flash.Flash();
            else GetComponentInChildren<DamageFlash>()?.Flash();
        }

        private void HandleChanged(int _, int current) => Changed?.Invoke(current, _maxHealth);
    }
}
