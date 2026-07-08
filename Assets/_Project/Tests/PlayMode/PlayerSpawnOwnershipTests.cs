using System.Collections;
using System.Linq;
using NetcodeDemo.Gameplay.Player;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEngine;
using UnityEngine.TestTools;

namespace NetcodeDemo.Tests
{
    /// <summary>
    /// NGO integration tests that spin up a real in-process host + clients and assert
    /// the server-authoritative spawn/ownership contract: every client gets exactly one
    /// player object, owned by that client, and the server sees a player for each.
    /// </summary>
    public class PlayerSpawnOwnershipTests : NetcodeIntegrationTest
    {
        protected override int NumberOfClients => 2;

        // The harness hands us m_PlayerPrefab (a bare NetworkObject). Turn it into the
        // real player so the spawned objects carry the gameplay component under test.
        protected override void OnCreatePlayerPrefab()
        {
            // AddComponent respects [RequireComponent] and pulls in CharacterController.
            m_PlayerPrefab.AddComponent<PlayerController>();
        }

        [UnityTest]
        public IEnumerator EveryClientOwnsExactlyOnePlayer()
        {
            foreach (var client in m_ClientNetworkManagers)
            {
                var localPlayer = client.LocalClient.PlayerObject;
                Assert.IsNotNull(localPlayer, $"Client {client.LocalClientId} has no player object.");
                Assert.IsTrue(localPlayer.IsOwner, $"Client {client.LocalClientId} does not own its player.");
                Assert.AreEqual(client.LocalClientId, localPlayer.OwnerClientId,
                    "Player OwnerClientId does not match its client.");
                Assert.IsNotNull(localPlayer.GetComponent<PlayerController>(),
                    "Spawned player is missing PlayerController.");
            }

            yield break;
        }

        [UnityTest]
        public IEnumerator ServerSeesAPlayerForEachConnectedClient()
        {
            // The server is authoritative: it holds a player object per connected client.
            foreach (var client in m_ClientNetworkManagers)
            {
                var serverSidePlayer = m_ServerNetworkManager.SpawnManager.PlayerObjects
                    .FirstOrDefault(p => p.OwnerClientId == client.LocalClientId);

                Assert.IsNotNull(serverSidePlayer,
                    $"Server has no player object for client {client.LocalClientId}.");
                Assert.IsTrue(serverSidePlayer.IsSpawned, "Server-side player is not spawned.");
                Assert.AreEqual(client.LocalClientId, serverSidePlayer.OwnerClientId);
            }

            yield break;
        }
    }
}
