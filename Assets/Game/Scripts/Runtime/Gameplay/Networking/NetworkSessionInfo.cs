using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Gameplay.Networking
{
    /// <summary>
    /// Placeholder networked session marker for the test gameplay scene.
    /// </summary>
    public class NetworkSessionInfo : NetworkBehaviour
    {
        private float _pulseTime;

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            _pulseTime += Time.deltaTime;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Debug.Log($"[NetworkSessionInfo] Spawned. IsHost={IsHost}, IsClient={IsClient}, ClientId={OwnerClientId}");
        }
    }
}
