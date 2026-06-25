#if UNITY_EDITOR
using System;
using System.Threading.Tasks;
using TPD.Space.Core.Networking;
using UnityEditor;
using UnityEngine;

namespace TPD.Space.Editor
{
    [InitializeOnLoad]
    internal static class NetworkPlayModeExitGuard
    {
        private static bool s_exitCleanupInProgress;

        static NetworkPlayModeExitGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode)
            {
                return;
            }

            if (s_exitCleanupInProgress)
            {
                NetworkShutdownUtility.PrepareNetworkManagersForQuit();
                return;
            }

            var sessionService = MultiplayerSessionService.Instance;
            if (sessionService == null || !sessionService.IsInSession)
            {
                NetworkShutdownUtility.PrepareNetworkManagersForQuit();
                return;
            }

            s_exitCleanupInProgress = true;
            EditorApplication.isPlaying = true;
            _ = CompleteSessionExitAsync();
        }

        private static async Task CompleteSessionExitAsync()
        {
            try
            {
                var sessionService = MultiplayerSessionService.Instance;
                if (sessionService != null && sessionService.IsInSession)
                {
                    await sessionService.LeaveSessionAsync();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[NetworkPlayModeExitGuard] Exit cleanup warning: {exception.Message}");
            }
            finally
            {
                s_exitCleanupInProgress = false;
                EditorApplication.isPlaying = false;
            }
        }
    }
}
#endif
