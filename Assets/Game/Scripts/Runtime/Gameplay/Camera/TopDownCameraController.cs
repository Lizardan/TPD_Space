using UnityEngine;

namespace TPD.Space.Gameplay.Camera
{
    /// <summary>
    /// Top-down camera that follows the local player.
    /// </summary>
    [DefaultExecutionOrder(10_000)]
    public class TopDownCameraController : MonoBehaviour
    {
        private static TopDownCameraController s_instance;

        [SerializeField] private Vector3 _offset = new(0f, 18f, -8f);
        [SerializeField] private float _followSmooth = 8f;
        [SerializeField] private float _teleportSnapThreshold = 2f;

        private Transform _target;
        private Quaternion _followRotation;
        private Vector3 _lastFollowTargetPosition;
        private bool _hasLastFollowTargetPosition;

        public static TopDownCameraController Instance => s_instance;

        private float TeleportSnapThresholdSq => _teleportSnapThreshold * _teleportSnapThreshold;

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            UpdateFollowRotation();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            UpdateFollowRotation();
        }
#endif

        private void OnEnable()
        {
            Application.onBeforeRender += OnBeforeRender;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
        }

        private void OnDestroy()
        {
            Application.onBeforeRender -= OnBeforeRender;

            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void LateUpdate()
        {
            FollowTargetSmooth();
        }

        private void OnBeforeRender()
        {
            if (_target == null)
            {
                return;
            }

            var targetPosition = _target.position;
            if (!_hasLastFollowTargetPosition
                || Vector3.SqrMagnitude(targetPosition - _lastFollowTargetPosition) >= TeleportSnapThresholdSq)
            {
                SnapToTargetPosition(targetPosition);
            }
        }

        private void FollowTargetSmooth()
        {
            if (_target == null)
            {
                return;
            }

            var targetPosition = _target.position;
            var desired = targetPosition + _offset;

            if (!_hasLastFollowTargetPosition
                || Vector3.SqrMagnitude(targetPosition - _lastFollowTargetPosition) >= TeleportSnapThresholdSq)
            {
                transform.position = desired;
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, desired, _followSmooth * Time.deltaTime);
            }

            transform.rotation = _followRotation;
            _lastFollowTargetPosition = targetPosition;
            _hasLastFollowTargetPosition = true;
        }

        private void UpdateFollowRotation()
        {
            var lookDirection = -_offset;
            if (lookDirection.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            _followRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
        }

        /// <summary>
        /// Instantly moves the camera to frame a world position (e.g. after teleport).
        /// </summary>
        public void SnapToTargetPosition(Vector3 targetWorldPosition)
        {
            transform.position = targetWorldPosition + _offset;
            transform.rotation = _followRotation;
            _lastFollowTargetPosition = targetWorldPosition;
            _hasLastFollowTargetPosition = true;
        }

        /// <summary>
        /// Assigns the transform the camera should follow.
        /// </summary>
        public void FollowTarget(Transform target)
        {
            _target = target;
            if (_target != null)
            {
                SnapToTargetPosition(_target.position);
            }
        }
    }
}
