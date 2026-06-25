using System;
using TPD.Space.Core;
using TPD.Space.Gameplay.Camera;
using TPD.Space.Gameplay.Networking;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Gameplay.Player
{
    [RequireComponent(typeof(ClickToMoveController))]
    public class NetworkPlayerController : NetworkBehaviour
    {
        private static readonly int BaseColorProperty = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorProperty = Shader.PropertyToID("_Color");

        [SerializeField] private Renderer _renderer;
        [SerializeField] private MeshFilter _meshFilter;
        [SerializeField] private CapsuleCollider _capsuleCollider;

        private readonly NetworkVariable<PlayerLocation> _location = new(
            PlayerLocation.Station,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<FixedString32Bytes> _displayName = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<PlayerCharacterShape> _characterShape = new(
            PlayerCharacterShape.Cube,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private const float TransitionCooldownSeconds = 1f;

        private ClickToMoveController _movement;
        private MaterialPropertyBlock _propertyBlock;
        private float _transitionCooldownUntil;

        public static event Action<NetworkPlayerController> LocalPlayerSpawned;

        public PlayerLocation Location => _location.Value;
        public string DisplayName => _displayName.Value.ToString();
        public PlayerCharacterShape CharacterShape => _characterShape.Value;

        public event Action<PlayerLocation> LocationChanged;

        public override void OnNetworkSpawn()
        {
            _movement = GetComponent<ClickToMoveController>();
            CacheVisualComponents();
            ApplyPlayerColor();
            _location.OnValueChanged += OnLocationValueChanged;
            _characterShape.OnValueChanged += OnCharacterShapeChanged;
            ApplyCharacterShape(_characterShape.Value);

            if (IsOwner)
            {
                TopDownCameraController.Instance?.FollowTarget(transform);
                SetDisplayNameServerRpc(new FixedString32Bytes(PlayerProfile.Nickname));
                SetCharacterShapeServerRpc(PlayerProfile.CharacterShape);
                LocalPlayerSpawned?.Invoke(this);
            }
        }

        [Rpc(SendTo.Server)]
        private void SetDisplayNameServerRpc(FixedString32Bytes displayName)
        {
            _displayName.Value = displayName;
        }

        [Rpc(SendTo.Server)]
        private void SetCharacterShapeServerRpc(PlayerCharacterShape shape)
        {
            _characterShape.Value = shape;
        }

        public override void OnNetworkDespawn()
        {
            _location.OnValueChanged -= OnLocationValueChanged;
            _characterShape.OnValueChanged -= OnCharacterShapeChanged;
        }

        private void CacheVisualComponents()
        {
            if (_meshFilter == null)
            {
                TryGetComponent(out _meshFilter);
            }

            if (_capsuleCollider == null)
            {
                TryGetComponent(out _capsuleCollider);
            }

            if (_renderer == null)
            {
                TryGetComponent(out _renderer);
            }
        }

        private void OnLocationValueChanged(PlayerLocation previous, PlayerLocation current)
        {
            LocationChanged?.Invoke(current);
        }

        private void OnCharacterShapeChanged(PlayerCharacterShape previous, PlayerCharacterShape current)
        {
            ApplyCharacterShape(current);
        }

        private void ApplyCharacterShape(PlayerCharacterShape shape)
        {
            CacheVisualComponents();

            if (_meshFilter != null)
            {
                _meshFilter.sharedMesh = PlayerVisualUtility.GetMesh(shape);
            }

            transform.localScale = PlayerVisualUtility.GetScale(shape);
            PlayerVisualUtility.ApplyCollider(_capsuleCollider, shape);
        }

        private void ApplyPlayerColor()
        {
            if (_renderer == null)
            {
                return;
            }

            var hue = (OwnerClientId % 8) / 8f;
            var color = Color.HSVToRGB(hue, 0.65f, 0.95f);
            _propertyBlock ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorProperty, color);
            _propertyBlock.SetColor(ColorProperty, color);
            _renderer.SetPropertyBlock(_propertyBlock);
        }

        /// <summary>
        /// Owner requests boarding via ship passage trigger.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void BoardShipRequestRpc()
        {
            if (_location.Value == PlayerLocation.Ship || !CanUseTransitionZone())
            {
                return;
            }

            var manager = ShipBoardingManager.Instance;
            if (manager == null)
            {
                return;
            }

            BoardShip(manager.GetShipInteriorPosition());
        }

        /// <summary>
        /// Owner requests exit via ship exit trigger.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void LeaveShipRequestRpc()
        {
            if (_location.Value == PlayerLocation.Station || !CanUseTransitionZone())
            {
                return;
            }

            var manager = ShipBoardingManager.Instance;
            if (manager == null)
            {
                return;
            }

            LeaveShip(manager.GetStationDockPosition());
        }

        /// <summary>
        /// Moves the player onto the ship interior (server).
        /// </summary>
        public void BoardShip(Vector3 interiorPosition)
        {
            if (!IsServer)
            {
                return;
            }

            _movement.TeleportTo(interiorPosition);
            _location.Value = PlayerLocation.Ship;
            StartTransitionCooldown();
            ShipBoardingManager.Instance?.RegisterPassenger(OwnerClientId);
        }

        /// <summary>
        /// Returns the player to the station dock (server).
        /// </summary>
        public void LeaveShip(Vector3 stationPosition)
        {
            if (!IsServer)
            {
                return;
            }

            _movement.TeleportTo(stationPosition);
            _location.Value = PlayerLocation.Station;
            StartTransitionCooldown();
            ShipBoardingManager.Instance?.UnregisterPassenger(OwnerClientId);
        }

        private bool CanUseTransitionZone()
        {
            return Time.time >= _transitionCooldownUntil;
        }

        private void StartTransitionCooldown()
        {
            _transitionCooldownUntil = Time.time + TransitionCooldownSeconds;
        }
    }
}
