using System;
using System.Threading.Tasks;
using TPD.Space.Core.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Multiplayer lobby overlay: host/join via MPS Sessions join codes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(50)]
    public class MultiplayerLobbyController : MonoBehaviour
    {
        private const float ButtonStaggerMs = 70f;

        [SerializeField] private StyleSheet _lobbyStylesheet;

        private UIDocument _uiDocument;
        private VisualElement _overlay;
        private VisualElement _panel;
        private VisualElement _menuView;
        private VisualElement _roomView;
        private TextField _joinCodeField;
        private Button _primaryActionButton;
        private Label _hintLabel;
        private Label _lobbyCodeLabel;
        private ScrollView _playerList;
        private Button _startButton;
        private bool _isOpen;
        private bool _isBusy;
        private bool _isUiBound;
        private bool _callbacksRegistered;
        private Task _servicesReadyTask;
        private bool _primaryActionHandlerRegistered;
        private bool _backdropHandlerRegistered;
        private EventCallback<ClickEvent> _primaryActionClickHandler;

        private void Awake()
        {
            if (!TryGetComponent(out _uiDocument))
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_uiDocument == null)
            {
                TryGetComponent(out _uiDocument);
            }

            _uiDocument?.rootVisualElement?.schedule.Execute(InitializeLobbyUi).StartingIn(0);
        }

        private void InitializeLobbyUi()
        {
            BindUi();
            _servicesReadyTask ??= InitializeServicesAsync();
        }

        private void OnDisable()
        {
            if (_primaryActionButton != null && _primaryActionHandlerRegistered)
            {
                _primaryActionButton.clicked -= OnPrimaryActionClicked;
                _primaryActionHandlerRegistered = false;
            }

            if (_primaryActionButton != null && _primaryActionClickHandler != null)
            {
                _primaryActionButton.UnregisterCallback(_primaryActionClickHandler);
            }

            UnsubscribeServiceEvents();
        }

        /// <summary>
        /// Re-binds lobby UI after the visual tree is rebuilt.
        /// </summary>
        public void RebindUi()
        {
            _isUiBound = false;
            _callbacksRegistered = false;
            _primaryActionHandlerRegistered = false;
            _backdropHandlerRegistered = false;
            BindUi();
        }

        /// <summary>
        /// Opens the multiplayer lobby overlay.
        /// </summary>
        public void Open()
        {
            if (_overlay == null)
            {
                _isUiBound = false;
                BindUi();
            }

            if (_overlay == null || _isOpen)
            {
                return;
            }

            _isOpen = true;
            ShowMenuView();
            if (_joinCodeField != null)
            {
                _joinCodeField.SetValueWithoutNotify(string.Empty);
            }

            UpdatePrimaryActionMode();
            PrepareLobbyButtonsForInteraction();
            WireActionButtons();
            _overlay.RemoveFromClassList("multiplayer-hidden");
            _overlay.AddToClassList("multiplayer-visible");
            _panel.RemoveFromClassList("multiplayer-panel-closed");
            _panel.AddToClassList("multiplayer-panel-open");
            PlayPanelIntro();
            RefreshServicesOnOpen();
        }

        private async void RefreshServicesOnOpen()
        {
            if (IsServicesReady())
            {
                SubscribeServiceEvents();
                SetStatus("Готово. Создайте игру или введите код.");
                return;
            }

            SetStatus("Подключение к Unity Gaming Services...");

            try
            {
                await GetServicesReadyTaskAsync();
                if (_isOpen)
                {
                    SetStatus("Готово. Создайте игру или введите код.");
                }
            }
            catch (Exception exception)
            {
                if (_isOpen)
                {
                    SetStatus($"Ошибка UGS: {exception.Message}");
                }
            }
        }

        /// <summary>
        /// Closes the overlay without leaving an active session.
        /// </summary>
        public void Close()
        {
            if (!_isOpen || _overlay == null || _panel == null)
            {
                return;
            }

            _isOpen = false;
            _panel.RemoveFromClassList("multiplayer-panel-open");
            _panel.AddToClassList("multiplayer-panel-closed");

            _overlay.schedule.Execute(() =>
            {
                _overlay.RemoveFromClassList("multiplayer-visible");
                _overlay.AddToClassList("multiplayer-hidden");
                _panel.RemoveFromClassList("multiplayer-panel-closed");
            }).StartingIn(280);
        }

        private void BindUi()
        {
            if (_uiDocument == null && !TryGetComponent(out _uiDocument))
            {
                return;
            }

            var root = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            if (root == null)
            {
                return;
            }

            if (_isUiBound)
            {
                return;
            }

            if (_lobbyStylesheet != null && !root.styleSheets.Contains(_lobbyStylesheet))
            {
                root.styleSheets.Add(_lobbyStylesheet);
            }

            _overlay = root.Q<VisualElement>("multiplayer-overlay");
            _panel = root.Q<VisualElement>("multiplayer-panel");
            _menuView = root.Q<VisualElement>("lobby-menu-view");
            _roomView = root.Q<VisualElement>("lobby-room-view");
            _joinCodeField = root.Q<TextField>("field-join-code");
            _primaryActionButton = root.Q<Button>("btn-create-game");
            _hintLabel = root.Q<Label>("label-lobby-hint");
            _lobbyCodeLabel = root.Q<Label>("label-lobby-code");
            _playerList = root.Q<ScrollView>("lobby-player-list");
            _startButton = root.Q<Button>("btn-start-game");

            WireActionButtons();
            _isUiBound = true;
        }

        private void WireActionButtons()
        {
            if (_uiDocument == null && !TryGetComponent(out _uiDocument))
            {
                return;
            }

            var root = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            if (root == null)
            {
                return;
            }

            _primaryActionButton = root.Q<Button>("btn-create-game");
            _joinCodeField = root.Q<TextField>("field-join-code");

            if (_primaryActionButton != null)
            {
                if (_primaryActionClickHandler == null)
                {
                    _primaryActionClickHandler = OnPrimaryActionClickEvent;
                }

                _primaryActionButton.UnregisterCallback(_primaryActionClickHandler);
                _primaryActionButton.RegisterCallback(_primaryActionClickHandler);

                if (_primaryActionHandlerRegistered)
                {
                    _primaryActionButton.clicked -= OnPrimaryActionClicked;
                }

                _primaryActionButton.clicked += OnPrimaryActionClicked;
                _primaryActionHandlerRegistered = true;
                _primaryActionButton.SetEnabled(true);
                _primaryActionButton.focusable = true;
                _primaryActionButton.pickingMode = PickingMode.Position;
            }
            else
            {
                Debug.LogWarning("[MultiplayerLobby] Кнопка btn-create-game не найдена.");
            }

            if (!_callbacksRegistered)
            {
                root.Q<Button>("btn-lobby-back")?.RegisterCallback<ClickEvent>(_ => Close());
                root.Q<Button>("btn-copy-code")?.RegisterCallback<ClickEvent>(_ => CopySessionCode());
                root.Q<Button>("btn-start-game")?.RegisterCallback<ClickEvent>(_ => StartGameplay());
                root.Q<Button>("btn-leave-lobby")?.RegisterCallback<ClickEvent>(_ => OnLeaveLobbyClicked());
                _joinCodeField?.RegisterValueChangedCallback(_ => UpdatePrimaryActionMode());
                _callbacksRegistered = true;
            }

            if (!_backdropHandlerRegistered)
            {
                _overlay?.Q<VisualElement>("multiplayer-backdrop")?.RegisterCallback<ClickEvent>(_ =>
                {
                    if (!MultiplayerSessionService.Instance?.IsInSession ?? true)
                    {
                        Close();
                    }
                });
                _backdropHandlerRegistered = true;
            }
        }

        private void OnPrimaryActionClickEvent(ClickEvent clickEvent)
        {
            clickEvent.StopImmediatePropagation();
            OnPrimaryActionClicked();
        }

        private void SubscribeServiceEvents()
        {
            UnsubscribeServiceEvents();

            if (MultiplayerSessionService.Instance == null)
            {
                return;
            }

            MultiplayerSessionService.Instance.SessionUpdated += OnSessionUpdated;
            MultiplayerSessionService.Instance.LeftSession += OnLeftSession;
        }

        private void UnsubscribeServiceEvents()
        {
            if (MultiplayerSessionService.Instance == null)
            {
                return;
            }

            MultiplayerSessionService.Instance.SessionUpdated -= OnSessionUpdated;
            MultiplayerSessionService.Instance.LeftSession -= OnLeftSession;
        }

        private async Task InitializeServicesAsync()
        {
            await NetworkBootstrap.EnsureInitializedAsync();

            for (var attempt = 0;
                 attempt < 50 && MultiplayerSessionService.Instance == null;
                 attempt++)
            {
                await Task.Delay(100);
            }

            if (MultiplayerSessionService.Instance != null)
            {
                SubscribeServiceEvents();
                return;
            }

            const string message = "Сервис мультиплеера не найден. Запустите игру со сцены Bootstrap.";
            Debug.LogWarning($"[MultiplayerLobby] {message}");
            NetworkStatusHub.Publish(message);
        }

        private Task GetServicesReadyTaskAsync()
        {
            if (_servicesReadyTask is { IsFaulted: true } or { IsCanceled: true })
            {
                _servicesReadyTask = null;
            }

            _servicesReadyTask ??= InitializeServicesAsync();
            return _servicesReadyTask;
        }

        private static bool IsServicesReady()
        {
            return NetworkBootstrap.Instance != null
                   && NetworkBootstrap.Instance.IsReady
                   && MultiplayerSessionService.Instance != null;
        }

        private static void EnsureMultiplayerServiceAvailable()
        {
            if (MultiplayerSessionService.Instance != null)
            {
                return;
            }

            const string message = "Сервис мультиплеера не найден. Запустите игру со сцены Bootstrap.";
            Debug.LogError($"[MultiplayerLobby] {message}");
            throw new InvalidOperationException(message);
        }

        private void OnPrimaryActionClicked()
        {
            SetStatus(HasJoinCode() ? "Подключение к сессии..." : "Создание сессии...");
            OnPrimaryActionClickedAsync();
        }

        private async void OnPrimaryActionClickedAsync()
        {
            if (_isBusy)
            {
                return;
            }

            if (HasJoinCode())
            {
                await JoinGameAsync();
            }
            else
            {
                await CreateGameAsync();
            }
        }

        private bool HasJoinCode()
        {
            return !string.IsNullOrWhiteSpace(_joinCodeField?.value);
        }

        private void UpdatePrimaryActionMode()
        {
            var hasCode = HasJoinCode();

            if (_primaryActionButton != null)
            {
                _primaryActionButton.text = hasCode ? "Войти" : "Создать игру";
                _primaryActionButton.RemoveFromClassList(hasCode ? "mp-mode-create" : "mp-mode-join");
                _primaryActionButton.AddToClassList(hasCode ? "mp-mode-join" : "mp-mode-create");
            }

            if (_hintLabel != null)
            {
                _hintLabel.text = hasCode
                    ? "Подключение к существующей сессии"
                    : "Оставьте поле пустым — будет создана новая игра";
                _hintLabel.RemoveFromClassList(hasCode ? "mp-hint-create" : "mp-hint-join");
                _hintLabel.AddToClassList(hasCode ? "mp-hint-join" : "mp-hint-create");
            }
        }

        private async void OnLeaveLobbyClicked()
        {
            await LeaveSessionAsync();
        }

        private async Task CreateGameAsync()
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            SetButtonsEnabled(false);
            SetStatus("Создание сессии...");

            try
            {
                await GetServicesReadyTaskAsync();
                EnsureMultiplayerServiceAvailable();

                var sessionCode = await MultiplayerSessionService.Instance.CreateSessionAsync();
                EnterStationSession(sessionCode);
            }
            catch (Exception exception)
            {
                _servicesReadyTask = null;
                SetStatus($"Ошибка: {exception.Message}");
                Debug.LogError($"[MultiplayerLobby] Create session failed: {exception}");
            }
            finally
            {
                _isBusy = false;
                SetButtonsEnabled(true);
            }
        }

        private async Task JoinGameAsync()
        {
            if (_isBusy || _joinCodeField == null)
            {
                return;
            }

            var code = _joinCodeField.value?.Trim();
            if (string.IsNullOrEmpty(code))
            {
                SetStatus("Введите код сессии.");
                return;
            }

            _isBusy = true;
            SetButtonsEnabled(false);
            SetStatus("Подключение к сессии...");

            try
            {
                await GetServicesReadyTaskAsync();
                EnsureMultiplayerServiceAvailable();

                await MultiplayerSessionService.Instance.JoinSessionAsync(code);
                EnterStationSession(MultiplayerSessionService.Instance.SessionCode);
            }
            catch (Exception exception)
            {
                _servicesReadyTask = null;
                SetStatus($"Ошибка: {exception.Message}");
                Debug.LogError($"[MultiplayerLobby] Join session failed: {exception}");
            }
            finally
            {
                _isBusy = false;
                SetButtonsEnabled(true);
            }
        }

        private async Task LeaveSessionAsync()
        {
            if (_isBusy)
            {
                return;
            }

            if (MultiplayerSessionService.Instance == null)
            {
                SetStatus("Сервис мультиплеера недоступен.");
                return;
            }

            _isBusy = true;
            SetButtonsEnabled(false);

            try
            {
                await MultiplayerSessionService.Instance.LeaveSessionAsync();
                ShowMenuView();
            }
            catch (Exception exception)
            {
                SetStatus($"Ошибка: {exception.Message}");
            }
            finally
            {
                _isBusy = false;
                SetButtonsEnabled(true);
            }
        }

        private void EnterStationSession(string sessionCode)
        {
            Close();
            SetStatus($"Сессия {sessionCode} — загрузка станции...");

            if (MultiplayerSessionService.Instance != null && MultiplayerSessionService.Instance.IsHost)
            {
                NetworkGameManager.Instance?.LoadStationScene();
            }
        }

        private void StartGameplay()
        {
            if (MultiplayerSessionService.Instance == null || !MultiplayerSessionService.Instance.IsHost)
            {
                SetStatus("Только хост может начать игру.");
                return;
            }

            NetworkGameManager.Instance?.StartGameplay();
            SetStatus("Загрузка игровой сцены...");
        }

        private void CopySessionCode()
        {
            var code = MultiplayerSessionService.Instance?.SessionCode;
            if (string.IsNullOrEmpty(code))
            {
                return;
            }

            GUIUtility.systemCopyBuffer = code;
            SetStatus("Код скопирован в буфер обмена.");
        }

        private void OnSessionUpdated()
        {
            UpdatePlayerList();
            if (_lobbyCodeLabel != null && MultiplayerSessionService.Instance != null)
            {
                _lobbyCodeLabel.text = MultiplayerSessionService.Instance.SessionCode;
            }
        }

        private void OnLeftSession()
        {
            ShowMenuView();
        }

        private void ShowMenuView()
        {
            _menuView?.RemoveFromClassList("lobby-view-hidden");
            _menuView?.AddToClassList("lobby-view-visible");
            _roomView?.RemoveFromClassList("lobby-view-visible");
            _roomView?.AddToClassList("lobby-view-hidden");
        }

        private void ShowRoomView(string sessionCode, bool isHost)
        {
            _menuView?.RemoveFromClassList("lobby-view-visible");
            _menuView?.AddToClassList("lobby-view-hidden");
            _roomView?.RemoveFromClassList("lobby-view-hidden");
            _roomView?.AddToClassList("lobby-view-visible");

            if (_lobbyCodeLabel != null)
            {
                _lobbyCodeLabel.text = string.IsNullOrEmpty(sessionCode) ? "------" : sessionCode;
            }

            if (_startButton != null)
            {
                if (isHost)
                {
                    _startButton.AddToClassList("lobby-host-visible");
                }
                else
                {
                    _startButton.RemoveFromClassList("lobby-host-visible");
                }
            }

            if (MultiplayerSessionService.Instance != null)
            {
                UpdatePlayerList();
            }

            PlayRoomIntro();
        }

        private void UpdatePlayerList()
        {
            if (_playerList == null || MultiplayerSessionService.Instance == null)
            {
                return;
            }

            _playerList.Clear();
            foreach (var player in MultiplayerSessionService.Instance.GetPlayerInfos())
            {
                var line = new Label
                {
                    text = player.IsHost ? $"◈ {player.DisplayName}  //  HOST" : $"○ {player.DisplayName}"
                };
                line.AddToClassList("lobby-player-line");
                if (player.IsHost)
                {
                    line.AddToClassList("lobby-player-line-host");
                }

                _playerList.Add(line);
            }
        }

        private static void SetStatus(string message)
        {
            NetworkStatusHub.Publish(message);
        }

        private void SetButtonsEnabled(bool enabled)
        {
            SetEnabled(rootButton => rootButton?.SetEnabled(enabled), "btn-create-game",
                "btn-lobby-back", "btn-copy-code", "btn-start-game", "btn-leave-lobby");
            _joinCodeField?.SetEnabled(enabled);
        }

        private void SetEnabled(Action<Button> action, params string[] buttonNames)
        {
            var root = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            if (root == null)
            {
                return;
            }

            foreach (var buttonName in buttonNames)
            {
                action(root.Q<Button>(buttonName));
            }
        }

        private void PrepareLobbyButtonsForInteraction()
        {
            if (_menuView == null)
            {
                return;
            }

            foreach (var button in _menuView.Query<Button>(className: "menu-btn").ToList())
            {
                button.RemoveFromClassList("menu-btn-hidden");
                button.RemoveFromClassList("menu-btn-enter");
                button.RemoveFromClassList("lobby-btn-enter");
                button.AddToClassList("lobby-btn-enter-active");
                button.SetEnabled(true);
                button.pickingMode = PickingMode.Position;
            }
        }

        private void PlayPanelIntro()
        {
            if (_menuView == null)
            {
                return;
            }

            PrepareLobbyButtonsForInteraction();
        }

        private void PlayRoomIntro()
        {
            var root = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            var roomButtons = _roomView?.Query<Button>(className: "menu-btn").ToList();
            if (root == null || roomButtons == null)
            {
                return;
            }

            for (var i = 0; i < roomButtons.Count; i++)
            {
                var button = roomButtons[i];
                button.RemoveFromClassList("lobby-btn-enter-active");
                button.AddToClassList("lobby-btn-enter");
                var index = i;
                root.schedule.Execute(() => button.AddToClassList("lobby-btn-enter-active"))
                    .StartingIn((long)(80 + index * ButtonStaggerMs));
            }
        }
    }
}
