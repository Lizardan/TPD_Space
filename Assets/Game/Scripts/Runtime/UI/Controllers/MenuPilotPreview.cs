using TPD.Space.Core;
using TPD.Space.Gameplay.Player;
using UnityEngine;

namespace TPD.Space.UI.Controllers
{
    /// <summary>
    /// Renders a rotating player preview for the main menu pilot panel.
    /// </summary>
    public class MenuPilotPreview : MonoBehaviour
    {
        private const int PreviewLayer = 31;

        [SerializeField] private int _textureSize = 512;
        [SerializeField] private float _rotationSpeed = 28f;
        [SerializeField] private Color _previewColor = new(0.25f, 0.72f, 0.95f, 1f);

        private Transform _modelRoot;
        private MeshFilter _meshFilter;
        private Renderer _modelRenderer;
        private Camera _previewCamera;
        private RenderTexture _renderTexture;
        private Light _previewLight;

        public RenderTexture Texture => _renderTexture;

        private void Awake()
        {
            BuildPreviewRig();
            SetShape(PlayerProfile.CharacterShape);
        }

        private void OnDestroy()
        {
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                if (Application.isPlaying)
                {
                    Destroy(_renderTexture);
                }
                else
                {
                    DestroyImmediate(_renderTexture);
                }
            }
        }

        private void Update()
        {
            if (_modelRoot != null)
            {
                _modelRoot.Rotate(Vector3.up, _rotationSpeed * Time.deltaTime, UnityEngine.Space.Self);
            }
        }

        public void SetShape(PlayerCharacterShape shape)
        {
            if (_meshFilter == null)
            {
                return;
            }

            _meshFilter.sharedMesh = PlayerVisualUtility.GetMesh(shape);
            _modelRoot.localScale = PlayerVisualUtility.GetScale(shape);
        }

        public void SetPreviewColor(Color color)
        {
            _previewColor = color;
            if (_modelRenderer == null)
            {
                return;
            }

            PlayerVisualUtility.ApplyColor(_modelRenderer, color);
        }

        private void BuildPreviewRig()
        {
            transform.position = new Vector3(1000f, 1000f, 1000f);
            SetLayerRecursively(gameObject, PreviewLayer);

            var modelGo = new GameObject("PreviewModel");
            modelGo.transform.SetParent(transform, false);
            _modelRoot = modelGo.transform;

            _meshFilter = modelGo.AddComponent<MeshFilter>();
            _modelRenderer = modelGo.AddComponent<MeshRenderer>();
            _modelRenderer.sharedMaterial = PlayerVisualUtility.CreatePreviewMaterial(_previewColor);

            var cameraGo = new GameObject("PreviewCamera");
            cameraGo.transform.SetParent(transform, false);
            cameraGo.transform.localPosition = new Vector3(0f, 1.1f, -3.2f);
            cameraGo.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            _previewCamera = cameraGo.AddComponent<Camera>();
            _previewCamera.clearFlags = CameraClearFlags.SolidColor;
            _previewCamera.backgroundColor = new Color(0.02f, 0.06f, 0.12f, 1f);
            _previewCamera.cullingMask = 1 << PreviewLayer;
            _previewCamera.fieldOfView = 28f;
            _previewCamera.nearClipPlane = 0.1f;
            _previewCamera.farClipPlane = 20f;

            var lightGo = new GameObject("PreviewLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localRotation = Quaternion.Euler(42f, -28f, 0f);
            _previewLight = lightGo.AddComponent<Light>();
            _previewLight.type = LightType.Directional;
            _previewLight.intensity = 1.1f;
            _previewLight.cullingMask = 1 << PreviewLayer;

            _renderTexture = new RenderTexture(_textureSize, _textureSize, 16)
            {
                name = "MenuPilotPreviewRT"
            };
            _renderTexture.Create();
            _previewCamera.targetTexture = _renderTexture;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }
    }
}
