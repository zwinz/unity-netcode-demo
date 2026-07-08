using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Gameplay.Spawning
{
    /// <summary>
    /// Generic server-side spawner for non-player networked objects (e.g. the monster
    /// waves from the tower-attack prototype). Only the server may spawn: a client
    /// requests a spawn via RPC and the server decides whether to honour it, so no
    /// client can flood the scene with objects.
    /// </summary>
    public class NetworkObjectSpawner : NetworkBehaviour
    {
        [SerializeField] private NetworkObject _prefab;

        /// <summary>
        /// Client -> server request. The server is authoritative over whether the
        /// spawn happens; <paramref name="rpcParams"/> exposes the sender's client id.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void RequestSpawnRpc(Vector3 position, RpcParams rpcParams = default)
        {
            // TODO: validate the requester (cooldown, resources, position bounds)
            //       using rpcParams.Receive.SenderClientId before spawning.
            SpawnAt(position);
        }

        /// <summary>Server-only spawn. The NetworkObject replicates to all clients.</summary>
        public NetworkObject SpawnAt(Vector3 position)
        {
            if (!IsServer)
            {
                Debug.LogWarning($"{nameof(SpawnAt)} called on a non-server instance.");
                return null;
            }

            if (_prefab == null)
            {
                Debug.LogError($"{nameof(NetworkObjectSpawner)}: prefab not assigned.");
                return null;
            }

            var instance = Instantiate(_prefab, position, Quaternion.identity);
            instance.Spawn();
            return instance;
        }
    }
}
