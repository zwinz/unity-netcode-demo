using Unity.Netcode;
using UnityEngine;

namespace NetcodeDemo.Core
{
    /// <summary>
    /// Server-authoritative game-state machine. The server is the only writer;
    /// clients read <see cref="State"/> and react through its OnValueChanged event.
    /// One source of truth for session flow (lobby -> in-game -> game over).
    /// </summary>
    public class GameStateController : NetworkBehaviour
    {
        public readonly NetworkVariable<GameState> State = new(
            GameState.Booting,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public override void OnNetworkSpawn()
        {
            State.OnValueChanged += HandleStateChanged;

            if (IsServer)
            {
                // TODO: hold in Lobby until the required player count is met.
                State.Value = GameState.Lobby;
            }
        }

        public override void OnNetworkDespawn()
        {
            State.OnValueChanged -= HandleStateChanged;
        }

        /// <summary>Server-only entry point for advancing the state machine.</summary>
        public void SetState(GameState next)
        {
            if (!IsServer)
            {
                Debug.LogWarning($"{nameof(SetState)} ignored on a non-server instance.");
                return;
            }

            State.Value = next;
        }

        private void HandleStateChanged(GameState previous, GameState current)
        {
            // TODO: drive UI and gameplay systems off these transitions.
            Debug.Log($"[GameState] {previous} -> {current}");
        }
    }
}
