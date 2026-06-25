using System.Collections.Generic;
using TPD.Space.Gameplay.Player;
using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Gameplay.Networking
{
    /// <summary>
    /// Spawns networked player cubes when the station scene loads.
    /// </summary>
    public class StationSessionManager : NetworkBehaviour
    {
        [SerializeField] private NetworkObject _playerPrefab;
        [SerializeField] private Transform[] _spawnPoints;

        private readonly Dictionary<ulong, NetworkObject> _spawnedPlayers = new();

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            var networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                return;
            }

            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;

            foreach (var clientId in networkManager.ConnectedClientsIds)
            {
                SpawnPlayerForClient(clientId);
            }
        }

        public override void OnNetworkDespawn()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager != null)
            {
                networkManager.OnClientConnectedCallback -= OnClientConnected;
                networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            SpawnPlayerForClient(clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            if (_spawnedPlayers.TryGetValue(clientId, out var player) && player != null && player.IsSpawned)
            {
                player.Despawn(true);
            }

            _spawnedPlayers.Remove(clientId);
        }

        private void SpawnPlayerForClient(ulong clientId)
        {
            if (_playerPrefab == null || _spawnedPlayers.ContainsKey(clientId))
            {
                return;
            }

            var spawnPosition = GetSpawnPosition(clientId);
            var instance = Instantiate(_playerPrefab, spawnPosition, Quaternion.identity);
            instance.SpawnAsPlayerObject(clientId, true);
            _spawnedPlayers[clientId] = instance;
        }

        private Vector3 GetSpawnPosition(ulong clientId)
        {
            if (_spawnPoints == null || _spawnPoints.Length == 0)
            {
                return Vector3.zero;
            }

            var index = (int)(clientId % (ulong)_spawnPoints.Length);
            return _spawnPoints[index].position;
        }
    }
}
