using System;
using System.Collections.Generic;
using TPD.Space.Core.Networking;
using TPD.Space.Gameplay.Networking;
using TPD.Space.Gameplay.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Station HUD: crew roster, join code copy, captain start button.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class StationHudController : MonoBehaviour
    {
        private const int CopyToastDurationMs = 2200;

        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        private UIDocument _uiDocument;
        private VisualElement _crewPanel;
        private VisualElement _codePanel;
        private Label _joinCodeLabel;
        private Label _statusLabel;
        private Label _crewCountLabel;
        private Label _copyToastLabel;
        private ScrollView _crewList;
        private Button _copyCodeButton;
        private Button _startButton;
        private NetworkPlayerController _localPlayer;
        private IVisualElementScheduledItem _hideToastSchedule;

        private void Awake()
        {
            TryGetComponent(out _uiDocument);
            if (_panelSettings != null)
            {
                _uiDocument.panelSettings = _panelSettings;
            }

            if (_layout != null)
            {
                _uiDocument.visualTreeAsset = _layout;
            }
        }

        private void OnEnable()
        {
            BindUi();
            NetworkPlayerController.LocalPlayerSpawned += OnLocalPlayerSpawned;
            SubscribeEvents();
            RefreshHud();
            PlayIntro();
        }

        private void OnDisable()
        {
            NetworkPlayerController.LocalPlayerSpawned -= OnLocalPlayerSpawned;
            UnsubscribeEvents();
        }

        private void BindUi()
        {
            var root = _uiDocument.rootVisualElement;
            if (root == null)
            {
                return;
            }

            ApplyTransparentRoot(root);

            if (_stylesheet != null && !root.styleSheets.Contains(_stylesheet))
            {
                root.styleSheets.Add(_stylesheet);
            }

            _crewPanel = root.Q<VisualElement>("station-crew-panel");
            _codePanel = root.Q<VisualElement>("station-code-panel");
            _joinCodeLabel = root.Q<Label>("station-join-code");
            _statusLabel = root.Q<Label>("station-status");
            _crewCountLabel = root.Q<Label>("station-crew-count");
            _copyToastLabel = root.Q<Label>("station-copy-toast");
            _crewList = root.Q<ScrollView>("station-crew-list");
            _copyCodeButton = root.Q<Button>("btn-station-copy-code");
            _startButton = root.Q<Button>("btn-station-start");

            _copyCodeButton?.RegisterCallback<ClickEvent>(_ => CopySessionCode());
            _startButton?.RegisterCallback<ClickEvent>(_ => OnStartClicked());
        }

        private static void ApplyTransparentRoot(VisualElement root)
        {
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;
            root.style.backgroundColor = Color.clear;
        }

        private void SubscribeEvents()
        {
            if (MultiplayerSessionService.Instance != null)
            {
                MultiplayerSessionService.Instance.SessionUpdated += RefreshHud;
            }

            if (ShipBoardingManager.Instance != null)
            {
                ShipBoardingManager.Instance.CaptainChanged += RefreshHud;
                ShipBoardingManager.Instance.PassengersChanged += RefreshHud;
            }
        }

        private void UnsubscribeEvents()
        {
            if (MultiplayerSessionService.Instance != null)
            {
                MultiplayerSessionService.Instance.SessionUpdated -= RefreshHud;
            }

            if (ShipBoardingManager.Instance != null)
            {
                ShipBoardingManager.Instance.CaptainChanged -= RefreshHud;
                ShipBoardingManager.Instance.PassengersChanged -= RefreshHud;
            }

            if (_localPlayer != null)
            {
                _localPlayer.LocationChanged -= OnLocationChanged;
            }
        }

        private void OnLocalPlayerSpawned(NetworkPlayerController player)
        {
            if (_localPlayer != null)
            {
                return;
            }

            _localPlayer = player;
            _localPlayer.LocationChanged += OnLocationChanged;
            RefreshHud();
        }

        private void OnLocationChanged(PlayerLocation location)
        {
            RefreshHud();
        }

        private void RefreshHud()
        {
            RefreshSessionCode();
            RefreshStatus();
            RefreshCrewList();
            UpdateStartButton();
        }

        private void RefreshSessionCode()
        {
            if (_joinCodeLabel == null || MultiplayerSessionService.Instance == null)
            {
                return;
            }

            var code = MultiplayerSessionService.Instance.SessionCode;
            _joinCodeLabel.text = string.IsNullOrEmpty(code) ? "------" : code;
        }

        private void RefreshStatus()
        {
            if (_statusLabel == null)
            {
                return;
            }

            var onShip = _localPlayer != null && _localPlayer.Location == PlayerLocation.Ship;
            _statusLabel.text = onShip ? "НА КОРАБЛЕ" : "НА СТАНЦИИ";
        }

        private void RefreshCrewList()
        {
            if (_crewList == null)
            {
                return;
            }

            _crewList.Clear();

            var service = MultiplayerSessionService.Instance;
            if (service == null || !service.IsInSession)
            {
                if (_crewCountLabel != null)
                {
                    _crewCountLabel.text = "0 / 4";
                }

                AddCrewLine("Нет активной сессии", false, false, false);
                return;
            }

            var players = service.GetPlayerInfos();
            if (_crewCountLabel != null)
            {
                _crewCountLabel.text = $"{players.Count} / {service.MaxPlayers}";
            }

            var localPlayerId = service.LocalPlayerId;
            var passengersOnShip = GetPassengersOnShip();
            var shipNames = GetDisplayNamesOnShip();

            foreach (var player in players)
            {
                var isSelf = !string.IsNullOrEmpty(localPlayerId) && player.PlayerId == localPlayerId;
                var onShip = shipNames.Contains(player.DisplayName);
                var suffix = player.IsHost ? "  //  ХОСТ" : onShip ? "  //  КОРАБЛЬ" : "  //  СТАНЦИЯ";
                var prefix = isSelf ? "▸ " : "○ ";
                var text = $"{prefix}{player.DisplayName}{suffix}";
                AddCrewLine(text, player.IsHost, isSelf, onShip);
            }
        }

        private HashSet<string> GetDisplayNamesOnShip()
        {
            var result = new HashSet<string>();
            var passengers = GetPassengersOnShip();
            var controllers = FindObjectsByType<NetworkPlayerController>();
            foreach (var controller in controllers)
            {
                if (passengers.Contains(controller.OwnerClientId))
                {
                    result.Add(controller.DisplayName);
                }
            }

            return result;
        }

        private HashSet<ulong> GetPassengersOnShip()
        {
            var result = new HashSet<ulong>();
            var manager = ShipBoardingManager.Instance;
            if (manager == null)
            {
                return result;
            }

            foreach (var clientId in manager.GetPassengerIds())
            {
                result.Add(clientId);
            }

            return result;
        }

        private void AddCrewLine(string text, bool isHost, bool isSelf, bool onShip)
        {
            var line = new Label(text) { name = "station-crew-line" };
            line.AddToClassList("station-crew-line");
            if (isHost)
            {
                line.AddToClassList("station-crew-line-host");
            }

            if (isSelf)
            {
                line.AddToClassList("station-crew-line-self");
            }

            if (onShip)
            {
                line.AddToClassList("station-crew-line-ship");
            }

            _crewList.Add(line);
        }

        private void UpdateStartButton()
        {
            if (_startButton == null)
            {
                return;
            }

            var showStart = _localPlayer != null
                            && _localPlayer.Location == PlayerLocation.Ship
                            && ShipBoardingManager.Instance != null
                            && ShipBoardingManager.Instance.IsLocalCaptain();

            if (showStart)
            {
                _startButton.RemoveFromClassList("station-hud-start-hidden");
                _startButton.AddToClassList("station-hud-start-visible");
            }
            else
            {
                _startButton.RemoveFromClassList("station-hud-start-visible");
                _startButton.AddToClassList("station-hud-start-hidden");
            }
        }

        private void CopySessionCode()
        {
            var code = MultiplayerSessionService.Instance?.SessionCode;
            if (string.IsNullOrEmpty(code))
            {
                return;
            }

            GUIUtility.systemCopyBuffer = code;
            ShowCopyToast("Код скопирован — отправьте другу");
        }

        private void ShowCopyToast(string message)
        {
            if (_copyToastLabel == null || _codePanel == null)
            {
                return;
            }

            _copyToastLabel.text = message;
            _copyToastLabel.RemoveFromClassList("station-copy-toast-hidden");
            _copyToastLabel.AddToClassList("station-copy-toast-visible");

            _hideToastSchedule?.Pause();
            _hideToastSchedule = _codePanel.schedule.Execute(() =>
            {
                _copyToastLabel.RemoveFromClassList("station-copy-toast-visible");
                _copyToastLabel.AddToClassList("station-copy-toast-hidden");
            }).StartingIn(CopyToastDurationMs);
        }

        private void OnStartClicked()
        {
            ShipBoardingManager.Instance?.RequestLaunchFromLocalCaptain();
        }

        private void PlayIntro()
        {
            AnimatePanel(_crewPanel, 80);
            AnimatePanel(_codePanel, 160);

            if (_startButton != null && _codePanel != null)
            {
                _startButton.RemoveFromClassList("station-hud-start-enter-active");
                _startButton.AddToClassList("station-hud-start-enter");
                _codePanel.schedule.Execute(() => _startButton.AddToClassList("station-hud-start-enter-active"))
                    .StartingIn(320);
            }
        }

        private static void AnimatePanel(VisualElement panel, long delayMs)
        {
            if (panel == null)
            {
                return;
            }

            panel.RemoveFromClassList("station-hud-panel-visible");
            panel.schedule.Execute(() => panel.AddToClassList("station-hud-panel-visible")).StartingIn(delayMs);
        }
    }
}
