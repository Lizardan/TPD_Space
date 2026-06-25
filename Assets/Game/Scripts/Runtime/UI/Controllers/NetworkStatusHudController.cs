using TPD.Space.Core;
using TPD.Space.Core.Networking;
using TPD.Space.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Persistent network telemetry HUD (menu-embedded + overlay on gameplay scenes).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-50)]
    public class NetworkStatusHudController : MonoBehaviour
    {
        private const int PanelSortOrder = 10000;
        private const float RefreshIntervalSeconds = 0.5f;
        private const string SettingsResourcePath = "UI/NetworkStatusHudSettings";

        private static NetworkStatusHudController s_instance;
        private static NetworkStatusHudSettings s_registeredSettings;
        private static StatusLabels s_menuLabels;
        private static bool s_menuLabelsBound;

        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        private UIDocument _uiDocument;
        private PanelSettings _runtimePanelSettings;
        private StatusLabels _overlayLabels;
        private float _nextRefreshTime;
        private bool _networkCallbacksRegistered;
        private bool _sessionEventsSubscribed;
        private bool _uiReady;

        public static NetworkStatusHudController Instance => s_instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreateOverlay()
        {
            if (!Application.isPlaying || s_instance != null)
            {
                return;
            }

            var loaderObject = new GameObject("[NetworkStatusHudLoader]");
            loaderObject.hideFlags = HideFlags.HideAndDontSave;
            loaderObject.AddComponent<NetworkStatusHudDeferredLoader>();
        }

        public static void RegisterSettings(NetworkStatusHudSettings settings)
        {
            if (settings != null)
            {
                s_registeredSettings = settings;
            }
        }

        public static void BindMenuRoot(VisualElement menuRoot)
        {
            if (menuRoot == null)
            {
                return;
            }

            s_menuLabels = StatusLabels.FromRoot(menuRoot.Q<VisualElement>("network-status-root"));
            s_menuLabelsBound = s_menuLabels.IsValid;
            ApplySnapshot(s_menuLabels);

            if (s_instance != null)
            {
                s_instance.UpdateOverlayVisibility(SceneManager.GetActiveScene());
            }
        }

        public static NetworkStatusHudController EnsureFromResources()
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            var settings = s_registeredSettings ?? Resources.Load<NetworkStatusHudSettings>(SettingsResourcePath);
            if (settings == null)
            {
                return null;
            }

            return EnsureOverlayExists(settings.PanelSettings, settings.Layout, settings.Stylesheet);
        }

        public static NetworkStatusHudController EnsureOverlayExists(
            PanelSettings panelSettings,
            VisualTreeAsset layout,
            StyleSheet stylesheet)
        {
            if (s_instance != null)
            {
                return s_instance;
            }

            if (panelSettings == null || layout == null)
            {
                Debug.LogError("[NetworkStatusHud] PanelSettings или Layout не заданы.");
                return null;
            }

            var hudObject = new GameObject("NetworkStatusHud");
            var document = hudObject.AddComponent<UIDocument>();
            var controller = hudObject.AddComponent<NetworkStatusHudController>();
            controller._panelSettings = panelSettings;
            controller._layout = layout;
            controller._stylesheet = stylesheet;
            controller._uiDocument = document;
            return controller;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;

            if (!TryGetComponent(out _uiDocument))
            {
                enabled = false;
                return;
            }

            if (transform.parent != null)
            {
                transform.SetParent(null);
            }

            DontDestroyOnLoad(gameObject);

            if (_panelSettings != null)
            {
                _runtimePanelSettings = Instantiate(_panelSettings);
                _runtimePanelSettings.sortingOrder = PanelSortOrder;
                _uiDocument.panelSettings = _runtimePanelSettings;
            }

            if (_layout != null)
            {
                _uiDocument.visualTreeAsset = _layout;
            }

            _uiDocument.sortingOrder = PanelSortOrder;
            UpdateOverlayVisibility(SceneManager.GetActiveScene());
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            _uiDocument.rootVisualElement?.schedule.Execute(TryInitializeUi).StartingIn(0);
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            NetworkStatusHub.Changed += HandleStatusChanged;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SubscribeSessionEvents();
            RegisterNetworkCallbacks();
            TryInitializeUi();
        }

        private void OnDisable()
        {
            NetworkStatusHub.Changed -= HandleStatusChanged;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            UnsubscribeSessionEvents();
            UnregisterNetworkCallbacks();
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }

            if (_runtimePanelSettings != null)
            {
                Destroy(_runtimePanelSettings);
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || Time.unscaledTime < _nextRefreshTime)
            {
                return;
            }

            _nextRefreshTime = Time.unscaledTime + RefreshIntervalSeconds;

            if (s_menuLabelsBound)
            {
                ApplySnapshot(s_menuLabels);
            }

            if (!_uiReady)
            {
                return;
            }

            RegisterNetworkCallbacks();
            SubscribeSessionEvents();

            if (ShouldShowOverlay())
            {
                ApplySnapshot(_overlayLabels);
            }
        }

        private void OnActiveSceneChanged(Scene previousScene, Scene nextScene)
        {
            if (previousScene.name == SceneNames.MenuMain && nextScene.name != SceneNames.MenuMain)
            {
                s_menuLabelsBound = false;
                s_menuLabels = default;
            }

            UpdateOverlayVisibility(nextScene);
            RefreshAllDisplays();
        }

        private void HandleStatusChanged()
        {
            RefreshAllDisplays();
        }

        private void TryInitializeUi()
        {
            if (_uiReady)
            {
                RefreshDisplay();
                return;
            }

            if (!BindOverlayUi())
            {
                _uiDocument.rootVisualElement?.schedule.Execute(TryInitializeUi).StartingIn(100);
                return;
            }

            _uiReady = true;
            RefreshAllDisplays();
        }

        private bool BindOverlayUi()
        {
            var root = _uiDocument.rootVisualElement;
            if (root == null)
            {
                return false;
            }

            root.style.backgroundColor = Color.clear;
            root.pickingMode = PickingMode.Ignore;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;

            if (_stylesheet != null && !root.styleSheets.Contains(_stylesheet))
            {
                root.styleSheets.Add(_stylesheet);
            }

            _overlayLabels = StatusLabels.FromRoot(root.Q<VisualElement>("network-status-root"));
            return _overlayLabels.IsValid;
        }

        private void UpdateOverlayVisibility(Scene scene)
        {
            if (!Application.isPlaying)
            {
                return;
            }

            var showOverlay = ShouldShowOverlay(scene);
            var root = _uiDocument != null ? _uiDocument.rootVisualElement : null;
            if (root != null)
            {
                root.style.display = showOverlay ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (showOverlay && _uiReady)
            {
                ApplySnapshot(_overlayLabels);
            }
        }

        private bool ShouldShowOverlay()
        {
            return ShouldShowOverlay(SceneManager.GetActiveScene());
        }

        private static bool ShouldShowOverlay(Scene scene)
        {
            return scene.name != SceneNames.MenuMain;
        }

        private void RefreshAllDisplays()
        {
            ApplySnapshot(s_menuLabelsBound ? s_menuLabels : default);

            if (_uiReady && ShouldShowOverlay())
            {
                RefreshDisplay();
            }
        }

        private void RefreshDisplay()
        {
            if (!_uiReady && !BindOverlayUi())
            {
                return;
            }

            RegisterNetworkCallbacks();
            SubscribeSessionEvents();
            ApplySnapshot(_overlayLabels);
        }

        private static void ApplySnapshot(StatusLabels labels)
        {
            if (!labels.IsValid)
            {
                return;
            }

            var snapshot = NetworkStatusHub.BuildSnapshot();

            if (labels.Headline != null && labels.Headline.text != snapshot.Headline)
            {
                labels.Headline.text = snapshot.Headline;
            }

            SetText(labels.Event, snapshot.LastEvent);
            SetText(labels.Scene, snapshot.SceneName);
        }

        private readonly struct StatusLabels
        {
            public StatusLabels(Label headline, Label eventLabel, Label scene)
            {
                Headline = headline;
                Event = eventLabel;
                Scene = scene;
            }

            public Label Headline { get; }
            public Label Event { get; }
            public Label Scene { get; }

            public bool IsValid => Headline != null;

            public static StatusLabels FromRoot(VisualElement root)
            {
                if (root == null)
                {
                    return default;
                }

                return new StatusLabels(
                    root.Q<Label>("label-net-headline"),
                    root.Q<Label>("label-net-event"),
                    root.Q<Label>("label-net-scene"));
            }
        }

        private sealed class NetworkStatusHudDeferredLoader : MonoBehaviour
        {
            private System.Collections.IEnumerator Start()
            {
                yield return null;
                EnsureFromResources();
                Destroy(gameObject);
            }
        }

        private void SubscribeSessionEvents()
        {
            if (_sessionEventsSubscribed || MultiplayerSessionService.Instance == null)
            {
                return;
            }

            MultiplayerSessionService.Instance.SessionUpdated += HandleStatusChanged;
            MultiplayerSessionService.Instance.LeftSession += HandleStatusChanged;
            _sessionEventsSubscribed = true;
        }

        private void UnsubscribeSessionEvents()
        {
            if (MultiplayerSessionService.Instance != null)
            {
                MultiplayerSessionService.Instance.SessionUpdated -= HandleStatusChanged;
                MultiplayerSessionService.Instance.LeftSession -= HandleStatusChanged;
            }

            _sessionEventsSubscribed = false;
        }

        private void RegisterNetworkCallbacks()
        {
            if (_networkCallbacksRegistered)
            {
                return;
            }

            var networkManager = NetworkManager.Singleton;
            if (networkManager == null)
            {
                return;
            }

            networkManager.OnClientConnectedCallback += OnNetworkChanged;
            networkManager.OnClientDisconnectCallback += OnNetworkChanged;
            networkManager.OnServerStarted += OnNetworkStateChanged;
            networkManager.OnClientStarted += OnNetworkStateChanged;
            networkManager.OnTransportFailure += OnTransportFailure;
            _networkCallbacksRegistered = true;
        }

        private void UnregisterNetworkCallbacks()
        {
            if (!_networkCallbacksRegistered)
            {
                return;
            }

            var networkManager = NetworkManager.Singleton;
            if (networkManager != null)
            {
                networkManager.OnClientConnectedCallback -= OnNetworkChanged;
                networkManager.OnClientDisconnectCallback -= OnNetworkChanged;
                networkManager.OnServerStarted -= OnNetworkStateChanged;
                networkManager.OnClientStarted -= OnNetworkStateChanged;
                networkManager.OnTransportFailure -= OnTransportFailure;
            }

            _networkCallbacksRegistered = false;
        }

        private void OnNetworkChanged(ulong clientId)
        {
            RefreshAllDisplays();
        }

        private void OnNetworkStateChanged()
        {
            RefreshAllDisplays();
        }

        private void OnTransportFailure()
        {
            NetworkStatusHub.Publish("Сбой транспорта Netcode.");
            RefreshAllDisplays();
        }

        private static void SetText(Label label, string value)
        {
            if (label == null || label.text == value)
            {
                return;
            }

            label.text = value;
        }
    }
}
