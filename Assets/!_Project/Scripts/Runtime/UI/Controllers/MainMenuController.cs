using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Hosts the main menu UI Toolkit document.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuController : MonoBehaviour
    {
        [Header("UI Toolkit")]
        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        private UIDocument _uiDocument;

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

            if (_layout != null)
            {
                _uiDocument.visualTreeAsset = _layout;
            }

            if (_stylesheet != null && _uiDocument.rootVisualElement != null)
            {
                _uiDocument.rootVisualElement.styleSheets.Add(_stylesheet);
            }
        }
    }
}
