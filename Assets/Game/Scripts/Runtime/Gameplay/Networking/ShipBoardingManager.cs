using System;
using System.Collections.Generic;
using TPD.Space.Gameplay.Player;
using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Gameplay.Networking
{
    /// <summary>
    /// Tracks ship passengers and captain (first player to board).
    /// </summary>
    public class ShipBoardingManager : NetworkBehaviour
    {
        private static ShipBoardingManager s_instance;

        [Header("Teleport Targets")]
        [SerializeField] private Transform _shipInteriorSpawn;
        [SerializeField] private Transform _stationDockSpawn;

        private readonly NetworkVariable<ulong> _captainClientId = new(
            ulong.MaxValue,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly HashSet<ulong> _passengersOnShip = new();

        public static ShipBoardingManager Instance => s_instance;

        public ulong CaptainClientId => _captainClientId.Value;

        public event Action CaptainChanged;
        public event Action PassengersChanged;

        public bool IsCaptain(ulong clientId) => _captainClientId.Value == clientId;

        public bool IsLocalCaptain()
        {
            var networkManager = NetworkManager.Singleton;
            return networkManager != null && IsCaptain(networkManager.LocalClientId);
        }

        public override void OnNetworkSpawn()
        {
            if (s_instance != null && s_instance != this)
            {
                Debug.LogWarning("[ShipBoardingManager] Duplicate instance detected.");
            }

            s_instance = this;
            _captainClientId.OnValueChanged += OnCaptainChanged;
        }

        public override void OnNetworkDespawn()
        {
            _captainClientId.OnValueChanged -= OnCaptainChanged;
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void OnCaptainChanged(ulong previous, ulong current)
        {
            CaptainChanged?.Invoke();
        }

        /// <summary>
        /// Registers a player entering the ship (server).
        /// </summary>
        public void RegisterPassenger(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            if (!_passengersOnShip.Add(clientId))
            {
                return;
            }

            if (_captainClientId.Value == ulong.MaxValue)
            {
                _captainClientId.Value = clientId;
            }

            PassengersChanged?.Invoke();
        }

        /// <summary>
        /// Unregisters a player leaving the ship (server).
        /// </summary>
        public void UnregisterPassenger(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            if (!_passengersOnShip.Remove(clientId))
            {
                return;
            }

            if (_captainClientId.Value == clientId)
            {
                _captainClientId.Value = _passengersOnShip.Count > 0
                    ? GetFirstPassenger()
                    : ulong.MaxValue;
            }

            PassengersChanged?.Invoke();
        }

        private ulong GetFirstPassenger()
        {
            foreach (var id in _passengersOnShip)
            {
                return id;
            }

            return ulong.MaxValue;
        }

        /// <summary>
        /// Returns a snapshot of client ids currently on the ship.
        /// </summary>
        public List<ulong> GetPassengerIds()
        {
            return new List<ulong>(_passengersOnShip);
        }

        public void RequestLaunchFromLocalCaptain()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                return;
            }

            RequestLaunchRpc(networkManager.LocalClientId);
        }

        /// <summary>
        /// Captain client requests launch (server validates).
        /// </summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestLaunchRpc(ulong requesterId)
        {
            RequestLaunchFromCaptain(requesterId);
        }

        /// <summary>
        /// Server validates captain and launches game for passengers only.
        /// </summary>
        public void RequestLaunchFromCaptain(ulong requesterId)
        {
            if (!IsServer)
            {
                return;
            }

            if (_captainClientId.Value != requesterId)
            {
                Debug.LogWarning("[ShipBoardingManager] Only the captain can start the flight.");
                return;
            }

            if (_passengersOnShip.Count == 0)
            {
                return;
            }

            NetworkPassengerLoader.Instance?.LoadGameForPassengers(GetPassengerIds());
        }

        public Vector3 GetShipInteriorPosition()
        {
            return _shipInteriorSpawn != null ? _shipInteriorSpawn.position : Vector3.zero;
        }

        public Vector3 GetStationDockPosition()
        {
            return _stationDockSpawn != null ? _stationDockSpawn.position : Vector3.zero;
        }
    }
}
