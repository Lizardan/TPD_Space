using TPD.Space.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// NGO lifecycle coordinator: scene transitions for station and selective game launch.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class NetworkGameManager : MonoBehaviour
    {
        private static NetworkGameManager s_instance;

        [SerializeField] private string _stationSceneName = SceneNames.SpaceStation;

        public static NetworkGameManager Instance => s_instance;

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;

            if (transform.parent != null)
            {
                transform.SetParent(null);
            }

            DontDestroyOnLoad(gameObject);

            if (TryGetComponent(out NetworkManager networkManager))
            {
                networkManager.NetworkConfig.EnableSceneManagement = false;
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        /// <summary>
        /// Host loads the station hub for all connected clients.
        /// </summary>
        public void LoadStationScene()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsHost)
            {
                Debug.LogWarning("[NetworkGameManager] Only the host can load the station scene.");
                return;
            }

            if (string.IsNullOrWhiteSpace(_stationSceneName))
            {
                Debug.LogError("[NetworkGameManager] Station scene is not configured.");
                return;
            }

            if (networkManager.SceneManager != null)
            {
                networkManager.SceneManager.LoadScene(_stationSceneName, LoadSceneMode.Single);
                return;
            }

            SceneManager.LoadScene(_stationSceneName);
        }

        /// <summary>
        /// Deprecated: use ShipBoardingManager captain launch instead.
        /// </summary>
        public void StartGameplay()
        {
            LoadStationScene();
        }
    }
}
