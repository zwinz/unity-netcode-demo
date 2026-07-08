using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Gameplay.Spawning
{
    /// <summary>
    /// Server-authoritative player spawning. Listens for client connections and
    /// instantiates the player prefab at a spawn point with the correct owner.
    /// Runs its spawn logic only on the server; clients receive the spawned objects
    /// automatically through replication.
    /// </summary>
    public class PlayerSpawner : MonoBehaviour
    {
        [SerializeField] private NetworkObject _playerPrefab;
        [SerializeField] private Transform[] _spawnPoints;

        private int _nextSpawnIndex;

        // The host's own client can trigger both HandleServerStarted (it is already in
        // ConnectedClientsIds) and HandleClientConnected. Track who has a player so a
        // client is never spawned twice.
        private readonly HashSet<ulong> _spawnedClients = new();

        // Subscribe in Start, not OnEnable: NetworkManager sets its Singleton during
        // Awake, and component OnEnable can run before that is ready. By Start the
        // Singleton is guaranteed live, so we never silently miss the subscription.
        private void Start()
        {
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnServerStarted += HandleServerStarted;
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;

            // Cover the case where the server was already started before we subscribed.
            if (NetworkManager.Singleton.IsServer) HandleServerStarted();
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
        }

        private void HandleServerStarted()
        {
            if (!NetworkManager.Singleton.IsServer) return;

            // Spawn anyone already connected (covers the host's own client).
            foreach (var clientId in NetworkManager.Singleton.ConnectedClientsIds)
            {
                SpawnPlayer(clientId);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (!NetworkManager.Singleton.IsServer) return;
            SpawnPlayer(clientId);
        }

        private void SpawnPlayer(ulong clientId)
        {
            if (_playerPrefab == null)
            {
                Debug.LogError($"{nameof(PlayerSpawner)}: player prefab not assigned.");
                return;
            }

            if (!_spawnedClients.Add(clientId)) return; // already has a player

            var spawnPoint = GetNextSpawnPoint();
            var instance = Instantiate(_playerPrefab, spawnPoint.position, spawnPoint.rotation);
            instance.SpawnAsPlayerObject(clientId);
        }

        private Transform GetNextSpawnPoint()
        {
            if (_spawnPoints == null || _spawnPoints.Length == 0) return transform;

            var point = _spawnPoints[_nextSpawnIndex % _spawnPoints.Length];
            _nextSpawnIndex++;
            return point;
        }
    }
}
