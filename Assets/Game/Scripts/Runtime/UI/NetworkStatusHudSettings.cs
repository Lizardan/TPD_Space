using UnityEngine;
using UnityEngine.UIElements;

namespace TPD.Space.UI
{
    /// <summary>
    /// Asset references for the persistent network status HUD.
    /// </summary>
    [CreateAssetMenu(fileName = "NetworkStatusHudSettings", menuName = "Game/UI/Network Status HUD Settings")]
    public class NetworkStatusHudSettings : ScriptableObject
    {
        [SerializeField] private PanelSettings _panelSettings;
        [SerializeField] private VisualTreeAsset _layout;
        [SerializeField] private StyleSheet _stylesheet;

        public PanelSettings PanelSettings => _panelSettings;
        public VisualTreeAsset Layout => _layout;
        public StyleSheet Stylesheet => _stylesheet;
    }
}
