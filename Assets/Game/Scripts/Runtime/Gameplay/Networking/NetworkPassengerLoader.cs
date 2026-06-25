using System.Collections;
using System.Collections.Generic;
using TPD.Space.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TPD.Space.Gameplay.Networking
{
    /// <summary>
    /// Loads the Game scene for ship passengers: additive on server, single on passenger clients.
    /// </summary>
    public class NetworkPassengerLoader : NetworkBehaviour
    {
        private static NetworkPassengerLoader s_instance;

        [SerializeField] private NetworkObject _playerPrefab;
        [SerializeField] private Transform[] _gameSpawnPoints;

        [SerializeField] private string _gameSceneName = SceneNames.Game;

        public static NetworkPassengerLoader Instance => s_instance;

        public override void OnNetworkSpawn()
        {
            s_instance = this;
        }

        public override void OnNetworkDespawn()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        /// <summary>
        /// Server: move passengers into the Game scene.
        /// </summary>
        public void LoadGameForPassengers(List<ulong> passengerIds)
        {
            if (!IsServer || passengerIds == null || passengerIds.Count == 0)
            {
                return;
            }

            StartCoroutine(LoadGameForPassengersCoroutine(passengerIds));
        }

        private IEnumerator LoadGameForPassengersCoroutine(List<ulong> passengerIds)
        {
            var gameScene = SceneManager.GetSceneByName(_gameSceneName);
            if (!gameScene.isLoaded)
            {
                var loadOp = SceneManager.LoadSceneAsync(_gameSceneName, LoadSceneMode.Additive);
                while (!loadOp.isDone)
                {
                    yield return null;
                }

                gameScene = SceneManager.GetSceneByName(_gameSceneName);
            }

            var networkManager = NetworkManager.Singleton;
            foreach (var clientId in passengerIds)
            {
                if (networkManager.ConnectedClients.TryGetValue(clientId, out var client))
                {
                    var existing = client.PlayerObject;
                    if (existing != null && existing.IsSpawned)
                    {
                        existing.Despawn(true);
                    }
                }

                if (_playerPrefab != null)
                {
                    var spawnPos = GetGameSpawnPosition(clientId);
                    var instance = Instantiate(_playerPrefab, spawnPos, Quaternion.identity);
                    SceneManager.MoveGameObjectToScene(instance.gameObject, gameScene);
                    instance.SpawnAsPlayerObject(clientId, true);
                }
            }

            var rpcParams = new RpcParams
            {
                Send = networkManager.RpcTarget.Group(passengerIds.ToArray(), RpcTargetUse.Temp)
            };

            LoadGameSceneRpc(rpcParams);
        }

        private Vector3 GetGameSpawnPosition(ulong clientId)
        {
            if (_gameSpawnPoints == null || _gameSpawnPoints.Length == 0)
            {
                return new Vector3(0f, 0.5f, 0f);
            }

            var index = (int)(clientId % (ulong)_gameSpawnPoints.Length);
            return _gameSpawnPoints[index].position;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void LoadGameSceneRpc(RpcParams rpcParams = default)
        {
            if (string.IsNullOrWhiteSpace(_gameSceneName))
            {
                return;
            }

            if (SceneManager.GetActiveScene().name == _gameSceneName)
            {
                return;
            }

            SceneManager.LoadScene(_gameSceneName, LoadSceneMode.Single);
        }
    }
}
