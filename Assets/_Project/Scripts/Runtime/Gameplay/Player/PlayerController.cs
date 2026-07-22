using System.Collections;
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
        [Header("Movement (momentum)")]
        // Speed the moment you start moving; ramps up to _maxMoveSpeed the longer the
        // direction is held, then resets to 0 on release.
        [SerializeField] private float _baseMoveSpeed = 2f;
        [SerializeField] private float _maxMoveSpeed = 6f;
        [SerializeField] private float _acceleration = 4f;
        [SerializeField] private float _turnSpeedDegPerSec = 720f;

        [Header("Animation")]
        [SerializeField] private float _walkSpeedThreshold = 0.1f;   // above this: not idle
        [SerializeField] private float _runSpeedThreshold = 4f;      // above this: play Run
        [SerializeField] private float _animCrossFadeSeconds = 0.12f;

        [Header("Attack / Combo")]
        // Minimum gap between combo hits — also the fastest you can chain.
        [SerializeField] private float _attackCooldownSeconds = 0.35f;
        // If no follow-up click lands within this window, the combo restarts from hit 1.
        [SerializeField] private float _comboResetWindow = 1f;
        // How long each attack state owns the animator (baked to each clip's length).
        [SerializeField] private float _attack01Duration = 0.83f;
        [SerializeField] private float _attack02Duration = 0.83f;
        [SerializeField] private float _attackCrossFadeSeconds = 0.05f;

        [Header("Melee")]
        [SerializeField] private int _attackDamage = 10;
        [SerializeField] private float _attackRange = 1.8f;
        // Vertical centre of the hit sphere, relative to the character's feet.
        [SerializeField] private float _attackHeight = 1f;
        // When the hit lands within each swing, as a fraction of the clip (0 = on press,
        // 1 = end). Tunable per attack so the damage syncs to the visible strike.
        [SerializeField, Range(0f, 1f)] private float _attack01HitNormalizedTime = 0.1f;
        [SerializeField, Range(0f, 1f)] private float _attack02HitNormalizedTime = 0.2f;

        // Animator state names, hashed once. These are played directly; the controller
        // has no transitions between them.
        private static readonly int IdleState = Animator.StringToHash("Idle");
        private static readonly int WalkState = Animator.StringToHash("Walk");
        private static readonly int RunState = Animator.StringToHash("Run");
        private static readonly int Attack01State = Animator.StringToHash("Attack01");
        private static readonly int Attack02State = Animator.StringToHash("Attack02");

        private CharacterController _characterController;
        private Animator _animator;
        private Vector2 _pendingInput;

        private Vector3 _lastPosition;
        private int _currentLocoState;   // hash of the active locomotion state
        private float _currentSpeed;     // server-side momentum speed

        // Attack state. _isAttacking / _attackHoldUntil are per-peer visual bookkeeping;
        // _lastAttackServerTime is the server-only cooldown gate.
        private bool _isAttacking;
        private float _attackHoldUntil;
        private double _lastAttackServerTime = double.NegativeInfinity;
        private int _comboStep;   // server-only: steps 0,1 -> Attack01; step 2 -> Attack02 (finisher)

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _animator = GetComponentInChildren<Animator>();
        }

        public override void OnNetworkSpawn()
        {
            _lastPosition = transform.position;
            _currentLocoState = IdleState;
            _currentSpeed = 0f;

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
            if (now - _lastAttackServerTime < _attackCooldownSeconds) return; // too soon to chain

            // Advance the 3-hit combo, or restart it if the chain window lapsed. Steps 0
            // and 1 are the light attack (Attack01); step 2 is the finisher (Attack02),
            // after which it wraps back to 0.
            _comboStep = (now - _lastAttackServerTime > _comboResetWindow) ? 0 : (_comboStep + 1) % 3;
            _lastAttackServerTime = now;

            // Land the hit partway through the swing (normalized time * clip length),
            // not on the button press, so damage syncs to the visible strike.
            bool finisher = _comboStep == 2;
            float clip = finisher ? _attack02Duration : _attack01Duration;
            float norm = finisher ? _attack02HitNormalizedTime : _attack01HitNormalizedTime;
            StartCoroutine(DelayedMeleeHit(Mathf.Clamp01(norm) * clip));

            PlayAttackRpc(_comboStep);
        }

        /// <summary>Server-only: apply the melee hit after the swing's wind-up delay.</summary>
        private IEnumerator DelayedMeleeHit(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (IsServer && IsSpawned) PerformMeleeHit();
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

        /// <summary>Server -> everyone. Play the combo swing (Attack01, or Attack02 on the finisher).</summary>
        [Rpc(SendTo.Everyone)]
        private void PlayAttackRpc(int comboStep)
        {
            bool finisher = comboStep == 2;
            _isAttacking = true;
            _attackHoldUntil = Time.time + (finisher ? _attack02Duration : _attack01Duration);
            if (_animator != null)
                _animator.CrossFadeInFixedTime(finisher ? Attack02State : Attack01State, _attackCrossFadeSeconds);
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
            bool hasInput = direction.sqrMagnitude > 0.0001f;

            // Momentum: while a direction is held, ramp speed from base up to the clamp;
            // the longer it's held the faster it goes. Release resets to a standstill.
            if (hasInput)
            {
                if (_currentSpeed < _baseMoveSpeed) _currentSpeed = _baseMoveSpeed;
                _currentSpeed = Mathf.Min(_maxMoveSpeed, _currentSpeed + _acceleration * Time.fixedDeltaTime);

                _characterController.Move(direction.normalized * (_currentSpeed * Time.fixedDeltaTime));

                // Face the movement direction; NetworkTransform replicates the rotation.
                var target = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, _turnSpeedDegPerSec * Time.fixedDeltaTime);
            }
            else
            {
                _currentSpeed = 0f;
            }
        }

        /// <summary>
        /// Picks idle / walk / run from the character's observed planar speed and plays
        /// that state directly on the Animator (no state-machine transitions). Because
        /// momentum ramps the real speed, faster holds cross the run threshold and swap to
        /// the run clip. Only fires on a state change so the crossfade isn't restarted.
        /// </summary>
        private void UpdateLocomotionAnimation()
        {
            if (_animator == null) return;

            var delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            delta.y = 0f;
            float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;

            if (_isAttacking)
            {
                if (Time.time < _attackHoldUntil) return; // let the swing own the animator
                _isAttacking = false;
                _currentLocoState = 0;                    // force a crossfade back to locomotion
            }

            int target = speed < _walkSpeedThreshold ? IdleState
                       : speed < _runSpeedThreshold ? WalkState
                       : RunState;

            if (target == _currentLocoState) return;
            _currentLocoState = target;
            _animator.CrossFadeInFixedTime(target, _animCrossFadeSeconds);
        }
    }
}
