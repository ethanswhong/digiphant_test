using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DigiPhant
{
    // Presentation-only effects. The travel root, camera tracking and gesture inputs stay untouched.
    internal sealed class SojuphantPerformance : IDisposable
    {
        readonly DigiPhantLocomotion locomotion;
        readonly Transform rig, head;
        readonly SkinnedMeshRenderer skin;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly Mesh baked = new Mesh();
        readonly Mesh starMesh;
        readonly Material blushMaterial, starMaterial;
        readonly Transform[] cheeks = new Transform[2], stars = new Transform[3];
        readonly Vector3[] starsRest = new Vector3[3];
        Vector3 rigPosition, cameraPosition;
        Quaternion rigRotation, headRotation, cameraRotation;
        bool finishActive, collapse, finalPoseApplied;
        float finishAt, floor;

        public SojuphantPerformance(DigiPhantLocomotion locomotion, DigiPhantController controller)
        {
            this.locomotion = locomotion;
            rig = locomotion.elephantAnimator.transform;
            foreach (var control in controller.controls)
                if (control.label == "Head turn" && control.bones.Length != 0)
                {
                    head = control.bones[0];
                    break;
                }
            skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            blushMaterial = MakeMaterial(new Color(.83f, .23f, .29f));
            starMaterial = MakeMaterial(new Color(1, .75f, .24f));
            starMesh = MakeStar();
            if (!head) return;
            CreateCheeks();
            for (int i = 0; i < stars.Length; i++)
            {
                var star = new GameObject("Tipsiness star " + (i + 1));
                star.transform.SetParent(head, false);
                star.AddComponent<MeshFilter>().sharedMesh = starMesh;
                star.AddComponent<MeshRenderer>().sharedMaterial = starMaterial;
                starsRest[i] = new Vector3((i - 1) * .58f, .82f + (i % 2) * .17f, .20f);
                stars[i] = star.transform;
                star.SetActive(false);
            }
        }

        void CreateCheeks()
        {
            GameObject probe = null;
            MeshCollider meshCollider = null;
            if (skin)
            {
                skin.BakeMesh(baked);
                if (baked.vertexCount > 0)
                {
                    probe = new GameObject("Temporary cheek surface");
                    probe.transform.SetParent(skin.transform, false);
                    meshCollider = probe.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = baked;
                    Physics.SyncTransforms();
                }
            }

            Transform travel = locomotion.travelRoot;
            for (int i = 0; i < cheeks.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                Vector3 center = head.position + travel.forward * .48f - travel.up * .22f;
                Vector3 outward = travel.right * side;
                Vector3 point = center + outward * .54f;
                if (meshCollider && meshCollider.Raycast(new Ray(center + outward * 5, -outward), out RaycastHit hit, 5))
                {
                    outward = hit.normal;
                    point = hit.point + outward * .016f;
                }
                var blush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                blush.name = i == 0 ? "Left cheek blush" : "Right cheek blush";
                var collider = blush.GetComponent<Collider>();
                collider.enabled = false;
                Release(collider);
                blush.transform.SetParent(head, false);
                blush.transform.SetPositionAndRotation(point, Quaternion.LookRotation(outward, travel.up));
                blush.GetComponent<Renderer>().sharedMaterial = blushMaterial;
                cheeks[i] = blush.transform;
                blush.SetActive(false);
            }
            if (probe)
            {
                meshCollider.enabled = false;
                Release(probe);
            }
        }

        public void BeginFinish(float now, bool tipsy)
        {
            finishAt = now;
            finishActive = true;
            collapse = tipsy;
            finalPoseApplied = false;
            rigPosition = rig.localPosition;
            rigRotation = rig.localRotation;
            if (head) headRotation = head.localRotation;
            if (locomotion.followCamera)
            {
                cameraPosition = locomotion.followCamera.transform.position;
                cameraRotation = locomotion.followCamera.transform.rotation;
            }
            floor = locomotion.travelRoot.position.y + .024f;
        }

        public void Update(float now, float tipsiness)
        {
            for (int i = 0; i < cheeks.Length; i++)
            {
                if (!cheeks[i]) continue;
                cheeks[i].gameObject.SetActive(tipsiness > .01f);
                float size = Mathf.Lerp(.07f, .29f, tipsiness);
                cheeks[i].localScale = new Vector3(size * 1.35f, size, .035f);
            }
            for (int i = 0; i < stars.Length; i++)
            {
                if (!stars[i]) continue;
                bool visible = tipsiness >= .65f;
                stars[i].gameObject.SetActive(visible);
                if (!visible) continue;
                float bounce = Mathf.Sin(now * 3.3f + i * 2) * .13f;
                stars[i].localPosition = starsRest[i] + Vector3.up * bounce;
                if (locomotion.followCamera)
                    stars[i].rotation = Quaternion.LookRotation(stars[i].position - locomotion.followCamera.transform.position);
                stars[i].localScale = Vector3.one * Mathf.Lerp(.10f, .20f, tipsiness);
            }

            if (!finishActive || finalPoseApplied) return;
            float age = now - finishAt;
            float progress = Mathf.InverseLerp(.20f, 1.38f, age);
            if (collapse)
            {
                float lean = Mathf.SmoothStep(0, 1, progress);
                float wobble = Mathf.Sin(age * 14) * Mathf.Sin(progress * Mathf.PI) * 7;
                rig.localPosition = rigPosition + Vector3.right * (.34f * lean);
                rig.rotation = Quaternion.AngleAxis(68 * lean + wobble, locomotion.travelRoot.forward)
                    * (rig.parent ? rig.parent.rotation * rigRotation : rigRotation);
                GroundRig();
            }
            else if (head)
                head.localRotation = headRotation * Quaternion.AngleAxis(-12 * Mathf.Sin(progress * Mathf.PI), Vector3.right);

            if (locomotion.followCamera)
            {
                Quaternion ending = Quaternion.LookRotation(
                    locomotion.travelRoot.position + locomotion.travelRoot.up * 1.35f - cameraPosition);
                locomotion.followCamera.transform.rotation = Quaternion.Slerp(cameraRotation, ending, Mathf.SmoothStep(0, 1, progress) * .65f);
            }
            finalPoseApplied = progress >= 1;
        }

        void GroundRig()
        {
            if (!skin) return;
            skin.BakeMesh(baked);
            baked.GetVertices(vertices);
            float lowest = float.PositiveInfinity;
            foreach (var point in vertices) lowest = Mathf.Min(lowest, skin.transform.TransformPoint(point).y);
            if (!float.IsInfinity(lowest) && !float.IsNaN(lowest))
                rig.position += Vector3.up * (floor - lowest);
        }

        public void ResetPose()
        {
            if (!finishActive) return;
            rig.localPosition = rigPosition;
            rig.localRotation = rigRotation;
            if (head) head.localRotation = headRotation;
            if (locomotion.followCamera)
                locomotion.followCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            finishActive = false;
        }

        public void Dispose()
        {
            ResetPose();
            foreach (var part in cheeks) if (part) Release(part.gameObject);
            foreach (var star in stars) if (star) Release(star.gameObject);
            Release(blushMaterial);
            Release(starMaterial);
            Release(starMesh);
            Release(baked);
        }

        static void Release(Object asset)
        {
            if (!asset) return;
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }

        static Material MakeMaterial(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", color);
            return material;
        }

        static Mesh MakeStar()
        {
            var vertices = new Vector3[11];
            var indices = new int[60];
            for (int i = 0; i < 10; i++)
            {
                float angle = i * Mathf.PI / 5;
                float radius = i % 2 == 0 ? 1 : .46f;
                vertices[i + 1] = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0) * radius;
                int next = (i + 1) % 10 + 1;
                int offset = i * 6;
                indices[offset] = indices[offset + 3] = 0;
                indices[offset + 1] = indices[offset + 5] = i + 1;
                indices[offset + 2] = indices[offset + 4] = next;
            }
            var mesh = new Mesh { name = "Procedural five-point star", vertices = vertices, triangles = indices };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
