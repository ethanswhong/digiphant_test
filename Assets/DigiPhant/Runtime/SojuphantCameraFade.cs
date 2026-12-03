using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DigiPhant
{
    // Only decorative course renderers are candidates. Physics and the fixed camera offset are independent.
    [DefaultExecutionOrder(100)]
    public sealed class SojuphantCameraFade : MonoBehaviour
    {
        const float OccludedOpacity = .16f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        sealed class Scenery
        {
            public Renderer renderer;
            public Material[] original, transparent;
            public float opacity = 1;
        }

        readonly List<Scenery> scenery = new List<Scenery>();
        DigiPhantLocomotion locomotion;

        void OnEnable() => ScanScenery();

        internal void ScanScenery()
        {
            if (scenery.Count != 0) return;
            locomotion = GetComponent<DigiPhantLocomotion>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                bool course = root.name.StartsWith("Savannah Course [layout ", System.StringComparison.Ordinal);
                Transform sceneryRoot = course ? root.transform
                    : root.name == "Sojuphant Festival Art" ? root.transform.Find("Festival occlusion")
                    : root.transform.Find("Bottle houses");
                if (!sceneryRoot) continue;
                foreach (var renderer in sceneryRoot.GetComponentsInChildren<MeshRenderer>())
                {
                    if (course && (renderer.transform.parent == root.transform
                        || renderer.transform.parent.name.StartsWith("Direction ", System.StringComparison.Ordinal)))
                        continue;
                    var materials = renderer.sharedMaterials;
                    if (materials.Length == 0 || System.Array.Exists(materials, material => !material
                        || material.shader.name != "Universal Render Pipeline/Lit")) continue;
                    scenery.Add(new Scenery { renderer = renderer, original = materials });
                }
            }
        }

        void LateUpdate()
        {
            if (!locomotion || !locomotion.travelRoot || !locomotion.followCamera) return;
            UpdateFade(locomotion.followCamera.transform.position, locomotion.travelRoot, Time.deltaTime);
        }

        internal void UpdateFade(Vector3 eye, Transform body, float dt)
        {
            Vector3 torso = body.position + Vector3.up * 1.65f;
            Vector3 head = body.position + Vector3.up * 2.5f + body.forward * 1.15f;
            Vector3 rear = torso - body.forward * 1.15f;
            foreach (var item in scenery)
            {
                if (!item.renderer || !item.renderer.enabled) continue;
                Bounds bounds = item.renderer.bounds;
                bool obstructs = Between(bounds, eye, torso) || Between(bounds, eye, head) || Between(bounds, eye, rear);
                float desired = obstructs ? OccludedOpacity : 1;
                item.opacity = Mathf.MoveTowards(item.opacity, desired, dt * (obstructs ? 4f : 2.5f));
                if (item.opacity >= 1)
                {
                    if (item.transparent != null && item.renderer.sharedMaterial == item.transparent[0])
                        item.renderer.sharedMaterials = item.original;
                    continue;
                }
                if (item.transparent == null) item.transparent = System.Array.ConvertAll(item.original, MakeTransparent);
                if (item.renderer.sharedMaterial != item.transparent[0]) item.renderer.sharedMaterials = item.transparent;
                for (int i = 0; i < item.transparent.Length; i++)
                {
                    Color color = item.original[i].GetColor(BaseColor);
                    color.a *= item.opacity;
                    item.transparent[i].SetColor(BaseColor, color);
                }
            }
        }

        static bool Between(Bounds bounds, Vector3 eye, Vector3 target)
        {
            Vector3 delta = target - eye;
            return bounds.IntersectRay(new Ray(eye, delta.normalized), out float distance) && distance < delta.magnitude;
        }

        static Material MakeTransparent(Material original)
        {
            var material = new Material(original) { hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent };
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);
            return material;
        }

        void OnDisable()
        {
            foreach (var item in scenery)
            {
                if (item.transparent == null) continue;
                if (item.renderer) item.renderer.sharedMaterials = item.original;
                foreach (var material in item.transparent)
                    if (Application.isPlaying) Destroy(material);
                    else DestroyImmediate(material);
            }
            scenery.Clear();
        }
    }
}
