using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TPD.Space.Core;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// Manages MPS sessions (Relay + lobby) and NGO connectivity via Sessions API.
    /// </summary>
    public class MultiplayerSessionService : MonoBehaviour
    {
        private static MultiplayerSessionService s_instance;

        [Header("Session")]
        [SerializeField] private int _maxPlayers = 4;

        private ISession _currentSession;

        public static MultiplayerSessionService Instance => s_instance;

        public bool IsInSession => _currentSession != null;
        public bool IsHost => _currentSession?.IsHost ?? false;
        public string SessionCode => _currentSession?.Code ?? string.Empty;
        public int MaxPlayers => _maxPlayers;
        public string LocalPlayerId => AuthenticationService.Instance.IsSignedIn
            ? AuthenticationService.Instance.PlayerId
            : string.Empty;

        public event Action SessionUpdated;
        public event Action LeftSession;
        public event Action<string> StatusChanged;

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

        private void OnDestroy()
        {
            if (_currentSession != null)
            {
                UnbindSessionEvents(_currentSession);
                _currentSession = null;
            }

            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        /// <summary>
        /// Returns player display data for UI lists.
        /// </summary>
        public IReadOnlyList<SessionPlayerInfo> GetPlayerInfos()
        {
            if (_currentSession?.Players == null)
            {
                return Array.Empty<SessionPlayerInfo>();
            }

            var hostId = _currentSession.Host;
            var players = new List<SessionPlayerInfo>(_currentSession.Players.Count);
            foreach (var player in _currentSession.Players)
            {
                var isHostPlayer = player.Id == hostId;
                var displayName = player.GetPlayerName();
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    displayName = string.IsNullOrEmpty(player.Id)
                        ? "Пилот"
                        : $"Пилот-{player.Id[..Math.Min(4, player.Id.Length)].ToUpperInvariant()}";
                }

                players.Add(new SessionPlayerInfo(displayName, isHostPlayer, player.Id));
            }

            return players;
        }

        /// <summary>
        /// Creates an MPS session with Relay networking and starts NGO host.
        /// </summary>
        public async Task<string> CreateSessionAsync()
        {
            await NetworkBootstrap.EnsureInitializedAsync();
            await PlayerProfile.SyncNicknameToAuthenticationAsync();

            if (Unity.Netcode.NetworkManager.Singleton == null)
            {
                throw new InvalidOperationException(
                    "NetworkManager не найден. Запустите игру со сцены Bootstrap.");
            }

            Unity.Netcode.NetworkManager.Singleton.NetworkConfig.EnableSceneManagement = true;
            SetStatus("Создание сессии...");

            var playerId = AuthenticationService.Instance.PlayerId;
            var options = new SessionOptions
            {
                MaxPlayers = _maxPlayers,
                Name = $"TPD-{playerId[..Math.Min(6, playerId.Length)]}",
                IsPrivate = false
            }
                .WithRelayNetwork()
                .WithPlayerName(VisibilityPropertyOptions.Member);

            var hostSession = await MultiplayerService.Instance.CreateSessionAsync(options);
            SetCurrentSession(hostSession);
            SetStatus("Сессия создана. Ожидание игроков.");
            return hostSession.Code;
        }

        /// <summary>
        /// Joins a session by join code and starts NGO client.
        /// </summary>
        public async Task JoinSessionAsync(string sessionCode)
        {
            if (string.IsNullOrWhiteSpace(sessionCode))
            {
                throw new ArgumentException("Код сессии не может быть пустым.");
            }

            await NetworkBootstrap.EnsureInitializedAsync();
            await PlayerProfile.SyncNicknameToAuthenticationAsync();

            if (Unity.Netcode.NetworkManager.Singleton == null)
            {
                throw new InvalidOperationException(
                    "NetworkManager не найден. Запустите игру со сцены Bootstrap.");
            }

            Unity.Netcode.NetworkManager.Singleton.NetworkConfig.EnableSceneManagement = true;
            SetStatus("Подключение к сессии...");

            var joinOptions = new JoinSessionOptions()
                .WithPlayerName(VisibilityPropertyOptions.Member);

            var session = await MultiplayerService.Instance.JoinSessionByCodeAsync(
                sessionCode.Trim().ToUpperInvariant(),
                joinOptions);

            SetCurrentSession(session);
            SetStatus("Подключено к сессии.");
        }

        /// <summary>
        /// Refreshes session player list from the service.
        /// </summary>
        public async Task RefreshSessionAsync()
        {
            if (_currentSession == null)
            {
                return;
            }

            await _currentSession.RefreshAsync();
            SessionUpdated?.Invoke();
        }

        /// <summary>
        /// Detaches local session state during quit. Does not call LeaveAsync (would deadlock the main thread).
        /// </summary>
        public void PrepareForQuit()
        {
            if (_currentSession == null)
            {
                return;
            }

            UnbindSessionEvents(_currentSession);
            _currentSession = null;
            LeftSession?.Invoke();
        }

        /// <summary>
        /// Leaves the current session and shuts down NGO connection.
        /// </summary>
        public async Task LeaveSessionAsync()
        {
            if (_currentSession == null)
            {
                return;
            }

            var session = _currentSession;
            UnbindSessionEvents(session);
            _currentSession = null;

            try
            {
                await session.LeaveAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[MultiplayerSessionService] Leave warning: {exception.Message}");
            }

            LeftSession?.Invoke();
            SetStatus("Сессия завершена.");
        }

        private void SetCurrentSession(ISession session)
        {
            if (_currentSession != null)
            {
                UnbindSessionEvents(_currentSession);
            }

            _currentSession = session;
            BindSessionEvents(session);
            SessionUpdated?.Invoke();
        }

        private void BindSessionEvents(ISession session)
        {
            session.Changed += OnSessionChanged;
            session.PlayerJoined += OnSessionPlayerChanged;
            session.PlayerHasLeft += OnSessionPlayerChanged;
        }

        private void UnbindSessionEvents(ISession session)
        {
            session.Changed -= OnSessionChanged;
            session.PlayerJoined -= OnSessionPlayerChanged;
            session.PlayerHasLeft -= OnSessionPlayerChanged;
        }

        private void OnSessionChanged()
        {
            SessionUpdated?.Invoke();
        }

        private void OnSessionPlayerChanged(string playerId)
        {
            SessionUpdated?.Invoke();
        }

        private void SetStatus(string message)
        {
            NetworkStatusHub.Publish(message);
            StatusChanged?.Invoke(message);
            Debug.Log($"[MultiplayerSessionService] {message}");
        }
    }
}
