using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Core.Networking
{
    /// <summary>
    /// Prevents Netcode shutdown exceptions when exiting Play Mode without an active session.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-2000)]
    public class NetworkShutdownGuard : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void RegisterQuitHandler()
        {
            Application.quitting -= NetworkShutdownUtility.PrepareNetworkManagersForQuit;
            Application.quitting += NetworkShutdownUtility.PrepareNetworkManagersForQuit;
        }
    }
}
