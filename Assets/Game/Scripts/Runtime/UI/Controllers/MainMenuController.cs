using System.Collections.Generic;
using TPD.Space.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Sci-fi cockpit main menu. Layout authored for 1920x1080; PanelSettings scales to screen.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuController : MonoBehaviour
    {
        private const string PrefsMasterVolume = "Settings.MasterVolume";
        private const string PrefsMusicVolume = "Settings.MusicVolume";
        private const string PrefsSfxVolume = "Settings.SfxVolume";

        [Header("UI Toolkit")]
        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        [Header("Multiplayer")]
        [SerializeField] private MultiplayerLobbyController _multiplayerLobby;

        [Header("Pilot Preview")]
        [SerializeField] private MenuPilotPreview _pilotPreview;

        [Header("Animation")]
        [SerializeField] private float _buttonStaggerMs = 90f;
        [SerializeField] private float _introDelayMs = 200f;
        [SerializeField] private float _gridScrollSpeed = 36f;
        [SerializeField] private float _starsScrollSpeed = 14f;
        [SerializeField] private float _scanlineSpeed = 220f;

        private UIDocument _uiDocument;
        private Texture2D _gridTexture;
        private Texture2D _starsTexture;
        private bool _isUiBound;
        private bool _isSettingsOpen;
        private float _animTime;

        private VisualElement _bgGrid;
        private VisualElement _bgStars;
        private VisualElement _bgScanlines;
        private VisualElement _bgOrbCyan;
        private VisualElement _bgOrbAmber;
        private VisualElement _settingsOverlay;
        private VisualElement _settingsPanel;
        private VisualElement _titleBlock;
        private VisualElement _cockpitConsole;
        private VisualElement _pilotBlock;
        private Image _pilotPreviewImage;
        private Button _cubeShapeButton;
        private Button _sphereShapeButton;
        private Slider _masterSlider;
        private Slider _musicSlider;
        private Slider _sfxSlider;
        private Toggle _fullscreenToggle;
        private TextField _nicknameField;

        private void Awake()
        {
            if (!TryGetComponent(out _uiDocument))
            {
                Debug.LogError("UIDocument is missing on MainMenuController.", this);
                enabled = false;
                return;
            }

            if (_panelSettings != null)
            {
                _uiDocument.panelSettings = _panelSettings;
            }

            if (_layout != null && _uiDocument.visualTreeAsset != _layout)
            {
                _uiDocument.visualTreeAsset = _layout;
            }
        }

        private void OnEnable()
        {
            if (!TryGetComponent(out _uiDocument))
            {
                return;
            }

            if (_panelSettings != null)
            {
                _uiDocument.panelSettings = _panelSettings;
            }

            if (_layout != null && _uiDocument.visualTreeAsset != _layout)
            {
                _uiDocument.visualTreeAsset = _layout;
            }

            ApplyStylesheet();
            ApplyRootLayout();

            if (!Application.isPlaying)
            {
                SetupEditorPreview();
                return;
            }

            _isUiBound = false;
            EnsurePilotPreview();
            BindUi();
            PlayIntroAnimation();
        }

        private void OnDisable()
        {
            _isUiBound = false;
            CleanupTextures();
        }

        private void EnsurePilotPreview()
        {
            if (_pilotPreview != null)
            {
                return;
            }

            _pilotPreview = GetComponentInChildren<MenuPilotPreview>(true);
            if (_pilotPreview != null)
            {
                return;
            }

            var previewRoot = new GameObject("PilotPreview");
            previewRoot.transform.SetParent(transform, false);
            _pilotPreview = previewRoot.AddComponent<MenuPilotPreview>();
        }

        private void Update()
        {
            if (!Application.isPlaying || !_isUiBound)
            {
                return;
            }

            _animTime += Time.deltaTime;
            AnimateBackground();
        }

        private void OnDestroy()
        {
            CleanupTextures();
        }

        private void CleanupTextures()
        {
            if (_gridTexture == null && _starsTexture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                if (_gridTexture != null)
                {
                    Destroy(_gridTexture);
                }

                if (_starsTexture != null)
                {
                    Destroy(_starsTexture);
                }
            }
            else
            {
                if (_gridTexture != null)
                {
                    DestroyImmediate(_gridTexture);
                }

                if (_starsTexture != null)
                {
                    DestroyImmediate(_starsTexture);
                }
            }

            _gridTexture = null;
            _starsTexture = null;
        }

        private void ApplyStylesheet()
        {
            var root = _uiDocument.rootVisualElement;
            if (root == null)
            {
                return;
            }

            if (_stylesheet != null && !root.styleSheets.Contains(_stylesheet))
            {
                root.styleSheets.Add(_stylesheet);
            }
        }

        private void ApplyRootLayout()
        {
            var root = _uiDocument.rootVisualElement;
            if (root == null)
            {
                return;
            }

            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.right = 0;
            root.style.bottom = 0;
            root.style.flexGrow = 1f;

            var menuRoot = root.Q<VisualElement>("menu-root");
            if (menuRoot == null)
            {
                return;
            }

            menuRoot.style.position = Position.Absolute;
            menuRoot.style.left = 0;
            menuRoot.style.top = 0;
            menuRoot.style.right = 0;
            menuRoot.style.bottom = 0;
        }

        private void SetupEditorPreview()
        {
            var menuRoot = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            if (menuRoot == null)
            {
                return;
            }

            SetupBackground(menuRoot);
        }

        private void BindUi()
        {
            var root = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            if (root == null || _isUiBound)
            {
                return;
            }

            SetupBackground(root);
            SetupMenuButtons(root);
            SetupPilotPanel(root);
            SetupSettings(root);
            NetworkStatusHudController.BindMenuRoot(root);
            _isUiBound = true;
        }

        private void SetupBackground(VisualElement root)
        {
            _bgGrid = root.Q<VisualElement>("bg-grid");
            _bgStars = root.Q<VisualElement>("bg-stars");
            _bgScanlines = root.Q<VisualElement>("bg-scanlines");
            _bgOrbCyan = root.Q<VisualElement>("bg-orb-cyan");
            _bgOrbAmber = root.Q<VisualElement>("bg-orb-amber");

            CleanupTextures();

            _gridTexture = SciFiGridTexture.Create(512);
            _starsTexture = SciFiStarsTexture.Create(1920, 1080);

            if (_bgGrid != null)
            {
                _bgGrid.style.backgroundImage = new StyleBackground(_gridTexture);
            }

            if (_bgStars != null)
            {
                _bgStars.style.backgroundImage = new StyleBackground(_starsTexture);
            }
        }

        private void AnimateBackground()
        {
            if (_bgGrid != null)
            {
                var gridOffset = (_animTime * _gridScrollSpeed) % 512f;
                _bgGrid.style.translate = new Translate(0, gridOffset);
            }

            if (_bgStars != null)
            {
                var starOffset = (_animTime * _starsScrollSpeed) % 1080f;
                _bgStars.style.translate = new Translate(0, -starOffset);
            }

            if (_bgScanlines != null)
            {
                var scanY = (_animTime * _scanlineSpeed) % 1200f - 120f;
                _bgScanlines.style.translate = new Translate(0, scanY);
                _bgScanlines.style.opacity = 0.08f + Mathf.PingPong(_animTime * 0.5f, 0.06f);
            }

            if (_bgOrbCyan != null)
            {
                var pulse = 0.08f + Mathf.PingPong(_animTime * 0.35f, 0.06f);
                _bgOrbCyan.style.opacity = pulse;
                var scale = 1f + Mathf.Sin(_animTime * 0.5f) * 0.04f;
                _bgOrbCyan.style.scale = new Scale(new Vector2(scale, scale));
            }

            if (_bgOrbAmber != null)
            {
                var pulse = 0.05f + Mathf.PingPong(_animTime * 0.28f, 0.04f);
                _bgOrbAmber.style.opacity = pulse;
                var scale = 1f + Mathf.Sin(_animTime * 0.4f + 1.2f) * 0.05f;
                _bgOrbAmber.style.scale = new Scale(new Vector2(scale, scale));
            }
        }

        private void SetupMenuButtons(VisualElement root)
        {
            _titleBlock = root.Q<VisualElement>("title-block");

            root.Q<Button>("btn-new-game")?.RegisterCallback<ClickEvent>(_ => OnNewGameClicked());
            root.Q<Button>("btn-multiplayer")?.RegisterCallback<ClickEvent>(_ => OnMultiplayerClicked());
            root.Q<Button>("btn-settings")?.RegisterCallback<ClickEvent>(_ => OpenSettings());
            root.Q<Button>("btn-exit")?.RegisterCallback<ClickEvent>(_ => QuitGame());
        }

        private void SetupPilotPanel(VisualElement root)
        {
            _cockpitConsole = root.Q<VisualElement>("cockpit-console");
            _pilotBlock = root.Q<VisualElement>("pilot-block");
            _pilotPreviewImage = root.Q<Image>("pilot-preview-image");
            _cubeShapeButton = root.Q<Button>("btn-shape-cube");
            _sphereShapeButton = root.Q<Button>("btn-shape-sphere");
            _nicknameField = root.Q<TextField>("field-nickname");

            if (_pilotPreview != null && _pilotPreviewImage != null && _pilotPreview.Texture != null)
            {
                _pilotPreviewImage.style.backgroundImage = Background.FromRenderTexture(_pilotPreview.Texture);
            }

            if (_nicknameField != null)
            {
                _nicknameField.value = PlayerProfile.Nickname;
                _nicknameField.RegisterValueChangedCallback(evt =>
                {
                    PlayerProfile.Nickname = evt.newValue;
                    _ = PlayerProfile.SyncNicknameToAuthenticationAsync();
                });
            }

            _cubeShapeButton?.RegisterCallback<ClickEvent>(_ => SelectCharacterShape(PlayerCharacterShape.Cube));
            _sphereShapeButton?.RegisterCallback<ClickEvent>(_ => SelectCharacterShape(PlayerCharacterShape.Sphere));
            UpdateCharacterShapeButtons(PlayerProfile.CharacterShape);
            _pilotPreview?.SetShape(PlayerProfile.CharacterShape);
            SetupPilotPanelHeightSync(root);
        }

        private void SetupPilotPanelHeightSync(VisualElement root)
        {
            if (_cockpitConsole == null || _pilotBlock == null)
            {
                return;
            }

            _cockpitConsole.RegisterCallback<GeometryChangedEvent>(_ => SyncPilotPanelHeight());
            root.schedule.Execute(SyncPilotPanelHeight).StartingIn(50);
            root.schedule.Execute(SyncPilotPanelHeight).StartingIn(500);
        }

        private void SyncPilotPanelHeight()
        {
            if (_cockpitConsole == null || _pilotBlock == null)
            {
                return;
            }

            var height = _cockpitConsole.resolvedStyle.height;
            if (height <= 0f || float.IsNaN(height))
            {
                return;
            }

            _pilotBlock.style.height = height;
        }

        private void SelectCharacterShape(PlayerCharacterShape shape)
        {
            PlayerProfile.CharacterShape = shape;
            _pilotPreview?.SetShape(shape);
            UpdateCharacterShapeButtons(shape);
        }

        private void UpdateCharacterShapeButtons(PlayerCharacterShape shape)
        {
            var isCube = shape == PlayerCharacterShape.Cube;
            SetShapeButtonSelected(_cubeShapeButton, isCube);
            SetShapeButtonSelected(_sphereShapeButton, !isCube);
        }

        private static void SetShapeButtonSelected(Button button, bool selected)
        {
            if (button == null)
            {
                return;
            }

            if (selected)
            {
                button.AddToClassList("pilot-shape-selected");
            }
            else
            {
                button.RemoveFromClassList("pilot-shape-selected");
            }
        }

        private void SetupSettings(VisualElement root)
        {
            _settingsOverlay = root.Q<VisualElement>("settings-overlay");
            _settingsPanel = root.Q<VisualElement>("settings-panel");

            _masterSlider = root.Q<Slider>("slider-master");
            _musicSlider = root.Q<Slider>("slider-music");
            _sfxSlider = root.Q<Slider>("slider-sfx");
            _fullscreenToggle = root.Q<Toggle>("toggle-fullscreen");

            LoadSettings();

            _masterSlider?.RegisterValueChangedCallback(evt => ApplyMasterVolume(evt.newValue));
            _musicSlider?.RegisterValueChangedCallback(evt => PlayerPrefs.SetFloat(PrefsMusicVolume, evt.newValue));
            _sfxSlider?.RegisterValueChangedCallback(evt => PlayerPrefs.SetFloat(PrefsSfxVolume, evt.newValue));
            _fullscreenToggle?.RegisterValueChangedCallback(evt => Screen.fullScreen = evt.newValue);

            root.Q<Button>("btn-close-settings")?.RegisterCallback<ClickEvent>(_ => CloseSettings());
            _settingsOverlay?.Q<VisualElement>("settings-backdrop")
                ?.RegisterCallback<ClickEvent>(_ => CloseSettings());
        }

        private void LoadSettings()
        {
            if (_masterSlider != null)
            {
                _masterSlider.value = PlayerPrefs.GetFloat(PrefsMasterVolume, 80f);
                ApplyMasterVolume(_masterSlider.value);
            }

            if (_musicSlider != null)
            {
                _musicSlider.value = PlayerPrefs.GetFloat(PrefsMusicVolume, 70f);
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.value = PlayerPrefs.GetFloat(PrefsSfxVolume, 85f);
            }

            if (_fullscreenToggle != null)
            {
                _fullscreenToggle.value = Screen.fullScreen;
            }
        }

        private void ApplyMasterVolume(float value)
        {
            AudioListener.volume = value / 100f;
            PlayerPrefs.SetFloat(PrefsMasterVolume, value);
        }

        private void PlayIntroAnimation()
        {
            var root = _uiDocument.rootVisualElement?.Q<VisualElement>("menu-root");
            if (root == null)
            {
                return;
            }

            if (_titleBlock != null)
            {
                _titleBlock.AddToClassList("title-block-hidden");
                root.schedule.Execute(() =>
                {
                    _titleBlock.RemoveFromClassList("title-block-hidden");
                    _titleBlock.AddToClassList("title-block-enter");
                }).StartingIn((long)_introDelayMs);
            }

            if (_pilotBlock != null)
            {
                _pilotBlock.AddToClassList("pilot-block-hidden");
                root.schedule.Execute(() =>
                {
                    _pilotBlock.RemoveFromClassList("pilot-block-hidden");
                    _pilotBlock.AddToClassList("pilot-block-enter");
                }).StartingIn((long)(_introDelayMs + 120));
            }

            var buttons = root.Query<Button>(className: "menu-btn").ToList();
            for (var i = 0; i < buttons.Count; i++)
            {
                var button = buttons[i];
                if (button.name == "btn-close-settings"
                    || button.name == "btn-shape-cube"
                    || button.name == "btn-shape-sphere"
                    || IsDescendantOf(button, "multiplayer-overlay"))
                {
                    continue;
                }

                button.AddToClassList("menu-btn-hidden");
                var index = i;
                root.schedule.Execute(() =>
                {
                    button.RemoveFromClassList("menu-btn-hidden");
                    button.AddToClassList("menu-btn-enter");
                }).StartingIn((long)(_introDelayMs + 350 + index * _buttonStaggerMs));
            }
        }

        private void OpenSettings()
        {
            if (_isSettingsOpen || _settingsOverlay == null || _settingsPanel == null)
            {
                return;
            }

            _isSettingsOpen = true;
            _settingsOverlay.RemoveFromClassList("settings-hidden");
            _settingsOverlay.AddToClassList("settings-visible");
            _settingsPanel.RemoveFromClassList("settings-panel-closed");
            _settingsPanel.AddToClassList("settings-panel-open");
        }

        private void CloseSettings()
        {
            if (!_isSettingsOpen || _settingsOverlay == null || _settingsPanel == null)
            {
                return;
            }

            _isSettingsOpen = false;
            _settingsPanel.RemoveFromClassList("settings-panel-open");
            _settingsPanel.AddToClassList("settings-panel-closed");

            _settingsOverlay.schedule.Execute(() =>
            {
                _settingsOverlay.RemoveFromClassList("settings-visible");
                _settingsOverlay.AddToClassList("settings-hidden");
                _settingsPanel.RemoveFromClassList("settings-panel-closed");
            }).StartingIn(280);
        }

        private static void OnNewGameClicked()
        {
            Debug.Log("[MainMenu] Новая игра — загрузка сцены будет добавлена позже.");
        }

        private void OnMultiplayerClicked()
        {
            if (_multiplayerLobby == null)
            {
                TryGetComponent(out _multiplayerLobby);
            }

            if (_multiplayerLobby != null)
            {
                _multiplayerLobby.Open();
                return;
            }

            Debug.LogWarning("[MainMenu] MultiplayerLobbyController не найден на UIManager.");
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static bool IsDescendantOf(VisualElement element, string ancestorName)
        {
            for (var current = element?.parent; current != null; current = current.parent)
            {
                if (current.name == ancestorName)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal static class SciFiGridTexture
    {
        public static Texture2D Create(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "SciFiMenuGrid"
            };

            var baseColor = new Color(0.02f, 0.05f, 0.1f, 1f);
            var minorGrid = new Color(0f, 0.75f, 0.95f, 0.14f);
            var majorGrid = new Color(0f, 0.95f, 1f, 0.32f);

            const int cell = 32;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var color = baseColor;

                    if (x % cell == 0 || y % cell == 0)
                    {
                        color = Color.Lerp(color, minorGrid, minorGrid.a);
                    }

                    if (x % (cell * 4) == 0 || y % (cell * 4) == 0)
                    {
                        color = Color.Lerp(color, majorGrid, majorGrid.a);
                    }

                    var noise = Mathf.PerlinNoise(x * 0.04f, y * 0.04f) * 0.035f;
                    color.r += noise;
                    color.g += noise + 0.01f;
                    color.b += noise + 0.02f;

                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply();
            return texture;
        }
    }

    internal static class SciFiStarsTexture
    {
        public static Texture2D Create(int width, int height)
        {
            var texture = new Texture2D(width, height * 2, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                name = "SciFiMenuStars"
            };

            var clear = new Color(0f, 0f, 0f, 0f);

            for (var y = 0; y < texture.height; y++)
            {
                for (var x = 0; x < texture.width; x++)
                {
                    texture.SetPixel(x, y, clear);
                }
            }

            var random = new System.Random(42);
            var starCount = 420;

            for (var i = 0; i < starCount; i++)
            {
                var x = random.Next(0, width);
                var y = random.Next(0, texture.height);
                var brightness = 0.35f + (float)random.NextDouble() * 0.65f;
                var tint = random.NextDouble() > 0.85f
                    ? new Color(0.6f, 0.9f, 1f, brightness)
                    : new Color(1f, 1f, 1f, brightness * 0.85f);
                var size = random.Next(1, 3);

                for (var oy = 0; oy < size; oy++)
                {
                    for (var ox = 0; ox < size; ox++)
                    {
                        var px = x + ox;
                        var py = y + oy;
                        if (px < width && py < texture.height)
                        {
                            texture.SetPixel(px, py, tint);
                        }
                    }
                }
            }

            texture.Apply();
            return texture;
        }
    }
}
