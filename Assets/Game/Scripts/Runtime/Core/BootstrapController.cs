using System.Threading.Tasks;
using TPD.Space.Core.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TPD.Space.Core
{
    /// <summary>
    /// Entry point on the bootstrap scene. Loads the initial gameplay scene after core systems initialize.
    /// </summary>
    public class BootstrapController : MonoBehaviour
    {
        [SerializeField] private string _initialScene = SceneNames.MenuMain;

        private async void Start()
        {
            if (string.IsNullOrWhiteSpace(_initialScene))
            {
                Debug.LogError("Bootstrap initial scene is not configured.", this);
                return;
            }

            try
            {
                await NetworkBootstrap.EnsureInitializedAsync();
            }
            catch (System.Exception exception)
            {
                Debug.LogError($"[BootstrapController] Network init failed: {exception.Message}", this);
                return;
            }

            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.name == _initialScene)
            {
                return;
            }

            SceneManager.LoadScene(_initialScene);
        }
    }
}
