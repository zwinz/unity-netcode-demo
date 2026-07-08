using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Networking
{
    /// <summary>
    /// Command-line driven session start for headless / automated runs. A built player
    /// launched with <c>-mpRole host|server|client</c> starts that role automatically,
    /// so the same build can act as either side of a connection without touching the
    /// dev UI. In the Editor this does nothing — the Editor is driven manually (or via
    /// <see cref="DevConnectionUI"/>), which keeps Multiplayer Play Mode workflows intact.
    /// </summary>
    public class NetworkAutoStart : MonoBehaviour
    {
        private void Start()
        {
            if (Application.isEditor) return;

            var role = ReadRoleArg();
            if (string.IsNullOrEmpty(role)) return;

            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            switch (role)
            {
                case "host": nm.StartHost(); break;
                case "server": nm.StartServer(); break;
                case "client": nm.StartClient(); break;
                default: Debug.LogWarning($"{nameof(NetworkAutoStart)}: unknown -mpRole '{role}'."); break;
            }
        }

        private static string ReadRoleArg()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-mpRole") return args[i + 1].ToLowerInvariant();
            }
            return null;
        }
    }
}
