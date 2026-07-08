using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NetcodeDemo.Gameplay.Player
{
    /// <summary>
    /// Server-authoritative player movement. The owning client samples input and
    /// forwards it with an RPC; the server is the sole simulator and applies the
    /// movement, which a NetworkTransform then replicates to everyone. Clients can
    /// never move themselves directly, so there is one trusted source of truth.
    ///
    /// Pair this with a server-authoritative NetworkTransform on the same prefab.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : NetworkBehaviour
    {
        [SerializeField] private float _moveSpeed = 5f;

        private CharacterController _characterController;
        private Vector2 _pendingInput;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (IsOwner)
            {
                SampleAndSendInput();
            }
        }

        private void SampleAndSendInput()
        {
            // Read directly from the keyboard via the Input System. Only the owning
            // client runs this, so no per-player action asset is needed for the demo.
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            float x = 0f, y = 0f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;

            SubmitInputRpc(new Vector2(x, y));
        }

        /// <summary>Owner -> server. The server stores the latest input to simulate.</summary>
        [Rpc(SendTo.Server)]
        private void SubmitInputRpc(Vector2 input)
        {
            _pendingInput = Vector2.ClampMagnitude(input, 1f);
        }

        private void FixedUpdate()
        {
            if (!IsServer) return;

            var motion = new Vector3(_pendingInput.x, 0f, _pendingInput.y)
                         * (_moveSpeed * Time.fixedDeltaTime);
            _characterController.Move(motion);
        }
    }
}
