using TPD.Space.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Spawns the persistent network status HUD from the Bootstrap scene.
    /// </summary>
    public class NetworkStatusHudBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkStatusHudSettings _settings;
        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        private void Awake()
        {
            if (_settings != null)
            {
                NetworkStatusHudController.RegisterSettings(_settings);
                NetworkStatusHudController.EnsureOverlayExists(
                    _settings.PanelSettings,
                    _settings.Layout,
                    _settings.Stylesheet);
                return;
            }

            if (_panelSettings != null && _layout != null)
            {
                NetworkStatusHudController.EnsureOverlayExists(_panelSettings, _layout, _stylesheet);
                return;
            }

            NetworkStatusHudController.EnsureFromResources();
        }
    }
}
