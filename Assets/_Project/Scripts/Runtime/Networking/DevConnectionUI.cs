using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Networking
{
    /// <summary>
    /// Minimal developer overlay for starting a session without wiring a full UI.
    /// Intended for local testing and Multiplayer Play Mode. Replace with a proper
    /// UGUI / UI Toolkit lobby for anything player-facing.
    /// </summary>
    [RequireComponent(typeof(ConnectionManager))]
    public class DevConnectionUI : MonoBehaviour
    {
        private ConnectionManager _connection;

        private void Awake() => _connection = GetComponent<ConnectionManager>();

        private void OnGUI()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            GUILayout.BeginArea(new Rect(12, 12, 220, 200));

            if (!nm.IsClient && !nm.IsServer)
            {
                if (GUILayout.Button("Host")) _connection.StartHost();
                if (GUILayout.Button("Client")) _connection.StartClient();
                if (GUILayout.Button("Server")) _connection.StartServer();
            }
            else
            {
                var mode = nm.IsHost ? "Host" : nm.IsServer ? "Server" : "Client";
                GUILayout.Label($"Mode: {mode}");
                GUILayout.Label($"Connected clients: {nm.ConnectedClientsList.Count}");
                if (GUILayout.Button("Shutdown")) _connection.Shutdown();
            }

            GUILayout.EndArea();
        }
    }
}
