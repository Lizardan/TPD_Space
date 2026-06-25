using System;
using TPD.Space.Core;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine.SceneManagement;

namespace TPD.Space.Core.Networking
{
    public readonly struct NetworkStatusSnapshot
    {
        public NetworkStatusSnapshot(
            string headline,
            string ugsLine,
            string sessionLine,
            string ngoLine,
            string lastEvent,
            string sceneName)
        {
            Headline = headline;
            UgsLine = ugsLine;
            SessionLine = sessionLine;
            NgoLine = ngoLine;
            LastEvent = lastEvent;
            SceneName = sceneName;
        }

        public string Headline { get; }
        public string UgsLine { get; }
        public string SessionLine { get; }
        public string NgoLine { get; }
        public string LastEvent { get; }
        public string SceneName { get; }
    }

    /// <summary>
    /// Global network status event bus for the persistent HUD.
    /// </summary>
    public static class NetworkStatusHub
    {
        public static string LastEvent { get; private set; } = "Ожидание инициализации сети...";

        public static event Action Changed;

        public static void Publish(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            LastEvent = message;
            Changed?.Invoke();
        }

        public static NetworkStatusSnapshot BuildSnapshot()
        {
            var sceneName = SceneManager.GetActiveScene().name;
            return new NetworkStatusSnapshot(
                BuildHeadline(),
                BuildUgsLine(),
                BuildSessionLine(),
                BuildNgoLine(),
                LastEvent,
                sceneName);
        }

        private static string BuildHeadline()
        {
            var sessionService = MultiplayerSessionService.Instance;
            if (sessionService != null && sessionService.IsInSession)
            {
                var role = sessionService.IsHost ? "ХОСТ" : "КЛИЕНТ";
                var code = string.IsNullOrEmpty(sessionService.SessionCode) ? "—" : sessionService.SessionCode;
                return $"Сессия · {role} · код {code}";
            }

            var bootstrap = NetworkBootstrap.Instance;
            var bootstrapReady = bootstrap != null && bootstrap.IsReady;

            if (bootstrapReady)
            {
                return "UGS готов · ожидание сессии";
            }

            return "Инициализация сети...";
        }

        private static string BuildUgsLine()
        {
            var servicesState = UnityServices.State switch
            {
                ServicesInitializationState.Initialized => "OK",
                ServicesInitializationState.Initializing => "INIT",
                _ => "OFF"
            };

            var bootstrap = NetworkBootstrap.Instance;
            var bootstrapReady = bootstrap != null && bootstrap.IsReady ? "BS:OK" : "BS:—";

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                return $"{servicesState} · {bootstrapReady} · Auth:—";
            }

            var playerId = AuthenticationService.Instance.PlayerId;
            var shortId = string.IsNullOrEmpty(playerId)
                ? "—"
                : playerId[..Math.Min(6, playerId.Length)];
            return $"{servicesState} · {bootstrapReady} · {shortId} · {PlayerProfile.Nickname}";
        }

        private static string BuildSessionLine()
        {
            var sessionService = MultiplayerSessionService.Instance;
            if (sessionService == null)
            {
                return "сервис —";
            }

            if (!sessionService.IsInSession)
            {
                return $"нет · макс {sessionService.MaxPlayers}";
            }

            var players = sessionService.GetPlayerInfos();
            var role = sessionService.IsHost ? "хост" : "клиент";
            var code = string.IsNullOrEmpty(sessionService.SessionCode) ? "—" : sessionService.SessionCode;
            return $"{role} · {players.Count}/{sessionService.MaxPlayers} · {code}";
        }

        private static string BuildNgoLine()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                return "NGO —";
            }

            if (!networkManager.IsListening)
            {
                return "не запущен";
            }

            var mode = networkManager.IsHost ? "Host"
                : networkManager.IsServer ? "Server"
                : networkManager.IsClient ? "Client"
                : "Listen";

            var clientCount = networkManager.ConnectedClientsIds.Count;
            var connected = networkManager.IsConnectedClient ? "online" : "wait";

            return $"{mode} · {connected} · cli {clientCount}";
        }
    }
}
