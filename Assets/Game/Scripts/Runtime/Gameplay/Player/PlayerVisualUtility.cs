using TPD.Space.Core;
using UnityEngine;

namespace TPD.Space.Gameplay.Player
{
    /// <summary>
    /// Shared mesh, scale, and material helpers for player visuals.
    /// </summary>
    public static class PlayerVisualUtility
    {
        private static Mesh s_cubeMesh;
        private static Mesh s_sphereMesh;

        public static Mesh GetMesh(PlayerCharacterShape shape)
        {
            return shape == PlayerCharacterShape.Sphere ? GetSphereMesh() : GetCubeMesh();
        }

        public static Vector3 GetScale(PlayerCharacterShape shape)
        {
            return shape == PlayerCharacterShape.Sphere
                ? Vector3.one
                : new Vector3(0.8f, 1.2f, 0.8f);
        }

        public static void ApplyCollider(CapsuleCollider capsule, PlayerCharacterShape shape)
        {
            if (capsule == null)
            {
                return;
            }

            if (shape == PlayerCharacterShape.Sphere)
            {
                capsule.height = 1f;
                capsule.radius = 0.5f;
                capsule.center = new Vector3(0f, 0.5f, 0f);
                return;
            }

            capsule.height = 1.2f;
            capsule.radius = 0.4f;
            capsule.center = new Vector3(0f, 0.6f, 0f);
        }

        public static void ApplyColor(Renderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        public static Material CreatePreviewMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", 0.55f);
            material.SetFloat("_Metallic", 0.15f);
            return material;
        }

        private static Mesh GetCubeMesh()
        {
            if (s_cubeMesh != null)
            {
                return s_cubeMesh;
            }

            s_cubeMesh = CreatePrimitiveMesh(PrimitiveType.Cube);
            return s_cubeMesh;
        }

        private static Mesh GetSphereMesh()
        {
            if (s_sphereMesh != null)
            {
                return s_sphereMesh;
            }

            s_sphereMesh = CreatePrimitiveMesh(PrimitiveType.Sphere);
            return s_sphereMesh;
        }

        private static Mesh CreatePrimitiveMesh(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying)
            {
                Object.Destroy(temp);
            }
            else
            {
                Object.DestroyImmediate(temp);
            }

            return mesh;
        }
    }
}
