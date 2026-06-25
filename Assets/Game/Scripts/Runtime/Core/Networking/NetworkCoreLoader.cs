using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// Ensures Bootstrap network objects exist when Play Mode starts from a non-Bootstrap scene.
    /// </summary>
    public static class NetworkCoreLoader
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ScheduleNetworkCoreLoad()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            var runnerObject = new GameObject("[NetworkCoreLoader]");
            runnerObject.hideFlags = HideFlags.HideAndDontSave;
            runnerObject.AddComponent<NetworkCoreLoaderRunner>();
        }

        private sealed class NetworkCoreLoaderRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                yield return null;

                if (HasNetworkCore() || IsBootstrapActive())
                {
                    Destroy(gameObject);
                    yield break;
                }

                SceneManager.LoadScene(SceneNames.Bootstrap, LoadSceneMode.Additive);
                NetworkStatusHub.Publish("Загрузка сетевого стека...");
                Destroy(gameObject);
            }

            private static bool IsBootstrapActive()
            {
                if (SceneManager.GetActiveScene().name == SceneNames.Bootstrap)
                {
                    return true;
                }

                return SceneManager.GetSceneByName(SceneNames.Bootstrap).isLoaded;
            }

            private static bool HasNetworkCore()
            {
                return Object.FindAnyObjectByType<NetworkBootstrap>() != null
                       && Object.FindAnyObjectByType<NetworkManager>() != null;
            }
        }
    }
}
