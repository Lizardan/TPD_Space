using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// Prepares Netcode for editor exit / application quit without duplicate shutdown NREs.
    /// </summary>
    public static class NetworkShutdownUtility
    {
        private static readonly HashSet<NetworkManager> s_preparedNetworkManagers = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreparedManagers()
        {
            s_preparedNetworkManagers.Clear();
        }

        public static void PrepareNetworkManagersForQuit()
        {
            var sessionService = MultiplayerSessionService.Instance;
            var hadActiveSession = sessionService != null && sessionService.IsInSession;

            sessionService?.PrepareForQuit();

            var networkManagers = UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include);
            foreach (var networkManager in networkManagers)
            {
                if (networkManager == null)
                {
                    continue;
                }

                PrepareNetworkManagerForQuit(networkManager, hadActiveSession);
            }
        }

        public static void PrepareNetworkManagerForQuit(NetworkManager networkManager, bool skipShutdown = false)
        {
            if (networkManager == null)
            {
                return;
            }

            var alreadyPrepared = s_preparedNetworkManagers.Contains(networkManager);
            if (!alreadyPrepared)
            {
                s_preparedNetworkManagers.Add(networkManager);
            }

            networkManager.NetworkConfig.EnableSceneManagement = false;

            if (!alreadyPrepared && !skipShutdown && networkManager.IsListening)
            {
                try
                {
                    networkManager.Shutdown();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[NetworkShutdownUtility] Shutdown warning: {exception.Message}");
                }
            }

            if (alreadyPrepared)
            {
                ClearShutdownSubsystems(networkManager);
            }
        }

        private static void ClearShutdownSubsystems(NetworkManager networkManager)
        {
            ClearProperty(networkManager, "BehaviourUpdater");
            ClearProperty(networkManager, nameof(NetworkManager.NetworkTickSystem));
            ClearProperty(networkManager, nameof(NetworkManager.NetworkTimeSystem));
            ClearProperty(networkManager, nameof(NetworkManager.SceneManager));
        }

        private static void ClearProperty(NetworkManager networkManager, string propertyName)
        {
            var property = typeof(NetworkManager).GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            var setter = property?.GetSetMethod(true);
            setter?.Invoke(networkManager, new object[] { null });
        }
    }
}
