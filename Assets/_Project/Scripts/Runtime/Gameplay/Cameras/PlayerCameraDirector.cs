using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NetcodeDemo.Gameplay.Cameras
{
    /// <summary>
    /// Drives a Dark-Souls-style third-person Cinemachine camera and binds it to the
    /// LOCAL player. It is a scene-side, per-peer director: rather than relying on a
    /// player's spawn callback or <c>Camera.main</c> (which was leaving remote clients
    /// without a follow camera), it looks up this peer's own player every frame via
    /// <see cref="NetworkManager.LocalClient"/> and re-binds if it changes.
    ///
    /// Orbit input (mouse) is read here and applied to a pivot transform that the
    /// CinemachineCamera Follows; Cinemachine handles the framing, damping and camera
    /// collision (via its ThirdPersonFollow body). The pivot's yaw is exposed so player
    /// movement can be camera-relative.
    /// </summary>
    public class PlayerCameraDirector : MonoBehaviour
    {
        public static PlayerCameraDirector Instance { get; private set; }

        [SerializeField] private CinemachineCamera _camera;

        [Header("Framing")]
        [SerializeField] private float _pivotHeight = 1.4f;

        [Header("Orbit")]
        [SerializeField] private float _mouseSensitivity = 0.12f;
        [SerializeField] private float _minPitch = -20f;
        [SerializeField] private float _maxPitch = 60f;
        [SerializeField] private float _startPitch = 12f;

        private Transform _pivot;
        private Transform _boundPlayer;
        private float _yaw;
        private float _pitch;

        /// <summary>Horizontal orbit angle — used for camera-relative player movement.</summary>
        public float Yaw => _yaw;
        public bool HasTarget => _boundPlayer != null;

        private void Awake()
        {
            Instance = this;
            _pitch = _startPitch;

            _pivot = new GameObject("CameraPivot").transform;
            if (_camera != null)
            {
                _camera.Follow = _pivot;
                _camera.LookAt = _pivot;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_pivot != null) Destroy(_pivot.gameObject);
        }

        private void Update()
        {
            var player = ResolveLocalPlayer();
            if (player == null) { LockCursor(false); return; }

            // (Re)bind when this peer's player appears or changes (e.g. respawn).
            if (player != _boundPlayer)
            {
                _boundPlayer = player;
                _yaw = player.eulerAngles.y;
                _pitch = _startPitch;
                LockCursor(true);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                LockCursor(Cursor.lockState != CursorLockMode.Locked);

            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * _mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * _mouseSensitivity, _minPitch, _maxPitch);
            }

            // The pivot tracks the player's position but orbits independently of the
            // player's own facing; Cinemachine's ThirdPersonFollow places the camera.
            _pivot.SetPositionAndRotation(
                player.position + Vector3.up * _pivotHeight,
                Quaternion.Euler(_pitch, _yaw, 0f));
        }

        private Transform ResolveLocalPlayer()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient) return null;
            var po = nm.LocalClient?.PlayerObject;
            return po != null ? po.transform : null;
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
