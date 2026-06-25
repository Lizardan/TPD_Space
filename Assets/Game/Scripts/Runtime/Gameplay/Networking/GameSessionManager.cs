using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Gameplay.Networking
{
    /// <summary>
    /// Placeholder marker for the flight Game scene.
    /// </summary>
    public class GameSessionManager : NetworkBehaviour
    {
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Debug.Log($"[GameSessionManager] Flight scene active. IsServer={IsServer}");
        }
    }
}
