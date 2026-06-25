using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Minimal flight scene HUD banner.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FlightHudController : MonoBehaviour
    {
        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        private UIDocument _uiDocument;
        private VisualElement _banner;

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

            _banner = root.Q<VisualElement>("flight-hud-banner");
            if (_banner != null)
            {
                _banner.schedule.Execute(() => _banner.AddToClassList("flight-hud-banner-visible")).StartingIn(200);
            }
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
    }
}
