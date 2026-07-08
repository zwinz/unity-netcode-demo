using System;
using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Networking
{
    /// <summary>
    /// Thin wrapper over <see cref="NetworkManager"/> that centralises how a session
    /// is started (host / client / server) and re-broadcasts connection events to the
    /// rest of the game. Keeping this in one place means UI, spawning and tests never
    /// reach into NetworkManager directly.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class ConnectionManager : MonoBehaviour
    {
        public event Action<ulong> ClientConnected;
        public event Action<ulong> ClientDisconnected;

        private NetworkManager _networkManager;

        private void Awake()
        {
            _networkManager = GetComponent<NetworkManager>();
        }

        private void OnEnable()
        {
            _networkManager.OnClientConnectedCallback += OnClientConnected;
            _networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            _networkManager.ConnectionApprovalCallback += ApproveConnection;
        }

        private void OnDisable()
        {
            _networkManager.OnClientConnectedCallback -= OnClientConnected;
            _networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            _networkManager.ConnectionApprovalCallback -= ApproveConnection;
        }

        public bool StartHost() => _networkManager.StartHost();
        public bool StartClient() => _networkManager.StartClient();
        public bool StartServer() => _networkManager.StartServer();

        public void Shutdown() => _networkManager.Shutdown();

        /// <summary>
        /// Connection approval runs on the server for every joining client. This is
        /// the right place to gate on build version, player count or a join token
        /// before letting a client in.
        /// </summary>
        private void ApproveConnection(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            // TODO: validate request.Payload (version / token) before approving.
            response.Approved = true;
            response.CreatePlayerObject = false; // PlayerSpawner owns player spawning.
        }

        private void OnClientConnected(ulong clientId) => ClientConnected?.Invoke(clientId);
        private void OnClientDisconnected(ulong clientId) => ClientDisconnected?.Invoke(clientId);
    }
}
