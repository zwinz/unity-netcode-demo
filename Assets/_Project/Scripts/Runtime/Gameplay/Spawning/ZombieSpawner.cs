using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Gameplay.Spawning
{
    /// <summary>
    /// Server-authoritative enemy spawner. On the server it instantiates a fixed set of
    /// zombies at authored spawn points once the session starts, then leaves them be —
    /// no AI, no movement. Clients receive the spawned NetworkObjects through replication.
    /// Mirrors <see cref="PlayerSpawner"/>'s subscription pattern (subscribe in Start so
    /// NetworkManager.Singleton is live, and cover the already-started case).
    /// </summary>
    public class ZombieSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkObject _zombiePrefab;
        [SerializeField] private Transform[] _spawnPoints;

        private bool _spawned;

        private void Start()
        {
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnServerStarted += HandleServerStarted;

            if (NetworkManager.Singleton.IsServer) HandleServerStarted();
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
        }

        private void HandleServerStarted()
        {
            if (!NetworkManager.Singleton.IsServer || _spawned) return;
            _spawned = true;

            if (_zombiePrefab == null)
            {
                Debug.LogError($"{nameof(ZombieSpawner)}: zombie prefab not assigned.");
                return;
            }

            if (_spawnPoints == null || _spawnPoints.Length == 0)
            {
                Debug.LogWarning($"{nameof(ZombieSpawner)}: no spawn points assigned.");
                return;
            }

            foreach (var point in _spawnPoints)
            {
                if (point == null) continue;
                var zombie = Instantiate(_zombiePrefab, point.position, point.rotation);
                zombie.Spawn();
            }
        }
    }
}
