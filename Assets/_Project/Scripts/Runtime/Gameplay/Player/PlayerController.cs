using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using NetcodeDemo.Gameplay.Combat;
using NetcodeDemo.Gameplay.Cameras;

namespace NetcodeDemo.Gameplay.Player
{
    /// <summary>
    /// Server-authoritative player movement and facing. The owning client samples input
    /// and forwards it with an RPC; the server is the sole simulator — it moves the
    /// CharacterController and turns the body toward the movement direction. A
    /// server-authoritative NetworkTransform then replicates both position and rotation
    /// to everyone, so no client can move or turn itself directly.
    ///
    /// Locomotion animation (idle vs walk) is chosen from the character's *observed*
    /// planar speed and played by calling the Animator state directly
    /// (<see cref="Animator.CrossFadeInFixedTime(int,float)"/>) — deliberately NOT through
    /// state-machine transitions. Because it reads the replicated transform, it looks
    /// correct on the server, the owner, and remote clients alike, with no extra
    /// networked animation state.
    ///
    /// Attacks follow the same server-authoritative flow: the owner requests an attack on
    /// left-click, the server gates it behind a cooldown, then broadcasts to everyone so
    /// each peer plays the one-shot Attack state directly (again, no transitions). While
    /// the attack plays it suppresses the locomotion switch, then hands control back.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : NetworkBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float _moveSpeed = 2f;
        [SerializeField] private float _turnSpeedDegPerSec = 720f;

        [Header("Animation")]
        [SerializeField] private float _walkSpeedThreshold = 0.1f;
        [SerializeField] private float _animCrossFadeSeconds = 0.12f;

        [Header("Attack")]
        [SerializeField] private float _attackCooldownSeconds = 0.6f;
        // How long the Attack state owns the animator before locomotion resumes. Baked to
        // the attack clip's length at setup time so it plays out fully at natural speed.
        [SerializeField] private float _attackDurationSeconds = 0.5f;
        [SerializeField] private float _attackCrossFadeSeconds = 0.05f;

        [Header("Melee")]
        [SerializeField] private int _attackDamage = 10;
        [SerializeField] private float _attackRange = 1.8f;
        // Vertical centre of the hit sphere, relative to the character's feet.
        [SerializeField] private float _attackHeight = 1f;

        // Animator state names, hashed once. These are played directly; the controller
        // has no transitions between them.
        private static readonly int IdleState = Animator.StringToHash("Idle");
        private static readonly int WalkState = Animator.StringToHash("Walk");
        private static readonly int AttackState = Animator.StringToHash("Attack");

        private CharacterController _characterController;
        private Animator _animator;
        private Vector2 _pendingInput;

        private Vector3 _lastPosition;
        private bool _isWalkingAnim;

        // Attack state. _isAttacking / _attackHoldUntil are per-peer visual bookkeeping;
        // _lastAttackServerTime is the server-only cooldown gate.
        private bool _isAttacking;
        private float _attackHoldUntil;
        private double _lastAttackServerTime = double.NegativeInfinity;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
        }

        public override void OnNetworkSpawn()
        {
            _lastPosition = transform.position;
            _isWalkingAnim = false;

            // Enter idle explicitly — a direct state play, not a transition.
            if (_animator != null) _animator.Play(IdleState, 0, 0f);
        }

        private void Update()
        {
            if (IsOwner)
            {
                SampleAndSendInput();
                SampleAttackInput();
            }

            // Visual only: runs on every peer off the replicated transform.
            UpdateLocomotionAnimation();
        }

        private void SampleAttackInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.leftButton.wasPressedThisFrame) RequestAttackRpc();
        }

        /// <summary>Owner -> server. The server decides whether the attack is allowed.</summary>
        [Rpc(SendTo.Server)]
        private void RequestAttackRpc()
        {
            double now = Time.timeAsDouble;
            if (now - _lastAttackServerTime < _attackCooldownSeconds) return; // still cooling down
            _lastAttackServerTime = now;

            PerformMeleeHit();
            PlayAttackRpc();
        }

        /// <summary>
        /// Server-authoritative melee: sweep a sphere just in front of the character and
        /// damage every <see cref="Health"/> it overlaps. Runs only on the server, so the
        /// hit is trusted; the resulting HP change and hit flash replicate to everyone.
        /// </summary>
        private void PerformMeleeHit()
        {
            var origin = transform.position + Vector3.up * _attackHeight + transform.forward * (_attackRange * 0.5f);
            var hits = Physics.OverlapSphere(origin, _attackRange);

            var damaged = new HashSet<Health>();
            foreach (var col in hits)
            {
                var health = col.GetComponentInParent<Health>();
                if (health == null || health.IsDead) continue;
                if (!damaged.Add(health)) continue; // one hit per target per swing
                health.TakeDamage(_attackDamage);
            }
        }

        /// <summary>Server -> everyone. Play the one-shot attack swing on every peer.</summary>
        [Rpc(SendTo.Everyone)]
        private void PlayAttackRpc()
        {
            _isAttacking = true;
            _attackHoldUntil = Time.time + _attackDurationSeconds;
            if (_animator != null) _animator.CrossFadeInFixedTime(AttackState, _attackCrossFadeSeconds);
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

            // Make input camera-relative (Souls-style): rotate the raw WASD vector by the
            // camera's yaw so "forward" is always away from the camera. The server then
            // receives a world-space direction and stays the sole simulator.
            float camYaw = PlayerCameraDirector.Instance != null ? PlayerCameraDirector.Instance.Yaw : 0f;
            var world = Quaternion.Euler(0f, camYaw, 0f) * new Vector3(x, 0f, y);

            SubmitInputRpc(new Vector2(world.x, world.z));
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

            var direction = new Vector3(_pendingInput.x, 0f, _pendingInput.y);

            // Server-authoritative movement.
            _characterController.Move(direction * (_moveSpeed * Time.fixedDeltaTime));

            // Server-authoritative facing: turn toward the movement direction. The
            // NetworkTransform replicates this rotation to every client.
            if (direction.sqrMagnitude > 0.0001f)
            {
                var target = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, _turnSpeedDegPerSec * Time.fixedDeltaTime);
            }
        }

        /// <summary>
        /// Picks idle vs walk from the character's observed planar speed and plays that
        /// state directly on the Animator. Only fires on a state change so the crossfade
        /// isn't restarted every frame.
        /// </summary>
        private void UpdateLocomotionAnimation()
        {
            if (_animator == null) return;

            var delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            delta.y = 0f;

            float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            bool shouldWalk = speed > _walkSpeedThreshold;

            if (_isAttacking)
            {
                if (Time.time < _attackHoldUntil) return; // let the swing own the animator

                // Swing finished: resume locomotion, forcing a crossfade back to the
                // right state (Idle/Walk) since the attack left the animator elsewhere.
                _isAttacking = false;
                _isWalkingAnim = shouldWalk;
                _animator.CrossFadeInFixedTime(shouldWalk ? WalkState : IdleState, _animCrossFadeSeconds);
                return;
            }

            if (shouldWalk == _isWalkingAnim) return;

            _isWalkingAnim = shouldWalk;
            _animator.CrossFadeInFixedTime(shouldWalk ? WalkState : IdleState, _animCrossFadeSeconds);
        }
    }
}
