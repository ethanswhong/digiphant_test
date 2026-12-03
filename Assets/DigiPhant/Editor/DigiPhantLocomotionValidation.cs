using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using StudentStarter.Savannah;

namespace DigiPhant.Editor
{
    public static class DigiPhantLocomotionValidation
    {
        public static void RunAll() { DigiPhantSetup.Validate(); Run(); ValidateSavannahNavigation(); }

        public static void ValidateSavannahNavigation() => ValidateSavannahNavigation(DigiPhantSetup.ScenePath);

        internal static void ValidateSavannahNavigation(string scenePath)
        {
            var scene = EditorSceneManager.OpenScene(scenePath);
            var course = scene.GetRootGameObjects().SingleOrDefault(root => root.name == SavannahCourseGenerator.RootName);
            if (!course) return;

            try
            {
                var controller = UnityEngine.Object.FindAnyObjectByType<DigiPhantController>();
                var locomotion = controller.GetComponent<DigiPhantLocomotion>();
                var body = locomotion.elephantAnimator.GetComponent<CharacterController>();
                void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
                Check(body && body.enabled, "Savannah requires the enabled elephant capsule");
                Check(course.GetComponentsInChildren<Collider>().Length == 0, "Savannah scenery should be decorative");
                Check(locomotion.Initialise(), "Missing Savannah locomotion setup");
                controller.inputMode = InputMode.TestSliders;
                var roles = controller.enableSojuphant ? controller.SetupSojuphant() : null;
                if (roles) roles.Configure(SojuphantMode.Manual, SojuphantRole.Navigator);
                void Drive(float forward, float steering)
                {
                    if (roles) roles.SetManualNavigation(forward, steering);
                    else { locomotion.testForward = forward; locomotion.testSteering = steering; }
                }
                controller.CaptureRestPose();
                locomotion.inputSmoothing = 0;
                var travel = locomotion.travelRoot;
                Vector3 origin = travel.position;
                Quaternion startRotation = travel.rotation;
                Vector3 cameraOrigin = locomotion.followCamera.transform.position;
                float time = 0;
                void Step(float dt)
                {
                    time += dt;
                    controller.ApplyControls(time, dt);
                }

                var mesh = new Mesh();
                var visual = new Bounds(Vector3.zero, Vector3.zero);
                try
                {
                    foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        skin.BakeMesh(mesh);
                        foreach (Vector3 vertex in mesh.vertices)
                            visual.Encapsulate(travel.InverseTransformPoint(skin.transform.TransformPoint(vertex)));
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(mesh); }
                Debug.Log($"DIGIPHANT_SAVANNAH_FOOTPRINT | capsule diameter {2 * body.radius:F2} | rest mesh width {visual.size.x:F2}, height {visual.size.y:F2}, length {visual.size.z:F2}");

                Physics.SyncTransforms();
                var route = SavannahCourseGenerator.Route;
                float maxRadius = 0;
                for (int i = 1; i < route.Length; i++)
                {
                    Vector3 target = course.transform.TransformPoint(route[i]);
                    target.y = origin.y;
                    Vector3 delta = target - travel.position;
                    float angle = Vector3.SignedAngle(travel.forward, delta, Vector3.up);
                    Drive(0, Mathf.Sign(angle));
                    for (float remaining = Mathf.Abs(angle); remaining > .001f;)
                    {
                        float step = Mathf.Min(remaining, locomotion.turnDegreesPerSecond * .1f);
                        Step(step / locomotion.turnDegreesPerSecond);
                        remaining -= step;
                    }
                    Drive(locomotion.runThreshold, 0);
                    for (float remaining = delta.magnitude; remaining > .002f;)
                    {
                        float step = Mathf.Min(remaining, locomotion.walkSpeed * .1f);
                        Step(step / locomotion.walkSpeed);
                        Check(locomotion.MovementBlockReason == null, $"Leg {i} blocked by {locomotion.MovementBlockReason}");
                        remaining -= step;
                    }
                    Drive(0, 0);
                    Check(Vector3.Distance(travel.position, target) < .03f, $"Missed route waypoint {i}");
                    Check(Vector3.Distance(locomotion.followCamera.transform.position - cameraOrigin, travel.position - origin) < .001f,
                        $"Camera lost its offset on leg {i}");
                    maxRadius = Mathf.Max(maxRadius, Vector3.Distance(travel.position, origin));
                }

                Drive(locomotion.runThreshold, 0);
                for (int i = 0; i < 30; i++) Step(.1f);
                Check(locomotion.MovementBlockReason == null, "Could not clear the finish arch");
                locomotion.ResetPosition();
                Drive(0, 0);
                Check(Vector3.Distance(travel.position, origin) < .001f
                    && Quaternion.Angle(travel.rotation, startRotation) < .01f
                    && Vector3.Distance(locomotion.followCamera.transform.position, cameraOrigin) < .001f,
                    "Reset from the finish failed");

                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetPositionAndRotation(origin + travel.forward * 5 + Vector3.up * 2, travel.rotation);
                wall.transform.localScale = new Vector3(8, 4, .5f);
                Physics.SyncTransforms();
                Drive(1, 0);
                for (int i = 0; i < 30; i++) Step(.1f);
                float distance = Vector3.Dot(travel.position - origin, travel.forward);
                Check(distance > .5f && distance < 4 && locomotion.MovementBlockReason == "Obstacle collision",
                    $"Capsule did not stop at the wall or report it (distance {distance:F2})");
                Vector3 wallDirection = travel.forward;
                if (roles && controller.simplifiedTeamControls)
                {
                    // Face away to retreat under the forward-only team controls.
                    travel.Rotate(Vector3.up, 180f, Space.World);
                    Drive(1, 0);
                }
                else Drive(-1, 0);
                for (int i = 0; i < 10; i++) Step(.1f);
                Check(Vector3.Dot(travel.position - origin, wallDirection) < distance - .8f
                    && locomotion.MovementBlockReason == null, "Could not retreat from the wall");
                Debug.Log($"DIGIPHANT_SAVANNAH_NAVIGATION_OK | {(roles ? "Sojuphant Manual" : "legacy sliders")} | {route.Length - 1} legs plus finish runout | maximum waypoint radius {maxRadius:F2} | camera, reset, wall stop and retreat");
            }
            finally { EditorSceneManager.OpenScene(scenePath); }
        }
        public static void Run()
        {
            EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
            var c = UnityEngine.Object.FindAnyObjectByType<DigiPhantController>();
            var loco = c.GetComponent<DigiPhantLocomotion>();
            void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
            void Step(int count, float start = 0) { for (int i = 0; i < count; i++) c.ApplyControls(start + i / 60f, 1 / 60f); }
            Check(loco && loco.Initialise(), "Missing locomotion setup");
            c.inputMode = InputMode.TestSliders;
            c.CaptureRestPose();
            loco.inputSmoothing = 0;
            loco.animationBlendSeconds = .01f;
            Vector3 origin = loco.travelRoot.position;
            Quaternion initialRotation = loco.travelRoot.rotation;
            Vector3 cameraOrigin = loco.followCamera.transform.position;
            Vector3 modelLocalPosition = loco.elephantAnimator.transform.localPosition;
            var leg = c.controls[0].bones[0];
            loco.testForward = .4f;
            Step(15);
            Quaternion firstLeg = leg.localRotation;
            Step(30, .25f);
            Check(Quaternion.Angle(firstLeg, leg.localRotation) > 3, "Walk clip did not animate the leg");
            Step(15, .75f);
            float walkDistance = Vector3.Distance(origin, loco.travelRoot.position);
            Check(walkDistance > .9f && walkDistance < 1.3f && loco.CurrentAction == "Walk", "Walk world speed incorrect");
            Check(Vector3.Distance(loco.elephantAnimator.transform.localPosition, modelLocalPosition) < .01f, "Clip moved the model outside the travel parent");
            Check(Vector3.Distance(loco.followCamera.transform.position - cameraOrigin, loco.travelRoot.position - origin) < .001f, "Follow camera lost offset");
            loco.ResetPosition();
            loco.testForward = 1;
            Step(60);
            Check(Vector3.Distance(origin, loco.travelRoot.position) > walkDistance * 2 && loco.CurrentAction == "Run", "Run failed");
            loco.ResetPosition();
            loco.testForward = -.5f;
            Step(60);
            Check(Vector3.Dot(loco.travelRoot.position - origin, initialRotation * Vector3.forward) < -.5f && loco.CurrentAction == "Backward",
                $"Backward failed at {loco.travelRoot.position - origin} ({loco.CurrentAction}, {loco.MovementBlockReason})");
            loco.ResetPosition();
            loco.testSteering = .75f;
            Step(60);
            Check(Vector3.Distance(origin, loco.travelRoot.position) < .001f, "Stationary turn translated the elephant");
            Check(Quaternion.Angle(initialRotation, loco.travelRoot.rotation) > 40 && loco.CurrentAction == "Turn right", "Turn right failed");
            loco.testSteering = -.75f;
            Step(60);
            Check(Quaternion.Angle(initialRotation, loco.travelRoot.rotation) < .1f && loco.CurrentAction == "Turn left", "Turn left failed");
            loco.ResetPosition();
            loco.testForward = .4f;
            loco.testSteering = -.5f;
            Step(60);
            Check(loco.CurrentAction == "Walk left" && Vector3.Distance(origin, loco.travelRoot.position) > .5f, "Walking and steering failed");

            var head = c.controls.Single(x => x.label == "Head turn");
            var trunk = c.controls.Single(x => x.label == "Trunk curl");
            head.smoothing = trunk.smoothing = 0;
            c.ApplyControls(10, 0);
            var baseHead = head.bones[0].localRotation;
            var baseTrunk = trunk.bones[0].localRotation;
            head.testValue = trunk.testValue = 1;
            c.ApplyControls(10, 0);
            var expectedHead = baseHead * Quaternion.AngleAxis(head.degrees, head.localAxis.normalized);
            var expectedTrunk = baseTrunk * Quaternion.AngleAxis(trunk.degrees, trunk.localAxis.normalized);
            Check(Quaternion.Angle(expectedHead, head.bones[0].localRotation) < .1f, "Head gesture overwrote or lost animation pose");
            Check(Quaternion.Angle(expectedTrunk, trunk.bones[0].localRotation) < .1f, "Trunk gesture lost during locomotion");
            for (int i = 0; i < 100; i++) c.ApplyControls(10, 0);
            Check(Quaternion.Angle(expectedHead, head.bones[0].localRotation) < .1f, "Gesture offsets accumulated");
            head.locomotionWeight = 0;
            c.ApplyControls(10, 0);
            Check(Quaternion.Angle(baseHead, head.bones[0].localRotation) < .1f, "Zero overlay weight failed");
            loco.ResetPosition();
            loco.stageRadius = .2f;
            loco.testForward = 1;
            Step(120);
            Check(Vector3.Distance(origin, loco.travelRoot.position) <= .201f
                && loco.MovementBlockReason == "Travel boundary", "Stage limit or diagnostics failed");
            loco.ResetPosition();
            loco.stageRadius = 15;

            c.SetPerformerCount(2);
            c.inputMode = InputMode.Camera; // No receiver needed for deterministic packet tests.
            loco.forward.sources = new[] { new MovementSource { performer = 1, movement = Movement.LeftHandHeight },
                new MovementSource { performer = 2, movement = Movement.LeftHandHeight } };
            loco.forward.deadZone = loco.steering.deadZone = 0;
            PoseFrame Frame(float first, float second) => new PoseFrame { version = 1, performerCount = 2,
                people = new[] { new PerformerFrame { slot = 1, values = new[] { first, 0f, 0f, 0f, 0f, 0f }, confidence = Enumerable.Repeat(1f, 6).ToArray() },
                    new PerformerFrame { slot = 2, values = new[] { second, 0f, 0f, 0f, 0f, 0f }, confidence = Enumerable.Repeat(1f, 6).ToArray() } } };
            var emptyDriver = new MovementDriver();
            Check(emptyDriver.TryRead(c, 100, out float emptyValue) && emptyValue == 0, "Empty mapping must leave a channel neutral");
            c.AcceptPacket(JsonUtility.ToJson(Frame(0, 0)), 100);
            Check(c.CalibrateAt(100), "Compound mapping calibration failed");
            c.AcceptPacket(JsonUtility.ToJson(Frame(.2f, .8f)), 100);
            c.ApplyControls(100, 1 / 60f);
            Check(Mathf.Abs(loco.CurrentSpeed - .5f / loco.runThreshold * loco.walkSpeed) < .01f, "Average of two performers is incorrect");
            loco.forward.combination = SignalCombination.Sum;
            c.ApplyControls(100, 1 / 60f);
            Check(Mathf.Abs(loco.CurrentSpeed - loco.runSpeed) < .01f, "Sum of two performers is incorrect");
            var missing = Frame(.2f, 0);
            missing.people = missing.people.Take(1).ToArray();
            c.AcceptPacket(JsonUtility.ToJson(missing), 100.1f);
            Vector3 beforeLoss = loco.travelRoot.position;
            c.ApplyControls(100.1f, 1 / 60f);
            Check(loco.CurrentSpeed == 0 && Vector3.Distance(beforeLoss, loco.travelRoot.position) < .001f, "Tracking loss did not stop travel immediately");
            c.ApplyControls(102, 1 / 60f);
            Check(loco.CurrentSpeed == 0, "Stale tracking restarted travel");
            c.AcceptPacket(JsonUtility.ToJson(Frame(0, 0)), 103);
            Check(c.CalibrateAt(103), "Recalibration setup failed");
            c.inputMode = InputMode.TestSliders;
            c.SendMessage("OnEnable");
            Check(!c.IsCalibrated && loco.CurrentSpeed == 0, "Re-entering Play retained stale movement/calibration");
            loco.ResetPosition();
            Check(Vector3.Distance(origin, loco.travelRoot.position) < .001f && !c.IsCalibrated, "Reset position/calibration failed");
            loco.enableLocomotion = false;
            c.ApplyControls(103, 1 / 60f);
            Check(!loco.AnimationActive && !loco.elephantAnimator.enabled, "Locomotion shutdown failed");
            EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
            Debug.Log("DIGIPHANT_LOCOMOTION_VALIDATION_OK: gaits, world travel, turns, additive gestures, no accumulation, compound signals, tracking loss, limits, reset");
        }
    }
}
