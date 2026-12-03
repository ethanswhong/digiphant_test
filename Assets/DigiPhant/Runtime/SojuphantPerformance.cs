using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DigiPhant
{
    // Presentation-only effects. The travel root, camera tracking and gesture inputs stay untouched.
    internal sealed class SojuphantPerformance : IDisposable
    {
        public const float SipSeconds = 1.66f;
        public const float StumbleSeconds = 2.85f;
        readonly DigiPhantLocomotion locomotion;
        readonly Transform rig, head;
        readonly Transform[] trunk = Array.Empty<Transform>();
        readonly Transform trunkTip;
        readonly Quaternion[] sipBoneRotations;
        readonly Vector3[] sipBonePositions;
        Vector3 sipTipPosition, drinkTarget, sipDirection;
        readonly SkinnedMeshRenderer skin;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly Mesh baked = new Mesh();
        readonly Mesh starMesh;
        readonly Material blushMaterial, starMaterial;
        readonly Transform[] cheeks = new Transform[2], stars = new Transform[3];
        Vector3 rigPosition, cameraPosition;
        Quaternion rigRotation, headRotation, cameraRotation;
        bool finishActive, collapse, finalPoseApplied, sipping, stumbling;
        float finishAt, floor, blushAt = float.NegativeInfinity;
        internal float TrunkTipDistance(Vector3 position) => trunkTip ? Vector3.Distance(trunkTip.position, position) : float.PositiveInfinity;

        public SojuphantPerformance(DigiPhantLocomotion locomotion, DigiPhantController controller)
        {
            this.locomotion = locomotion;
            rig = locomotion.elephantAnimator.transform;
            foreach (var control in controller.controls)
            {
                if (control.bones == null || control.bones.Length == 0) continue;
                if (control.label == "Head turn") head = control.bones[0];
                if (control.label == "Trunk curl") trunk = Array.FindAll(control.bones, bone => bone);
            }
            if (trunk.Length != 0)
            {
                var last = trunk[trunk.Length - 1];
                trunkTip = last.childCount == 0 ? last : last.GetChild(0);
            }
            sipBoneRotations = new Quaternion[trunk.Length];
            sipBonePositions = new Vector3[trunk.Length];
            skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            blushMaterial = MakeMaterial(new Color(.72f, .43f, .49f));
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
            BeginFall(now, tipsy, false);
        }

        public void BeginStumble(float now)
        {
            BeginFall(now, true, true);
        }

        void BeginFall(float now, bool tipsy, bool temporary)
        {
            ResetPose();
            finishAt = now;
            finishActive = true;
            collapse = tipsy;
            stumbling = temporary;
            finalPoseApplied = false;
            CapturePose();
        }

        void CapturePose()
        {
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

        public void BeginSip(float now, Vector3 target)
        {
            ResetPose();
            CapturePose();
            sipping = true;
            finishAt = blushAt = now;
            drinkTarget = target;
            sipDirection = target - locomotion.travelRoot.position;
            sipDirection.y = 0;
            for (int i = 0; i < trunk.Length; i++)
            {
                sipBonePositions[i] = trunk[i].localPosition;
                sipBoneRotations[i] = trunk[i].localRotation;
            }
            if (trunkTip) sipTipPosition = trunkTip.localPosition;
        }

        public void Update(float now)
        {
            float sipAge = now - blushAt;
            float blush = Mathf.InverseLerp(.10f, .58f, sipAge) * (1 - Mathf.InverseLerp(.75f, 2.0f, sipAge)) * .53f;
            if (finishActive && collapse)
                blush = Mathf.Max(blush, Mathf.SmoothStep(0, stumbling ? .61f : .78f, Mathf.InverseLerp(.04f, .9f, now - finishAt))
                    * (stumbling ? 1 - Mathf.InverseLerp(1.70f, StumbleSeconds, now - finishAt) : 1));
            for (int i = 0; i < cheeks.Length; i++)
            {
                if (!cheeks[i]) continue;
                cheeks[i].gameObject.SetActive(blush > .035f);
                float size = Mathf.Lerp(.045f, .235f, blush);
                cheeks[i].localScale = new Vector3(size * 1.30f, size, .024f);
            }
            for (int i = 0; i < stars.Length; i++)
            {
                if (!stars[i]) continue;
                bool visible = finishActive && collapse && !stumbling && now - finishAt > .65f;
                stars[i].gameObject.SetActive(visible);
                if (!visible) continue;
                float angle = now * 3.5f + i * Mathf.PI * 2 / stars.Length;
                stars[i].position = head.position + Vector3.up * (.92f + Mathf.Sin(angle * 2) * .10f)
                    + new Vector3(Mathf.Cos(angle) * .67f, 0, Mathf.Sin(angle) * .49f);
                if (locomotion.followCamera)
                    stars[i].rotation = Quaternion.LookRotation(stars[i].position - locomotion.followCamera.transform.position);
                stars[i].localScale = Vector3.one * (.145f + .02f * Mathf.Sin(angle));
            }

            if (sipping)
            {
                AnimateSip(now - finishAt);
                return;
            }
            if (!finishActive || finalPoseApplied) return;
            float age = now - finishAt;
            if (stumbling && age >= StumbleSeconds) { ResetPose(); return; }
            float progress = Mathf.InverseLerp(.28f, 1.36f, age);
            if (stumbling) progress *= 1 - Mathf.InverseLerp(1.58f, StumbleSeconds, age);
            if (collapse)
            {
                float lean = Mathf.SmoothStep(0, 1, progress);
                float swayEnvelope = Mathf.InverseLerp(0, .15f, age) * (1 - Mathf.InverseLerp(.52f, 1.38f, age));
                float wobble = Mathf.Sin(age * 12) * swayEnvelope * 12;
                rig.localPosition = rigPosition + Vector3.right * (.34f * lean);
                rig.rotation = Quaternion.AngleAxis(68 * lean + wobble, locomotion.travelRoot.forward)
                    * (rig.parent ? rig.parent.rotation * rigRotation : rigRotation);
                GroundRig();
            }
            else if (head)
                head.localRotation = headRotation * Quaternion.AngleAxis(-12 * Mathf.Sin(progress * Mathf.PI), Vector3.right);

            if (locomotion.followCamera && !stumbling)
            {
                Quaternion ending = Quaternion.LookRotation(
                    locomotion.travelRoot.position + locomotion.travelRoot.up * 1.35f - cameraPosition);
                locomotion.followCamera.transform.rotation = Quaternion.Slerp(cameraRotation, ending, Mathf.SmoothStep(0, 1, progress) * .65f);
            }
            finalPoseApplied = !stumbling && progress >= 1;
        }

        void AnimateSip(float age)
        {
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .40f, age))
                * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.12f, SipSeconds, age)));
            if (sipDirection.sqrMagnitude > .01f)
            {
                float yaw = Vector3.SignedAngle(locomotion.travelRoot.forward, sipDirection, Vector3.up);
                rig.rotation = Quaternion.AngleAxis(yaw * reach, Vector3.up)
                    * (rig.parent ? rig.parent.rotation * rigRotation : rigRotation);
            }
            if (head) head.localRotation = headRotation * Quaternion.AngleAxis(11 * reach, Vector3.right);
            if (!trunkTip || trunk.Length == 0 || reach <= 0) return;
            for (int i = 0; i < trunk.Length; i++)
            {
                trunk[i].localRotation = sipBoneRotations[i];
                trunk[i].localPosition = sipBonePositions[i] * (i == 0 ? 1 : 1 + .25f * reach);
            }
            if (trunkTip != trunk[trunk.Length - 1]) trunkTip.localPosition = sipTipPosition * (1 + .25f * reach);
            Vector3 target = Vector3.Lerp(trunkTip.position, drinkTarget, reach);
            for (int pass = 0; pass < 8; pass++)
            for (int i = trunk.Length - 1; i >= 0; i--)
            {
                var joint = trunk[i];
                Vector3 current = trunkTip.position - joint.position;
                Vector3 desired = target - joint.position;
                if (current.sqrMagnitude < .00001f || desired.sqrMagnitude < .00001f) continue;
                var correction = Quaternion.FromToRotation(current, desired);
                joint.rotation = Quaternion.RotateTowards(joint.rotation, correction * joint.rotation, 28f);
                joint.localRotation = Quaternion.RotateTowards(sipBoneRotations[i], joint.localRotation, 65f);
            }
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
            if (!finishActive && !sipping) return;
            if (sipping)
            {
                for (int i = 0; i < trunk.Length; i++)
                {
                    trunk[i].localRotation = sipBoneRotations[i];
                    trunk[i].localPosition = sipBonePositions[i];
                }
                if (trunkTip && trunkTip != trunk[trunk.Length - 1]) trunkTip.localPosition = sipTipPosition;
            }
            rig.localPosition = rigPosition;
            rig.localRotation = rigRotation;
            if (head) head.localRotation = headRotation;
            if (locomotion.followCamera)
                locomotion.followCamera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            finishActive = sipping = stumbling = false;
        }

        public void ResetRun()
        {
            ResetPose();
            blushAt = float.NegativeInfinity;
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
