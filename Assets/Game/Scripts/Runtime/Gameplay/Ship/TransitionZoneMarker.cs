using UnityEngine;

namespace TPD.Space.Gameplay.Ship
{
    /// <summary>
    /// Flat green disc showing where to stand to trigger a ship transition.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TransitionZoneMarker : MonoBehaviour
    {
        private const string DiscChildName = "MarkerDisc";

        [SerializeField] private float _radiusX = 1.5f;
        [SerializeField] private float _radiusZ = 2.5f;
        [SerializeField] private float _height = 0.04f;
        [SerializeField] private Color _color = new(0.15f, 0.92f, 0.25f, 0.55f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Transform _discTransform;
        private Renderer _discRenderer;
        private MaterialPropertyBlock _propertyBlock;

        private void Awake()
        {
            EnsureDisc();
            ApplyAppearance();
        }

        private void OnValidate()
        {
            EnsureDisc();
            ApplyAppearance();
        }

        /// <summary>
        /// Sizes the marker to match a trigger box footprint.
        /// </summary>
        public void ConfigureFromTriggerSize(Vector3 triggerSize)
        {
            _radiusX = triggerSize.x * 0.5f;
            _radiusZ = triggerSize.z * 0.5f;
            EnsureDisc();
            ApplyAppearance();
        }

        private void EnsureDisc()
        {
            if (_discTransform == null)
            {
                var existing = transform.Find(DiscChildName);
                if (existing != null)
                {
                    _discTransform = existing;
                    _discRenderer = existing.GetComponent<Renderer>();
                }
            }

            if (_discTransform == null)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = DiscChildName;
                disc.transform.SetParent(transform, false);

                if (disc.TryGetComponent(out Collider collider))
                {
                    if (Application.isPlaying)
                    {
                        Destroy(collider);
                    }
                    else
                    {
                        DestroyImmediate(collider);
                    }
                }

                _discTransform = disc.transform;
                _discRenderer = disc.GetComponent<Renderer>();
            }

            _discTransform.localPosition = Vector3.zero;
            _discTransform.localRotation = Quaternion.identity;
            _discTransform.localScale = new Vector3(_radiusX * 2f, _height, _radiusZ * 2f);
        }

        private void ApplyAppearance()
        {
            if (_discTransform != null)
            {
                _discTransform.localPosition = Vector3.zero;
                _discTransform.localScale = new Vector3(_radiusX * 2f, _height, _radiusZ * 2f);
            }

            if (_discRenderer == null)
            {
                return;
            }

            _propertyBlock ??= new MaterialPropertyBlock();
            _discRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, _color);
            _propertyBlock.SetColor(ColorId, _color);
            _discRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
