using System;
using System.Threading.Tasks;
using TPD.Space.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// Initializes Unity Gaming Services and anonymous authentication at startup.
    /// </summary>
    public class NetworkBootstrap : MonoBehaviour
    {
        private static NetworkBootstrap s_instance;
        private static Task s_initializationTask;

        public static NetworkBootstrap Instance => s_instance;
        public bool IsReady { get; private set; }
        public string PlayerId => AuthenticationService.Instance.IsSignedIn
            ? AuthenticationService.Instance.PlayerId
            : string.Empty;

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
        }

        private async void Start()
        {
            try
            {
                await EnsureInitializedAsync();
            }
            catch (Exception exception)
            {
                Debug.LogError($"[NetworkBootstrap] Initialization failed: {exception.Message}", this);
                NetworkStatusHub.Publish($"Ошибка UGS: {exception.Message}");
            }
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
                s_initializationTask = null;
            }
        }

        /// <summary>
        /// Ensures Unity Services are initialized and the player is signed in anonymously.
        /// </summary>
        public static Task EnsureInitializedAsync()
        {
            if (s_initializationTask is { IsCompleted: true } completedTask
                && (completedTask.IsFaulted || completedTask.IsCanceled))
            {
                s_initializationTask = null;
            }

            s_initializationTask ??= InitializeInternalAsync();
            return s_initializationTask;
        }

        private static async Task InitializeInternalAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            MarkReady();
            _ = SyncNicknameInBackgroundAsync();
        }

        private static async Task SyncNicknameInBackgroundAsync()
        {
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                return;
            }

            try
            {
                await AuthenticationService.Instance.UpdatePlayerNameAsync(PlayerProfile.Nickname);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[NetworkBootstrap] Nickname sync deferred: {exception.Message}");
            }
        }

        private static void MarkReady()
        {
            if (s_instance == null)
            {
                return;
            }

            if (s_instance.IsReady)
            {
                return;
            }

            s_instance.IsReady = true;
            NetworkStatusHub.Publish("UGS инициализирован.");
            Debug.Log($"[NetworkBootstrap] Ready. PlayerId={s_instance.PlayerId}");
        }
    }
}
