using UnityEngine;

namespace NetcodeDemo.Core
{
    /// <summary>
    /// Scene entry point. Keeps first-frame wiring in one obvious place instead of
    /// scattering execution-order tricks across MonoBehaviours. Attach to a single
    /// "Bootstrap" GameObject in the boot scene.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        private void Start()
        {
            // TODO: initialise services (logging, config) and load the lobby flow.
            Debug.Log("[Bootstrap] Netcode demo booted.");
        }
    }
}
