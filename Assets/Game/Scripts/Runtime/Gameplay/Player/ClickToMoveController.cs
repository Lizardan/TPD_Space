using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TPD.Space.Gameplay.Player
{
    /// <summary>
    /// Server-authoritative click-to-move for top-down gameplay.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class ClickToMoveController : NetworkBehaviour
    {
        private const float ArrivalThreshold = 0.05f;

        [SerializeField] private float _moveSpeed = 6f;
        [SerializeField] private float _turnSpeed = 540f;
        [SerializeField] private LayerMask _groundMask = ~0;

        private Vector3 _targetPosition;
        private bool _hasTarget;
        private UnityEngine.Camera _mainCamera;

        public bool HasTarget => _hasTarget;

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                _mainCamera = UnityEngine.Camera.main;
            }

            if (IsServer)
            {
                _targetPosition = transform.position;
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner)
            {
                HandleOwnerInput();
            }

            if (IsServer)
            {
                ApplyMovement();
            }
        }

        private void HandleOwnerInput()
        {
            if (_mainCamera == null)
            {
                _mainCamera = UnityEngine.Camera.main;
            }

            var mouse = Mouse.current;
            if (_mainCamera == null || mouse == null || !mouse.rightButton.wasPressedThisFrame)
            {
                return;
            }

            var ray = _mainCamera.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 500f, _groundMask, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            SetDestinationRpc(hit.point);
        }

        [Rpc(SendTo.Server)]
        private void SetDestinationRpc(Vector3 worldPosition)
        {
            _targetPosition = worldPosition;
            _targetPosition.y = transform.position.y;
            _hasTarget = true;
        }

        private void ApplyMovement()
        {
            if (!_hasTarget)
            {
                return;
            }

            var next = Vector3.MoveTowards(transform.position, _targetPosition, _moveSpeed * Time.deltaTime);
            var direction = next - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.0001f)
            {
                var targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    _turnSpeed * Time.deltaTime);
            }

            transform.position = next;

            if (Vector3.Distance(transform.position, _targetPosition) <= ArrivalThreshold)
            {
                transform.position = _targetPosition;
                _hasTarget = false;
            }
        }

        /// <summary>
        /// Stops movement and snaps the player (server only).
        /// </summary>
        public void TeleportTo(Vector3 position)
        {
            if (!IsServer)
            {
                return;
            }

            transform.position = position;
            _targetPosition = position;
            _hasTarget = false;

            if (TryGetComponent<NetworkTransform>(out var networkTransform))
            {
                networkTransform.Teleport(position, transform.rotation, transform.localScale);
            }
        }
    }
}
