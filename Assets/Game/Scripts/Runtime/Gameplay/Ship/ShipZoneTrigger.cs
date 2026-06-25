using TPD.Space.Gameplay.Player;
using Unity.Netcode;
using UnityEngine;

namespace TPD.Space.Gameplay.Ship
{
    /// <summary>
    /// Trigger zones for boarding and leaving the ship.
    /// </summary>
    public class ShipZoneTrigger : MonoBehaviour
    {
        public enum ZoneType
        {
            BoardShip,
            ExitShip
        }

        [SerializeField] private ZoneType _zoneType;

        private void Awake()
        {
            EnsureTransitionMarker();
        }

        private void EnsureTransitionMarker()
        {
            if (TryGetComponent<TransitionZoneMarker>(out var existing))
            {
                if (TryGetComponent(out BoxCollider box))
                {
                    existing.ConfigureFromTriggerSize(box.size);
                }

                return;
            }

            var marker = gameObject.AddComponent<TransitionZoneMarker>();
            if (TryGetComponent(out BoxCollider triggerBox))
            {
                marker.ConfigureFromTriggerSize(triggerBox.size);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.TryGetComponent<NetworkPlayerController>(out var player))
            {
                return;
            }

            if (!player.IsOwner)
            {
                return;
            }

            switch (_zoneType)
            {
                case ZoneType.BoardShip:
                    if (player.Location != PlayerLocation.Station)
                    {
                        return;
                    }

                    player.BoardShipRequestRpc();
                    break;
                case ZoneType.ExitShip:
                    if (player.Location != PlayerLocation.Ship)
                    {
                        return;
                    }

                    player.LeaveShipRequestRpc();
                    break;
            }
        }
    }
}
