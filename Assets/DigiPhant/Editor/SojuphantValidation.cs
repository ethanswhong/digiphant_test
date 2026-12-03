using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DigiPhant.Editor
{
    public static class SojuphantValidation
    {
        [MenuItem("DigiPhant/Validate Sojuphant")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save your scene and exit Play mode before validation.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
            var controller = UnityEngine.Object.FindAnyObjectByType<DigiPhantController>();
            try
            {
                void Check(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
                Check(controller.simplifiedTeamControls, "Reference scene should start with split team controls");
                controller.simplifiedTeamControls = false; // Keep coverage of the existing compatibility mode.
                var loco = controller.GetComponent<DigiPhantLocomotion>();
                var roles = controller.SetupSojuphant();
                controller.CaptureRestPose();
                loco.inputSmoothing = 0;
                int drinks = 0;
                roles.DrinkRequested += () => drinks++;

                void Step(float now) => controller.ApplyControls(now, .1f);
                void Packet(float now, float distance, bool includeAll = true, int onlySlot = 1)
                {
                    int count = controller.performerCount;
                    var people = Enumerable.Range(includeAll ? 1 : onlySlot, includeAll ? count : 1).Select(slot => new PerformerFrame
                    {
                        slot = slot,
                        values = new float[6],
                        confidence = Enumerable.Repeat(1f, 6).ToArray(),
                        mouth = new[] { distance, 1f }
                    }).ToArray();
                    Check(controller.AcceptPacket(JsonUtility.ToJson(new PoseFrame
                    { version = 1, performerCount = count, people = people }), now), "Pose packet rejected");
                }
                void Pose(float now, float left, float right, float lean)
                {
                    var person = new PerformerFrame { slot = 1, values = new[] { left, right, 0, 0, lean, 0 },
                        confidence = Enumerable.Repeat(1f, 6).ToArray() };
                    Check(controller.AcceptPacket(JsonUtility.ToJson(new PoseFrame
                    { version = 1, performerCount = 1, people = new[] { person } }), now), "Legacy-length pose rejected");
                }

                roles.Configure(SojuphantMode.Manual, SojuphantRole.Navigator);
                Check(controller.VisionDebugEnabled, "Vision debug should be on when opening the scene");
                controller.ToggleVisionDebug();
                Check(!controller.VisionDebugEnabled, "The debug toggle did not turn off the cards");
                Vector3 origin = roles.NavigationPosition;
                roles.SetManualNavigation(.5f, .3f);
                roles.SetManualTrunk(true, -1);
                roles.RequestManualDrink();
                Step(1);
                Check(drinks == 1 && roles.TrunkLowered && Vector3.Distance(roles.NavigationPosition, origin) > .1f,
                    "Manual roles did not act independently");
                roles.StopNavigation();
                Vector3 stationary = roles.NavigationPosition;
                for (int i = 0; i < 8; i++) Step(1.1f + i * .1f);
                Check(roles.NavigationPosition == stationary, "Manual stop drifted");
                var trunk = controller.controls.Single(control => control.label == "Trunk curl");
                var tip = loco.elephantAnimator.GetComponentsInChildren<Transform>().Single(bone => bone.name == "elephant_Trunk7-nub_bone");
                loco.enableLocomotion = false;
                roles.SetManualTrunk(true, -1);
                for (int i = 0; i < 10; i++) Step(2.1f + i * .1f);
                Vector3 low = loco.travelRoot.InverseTransformPoint(tip.position);
                roles.SetManualTrunk(true, 1);
                for (int i = 0; i < 10; i++) Step(3.1f + i * .1f);
                Vector3 high = loco.travelRoot.InverseTransformPoint(tip.position);
                Debug.Log($"SOJUPHANT_TRUNK_RANGE | low {low:F2} high {high:F2} | {trunk.bones.Length} joints");
                Check(high.y > low.y + .05f, "Positive trunk control does not raise the tip");
                loco.enableLocomotion = true;

                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Navigator);
                Check(!controller.VisionDebugEnabled, "Changing input modes should preserve the chosen debug state");
                controller.ToggleVisionDebug();
                Check(controller.VisionDebugEnabled, "The debug toggle did not restore the cards");
                Check(!controller.IsRecordingPoseReady, "Uncalibrated navigator was marked ready to record");
                Pose(5, 0, 0, 0);
                Check(controller.CalibrateAt(5), "Solo navigation calibration failed");
                Pose(5.1f, .6f, 1, .3f);
                Step(5.1f);
                Check(roles.Forward > .5f && roles.Steering > .5f && !roles.TrunkActive, "Solo navigator routing failed");
                Step(6);
                Check(loco.CurrentSpeed == 0, "Camera loss did not stop navigation");

                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Trunk);
                Pose(7, 0, 0, 0);
                Check(controller.CalibrateAt(7), "Solo trunk calibration failed");
                Pose(7.1f, 1, -.65f, 1);
                Step(7.1f);
                Check(!roles.TrunkActive, "Camera trunk activated without a gate");
                roles.SetTrunkActivationOverride(true);
                Step(7.2f);
                Check(roles.TrunkTarget < -.9f && roles.Forward == 0, "Solo trunk routing failed");
                Step(8);
                Check(!roles.TrunkActive, "Trunk remained active after tracking loss");

                roles.Configure(SojuphantMode.Hybrid, SojuphantRole.Drinker);
                Check(controller.IsRecordingPoseReady, "Calibration-free drink mode was blocked from recording");
                roles.SetManualNavigation(.4f, 0);
                roles.SetManualTrunk(true, -.8f);
                roles.RequestManualDrink();
                Packet(9, .25f);
                Step(9);
                Step(9.2f);
                Check(drinks == 1, "An unarmed gesture or a manual input in the camera role fired");
                Packet(9.3f, .8f); Step(9.3f);
                Packet(9.4f, .25f); Step(9.4f);
                Step(9.6f);
                Check(drinks == 1, "One stale camera sample completed a gesture");
                Packet(9.62f, .25f); Step(9.62f);
                Check(drinks == 2 && roles.Forward == .4f && roles.TrunkTarget == -.8f, "Hybrid routing or drink hold failed");
                Packet(9.7f, .8f); Step(9.7f);
                Packet(9.8f, .25f); Step(9.8f);
                Packet(10.01f, .25f); Step(10.01f);
                Check(drinks == 2, "Drink cooldown failed");
                Packet(12, .25f); Step(12);
                Check(drinks == 2, "Held gesture fired twice");
                Step(12.4f);
                Packet(12.5f, .2f); Step(12.5f);
                Packet(12.72f, .2f); Step(12.72f);
                Check(drinks == 2, "Tracking reacquisition fired without a rearm");

                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Drinker);
                Packet(13, .8f); Step(13);
                Packet(13.1f, .3f); Step(13.1f);
                Packet(13.32f, .3f); Step(13.32f);
                Check(drinks == 3 && roles.Forward == 0 && !roles.TrunkActive, "Solo drinking affected another role");

                roles.Configure(SojuphantMode.ThreePlayer, SojuphantRole.Drinker);
                Packet(7, .8f, false);
                controller.UpdateGroupCalibration(7);
                Check(!controller.CalibrationPending, "Incomplete group started calibration");
                Packet(7.1f, .8f, false, 2);
                controller.UpdateGroupCalibration(7.1f);
                Packet(7.35f, .8f, false);
                controller.UpdateGroupCalibration(7.35f);
                Check(controller.CalibrationPending, "Interleaved movement roles did not start calibration automatically");
                Packet(8, .8f, false);
                controller.UpdateGroupCalibration(8);
                Check(controller.CalibrationPending && !controller.IsCalibrated, "Group dropout cancelled calibration early");
                Packet(8.3f, .8f);
                Packet(9, .8f);
                Packet(9.4f, .8f);
                controller.UpdateGroupCalibration(15);
                Check(controller.IsCalibrated, "Group did not save valid samples without a fresh frame at the deadline");
                Packet(15.01f, .8f);
                Step(15.01f);
                var trio = Enumerable.Range(1, 3).Select(slot => new PerformerFrame
                {
                    slot = slot,
                    values = new[] { slot == 1 ? .8f : 0, slot == 2 ? .65f : 0, 0, 0, slot == 1 ? -.4f : 0, 0 },
                    confidence = Enumerable.Repeat(1f, 6).ToArray(),
                    mouth = new[] { slot == 3 ? .25f : .8f, 1 }
                }).ToArray();
                roles.SetTrunkActivationOverride(true);
                foreach (float now in new[] { 15.1f, 15.32f })
                {
                    Check(controller.AcceptPacket(JsonUtility.ToJson(new PoseFrame
                    { version = 1, performerCount = 3, people = trio }), now), "Three-role packet rejected");
                    Step(now);
                }
                Check(drinks == 4 && roles.Forward > .9f && roles.Steering < -.9f && roles.TrunkTarget > .9f,
                    "Three performers did not independently drive their assigned roles");
                Packet(16, .8f, false); Step(16);
                Check(!roles.TrunkActive && drinks == 4, "Missing performer generated an input");
                roles.Configure(SojuphantMode.Legacy, SojuphantRole.Navigator);
                Check(!roles.Active && controller.performerCount == 3 && controller.inputMode == InputMode.TestSliders,
                    "Legacy controls were not restored");

                SojuphantHand Hand(int side, float index, float thumb = .1f, float middle = .4f,
                    float height = -.35f, float distance = .9f) => new SojuphantHand
                    { side = side, metrics = new[] { thumb, index, middle, .28f, .3f, height, distance } };
                SojuphantNoseHold[] holds = null;
                float faceHeight = .65f, noseWristHeight = .60f, faceConfidence = 1;
                float leftWrist = 0, rightWrist = 0, leftConfidence = 1;
                float? leftShoulderConfidence = null;
                float headConfidence = 1;
                float[] wristImageY = null;
                SojuphantNoseHold Nose(float distance) => new SojuphantNoseHold { distance = distance, confidence = 1 };
                void HandPose(float now, float roll, params SojuphantHand[] hands)
                {
                    var person = new PerformerFrame { slot = 1, values = new[] { leftWrist, rightWrist, 0, 0, 0, 0 },
                        confidence = new[] { leftConfidence, 1, 1, 1, 1, 1 }, headRoll = new[] { roll, headConfidence },
                        trunkHeights = new[] { faceHeight, faceConfidence, .3f, faceHeight, faceConfidence, .25f,
                            faceHeight, 0, .28f, noseWristHeight, leftShoulderConfidence ?? leftConfidence, .3f, noseWristHeight, 1, .3f },
                        wristImageY = wristImageY,
                        hands = hands, noseHolds = holds };
                    Check(controller.AcceptPacket(JsonUtility.ToJson(new PoseFrame { version = 1, handProtocol = 1,
                        performerCount = 1, people = new[] { person } }), now), "Hand packet rejected");
                }
                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Navigator);
                controller.gestures.experimentalFingerTravel = true;
                Check(controller.AcceptPacket(JsonUtility.ToJson(new PoseFrame { version = 1, handProtocol = 1,
                    performerCount = 1, people = Array.Empty<PerformerFrame>(), detectedPeople = 1,
                    poseCandidateConfidence = new[] { .44f, -1, -1, -1 }, poseCandidateCutoff = .5f }), 19.98f),
                    "Bridge body confidence diagnostic packet was rejected");
                var bridgeGate = controller.CurrentVisionGate(SojuphantRole.Navigator, 19.98f);
                Check(!bridgeGate.Pass && bridgeGate.Label == "Bridge body confidence" && bridgeGate.Value == .44f.ToString("F2"),
                    "Vision numbers did not report the pre-assignment body gate");
                headConfidence = .41f;
                HandPose(19.99f, 2, Hand(1, .3f));
                var headGate = roles.RoleVisionGate(SojuphantRole.Navigator, 19.99f);
                Check(!headGate.Pass && headGate.Label == "Head roll confidence" && headGate.Value == .41f.ToString("F2")
                    && roles.CalibrationIssue(19.99f) != null, "Vision numbers did not identify the failing head calibration gate");
                headConfidence = 1;
                HandPose(20, 2, Hand(1, .3f));
                Check(controller.CalibrateAt(20), "Head roll neutral pose failed");
                Step(20);
                HandPose(20.1f, -15, Hand(1, .78f)); Step(20.1f);
                Check(roles.Forward > .25f && roles.Forward < .8f && roles.Steering < 0,
                    "Partial forward or anatomical left steering failed");
                HandPose(20.2f, 20, Hand(2, 1), Hand(1, 1)); Step(20.2f);
                Check(roles.Forward == 1 && roles.Steering > 0 && roles.ActiveNavigatorHand == 1,
                    "Full speed, right turn, or stable hand selection failed");
                HandPose(20.3f, 2, Hand(1, 1, 1)); Step(20.3f);
                Check(roles.Forward == 0 && loco.CurrentSpeed == 0, "Ambiguous hand did not stop");
                HandPose(20.4f, -15); Step(20.4f);
                Check(roles.Forward == 0 && roles.Steering < 0, "Hand loss should stop travel but allow pivot");
                HandPose(20.8f, 2, Hand(2, 1)); Step(20.8f);
                HandPose(20.9f, 2, Hand(2, 1)); Step(20.9f);
                Check(roles.Forward == 0, "Hand switch resumed travel without neutral");
                HandPose(21, 2, Hand(2, .3f)); Step(21);
                HandPose(21.1f, 2, Hand(2, .3f, 1)); Step(21.1f);
                Check(roles.ActiveNavigatorHand == 2 && roles.Forward < -.9f, "Right hand reverse failed");
                controller.gestures.experimentalFingerTravel = false;
                leftWrist = .2f;
                HandPose(21.2f, 2);
                Check(controller.CalibrateAt(21.2f), "Wrist neutral failed without Hand Landmarker results");
                leftWrist = .6f; rightWrist = .9f;
                HandPose(21.3f, -15); Step(21.3f);
                Check(roles.Forward > .4f && roles.Forward < .9f && roles.Steering < 0 && roles.ActiveNavigatorHand == 1,
                    "Wrist travel changed the steering or switched to the other wrist");
                var lift = roles.RoleVisionMotion(SojuphantRole.Navigator, 21.3f);
                Check(lift.Label == "Left wrist Δ" && lift.Value.HasValue && Mathf.Abs(lift.Value.Value - .4f) < .001f,
                    "The Navigator card did not show the active wrist's displacement from neutral");
                leftWrist = -.3f;
                HandPose(21.4f, 2); Step(21.4f);
                Check(roles.Forward < -.7f, "Lower wrist did not reverse");
                leftShoulderConfidence = 1;
                noseWristHeight = .95f;
                leftConfidence = 0;
                HandPose(21.405f, 2); Step(21.405f);
                Check(roles.Forward > .35f && roles.ActiveNavigatorHand == 1,
                    "The same-wrist shoulder fallback did not use its own neutral");
                leftShoulderConfidence = null;
                HandPose(21.41f, -15); Step(21.41f);
                Check(roles.Forward > .35f && roles.Steering < 0, "A brief Solo wrist gap should bridge the last good travel command");
                leftConfidence = 1;
                leftWrist = .6f;
                HandPose(21.43f, 2); Step(21.43f);
                Check(roles.Forward > .4f, "Brief Solo wrist loss latched the neutral gate");
                leftShoulderConfidence = 0;
                wristImageY = new[] { -.12f, .3f };
                float preceding = roles.Forward;
                leftWrist = 1.2f;
                HandPose(21.44f, 2); Step(21.44f);
                Check(roles.Forward <= preceding + .001f, "An off-screen pose wrist changed the last reliable command");
                var wristGate = roles.RoleVisionGate(SojuphantRole.Navigator, 21.44f);
                Check(!wristGate.Pass && wristGate.Label == "Left wrist screen Y" && wristGate.Limit == "0–100%",
                    "Live vision numbers masked an off-screen control wrist with the other wrist");
                HandPose(21.64f, 2); Step(21.64f);
                Check(roles.Forward > 0 && roles.Forward < preceding, "The missing wrist command did not decay");
                HandPose(21.84f, 2); Step(21.84f);
                Check(roles.Forward == 0 && loco.CurrentSpeed == 0, "The wrist bridge ran past its deadline");
                wristImageY = new[] { .3f, .3f };
                leftWrist = .6f;
                HandPose(21.85f, 2); Step(21.85f);
                Check(roles.Forward == 0, "Lost wrist resumed outside neutral");
                var rearm = roles.RoleVisionMotion(SojuphantRole.Navigator, 21.85f);
                Check(rearm.Value > .30f && rearm.Status == "Return the same wrist to neutral",
                    "The Navigator card hid a high wrist measurement or the travel rearm stop reason");
                leftWrist = .2f;
                HandPose(21.86f, 2); Step(21.86f);
                loco.inputSmoothing = 6;
                leftWrist = .355f;
                for (int i = 0; i < 7; i++)
                {
                    float now = 21.86f + i / 60f;
                    HandPose(now, 2);
                    controller.ApplyControls(now, 1f / 60f);
                }
                Check(loco.CurrentSpeed > .1f, "A held low wrist command never overcame smoothing");
                loco.inputSmoothing = 0;
                HandPose(21.98f, 2);
                Check(controller.CalibrateAt(21.98f) && roles.ActiveNavigatorHand == 2, "Could not choose the right wrist by recalibrating");
                leftShoulderConfidence = null;
                wristImageY = null;
                noseWristHeight = .60f;
                Check(roles.RecenterNavigatorWrist(1, 21.98f) && roles.ActiveNavigatorHand == 1 && roles.Forward == 0,
                    "Navigator-only wrist recenter did not take effect");
                leftWrist = .68f;
                HandPose(21.99f, -15); Step(21.99f);
                Check(roles.Forward > 0 && roles.Steering < 0, "Wrist recenter changed head-roll steering");

                roles.Configure(SojuphantMode.Hybrid, SojuphantRole.Trunk);
                roles.SetManualNavigation(.3f, 0);
                holds = new[] { Nose(.76f), Nose(1) };
                HandPose(21.995f, 0);
                var noseGate = roles.RoleVisionGate(SojuphantRole.Trunk, 21.995f);
                Check(!noseGate.Pass && noseGate.Label == "Hand-to-nose distance" && noseGate.Value == .76f.ToString("F2")
                    && roles.CalibrationIssue(21.995f) != null, "Vision numbers did not report the actual nose distance gate");
                holds = new[] { Nose(.25f), Nose(1) };
                HandPose(22, 0);
                Check(controller.CalibrateAt(22), "Trunk displacement neutral failed");
                Step(22);
                Check(roles.TrunkActive && roles.TrunkTarget == 0, "Trunk moved at calibrated neutral");
                faceHeight = .655f;
                HandPose(22.05f, 0); Step(22.05f);
                Check(roles.TrunkTarget == 0, "Trunk dead zone did not filter a small jitter");
                faceHeight = .686f;
                noseWristHeight = .636f;
                HandPose(22.1f, 0); Step(22.1f);
                Check(roles.ActiveTrunkHand == 1 && roles.TrunkTarget > .6f && roles.Forward == .3f,
                    "Small upward displacement was not amplified in Hybrid");
                var headMotion = roles.RoleVisionMotion(SojuphantRole.Trunk, 22.1f);
                Check(headMotion.Label == "Head up / down Δ" && headMotion.Value.HasValue
                    && Mathf.Abs(headMotion.Value.Value - .036f) < .001f,
                    "The Trunk card did not show the calibrated displacement used by control");
                faceConfidence = 0;
                noseWristHeight = .65f;
                HandPose(22.15f, 0); Step(22.15f);
                Check(roles.TrunkActive && roles.TrunkTarget > .95f, "Calibrated wrist did not take over during face occlusion");
                holds = null;
                HandPose(22.2f, 0); Step(22.2f);
                Check(roles.TrunkActive, "Brief occlusion dropped the trunk");
                Step(22.57f);
                Check(!roles.TrunkActive && roles.TrunkTarget == 0 && roles.TrunkPosition > 0, "Trunk did not ease to neutral");
                holds = new[] { Nose(1), Nose(.25f) };
                faceConfidence = 1;
                faceHeight = .60f;
                HandPose(22.6f, 30); Step(22.6f);
                Check(roles.ActiveTrunkHand == 2 && roles.TrunkTarget < -.5f, "Right nose hold did not use small downward face displacement");
                faceHeight = .65f;
                HandPose(22.7f, 30); Step(22.7f);
                Check(roles.TrunkActive && roles.TrunkTarget == 0, "Neutral face height did not recenter the trunk");
                holds[1] = Nose(1);
                HandPose(22.8f, 0); Step(22.8f);
                Check(!roles.TrunkActive, "Nose release did not deactivate the trunk");
                holds = null;

                int beforeGrip = drinks;
                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Drinker);
                HandPose(24, 0, Hand(2, .6f)); Step(24);
                HandPose(24.1f, 0, Hand(2, .6f, distance: .25f)); Step(24.1f);
                var mouthMotion = roles.RoleVisionMotion(SojuphantRole.Drinker, 24.1f);
                Check(mouthMotion.Value == .25f && mouthMotion.Status.StartsWith("Hold"),
                    "The Drinker card did not show the observed mouth distance and hold timer");
                HandPose(24.3f, 0, Hand(2, .6f, distance: .25f)); Step(24.3f);
                HandPose(24.5f, 0, Hand(2, .6f, distance: .25f)); Step(24.5f);
                Check(drinks == beforeGrip + 1, "Same-hand grip did not emit exactly one drink");
                HandPose(26, 0, Hand(2, .6f)); Step(26);
                HandPose(26.1f, 0, Hand(2, .6f), Hand(1, .95f, distance: .24f)); Step(26.1f);
                Check(drinks == beforeGrip + 1, "Direct entry fired without a hold");
                HandPose(26.3f, 0, Hand(1, .95f, distance: .24f)); Step(26.3f);
                Check(drinks == beforeGrip + 2, "Direct entry from off-camera did not emit a drink");
                HandPose(26.4f, 0, Hand(2, .6f)); Step(26.4f);
                for (float now = 26.5f; now < 28.1f; now += .1f)
                {
                    HandPose(now, 0, Hand(1, .95f, distance: .24f)); Step(now);
                }
                Check(drinks == beforeGrip + 2, "A brief occlusion retriggered a held drink");

                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Navigator);
                controller.BeginCalibrationCountdown(30, 1);
                rightWrist = -.1f;
                leftWrist = .2f; HandPose(30.1f, 2);
                leftWrist = .3f; HandPose(30.2f, 4);
                leftWrist = .4f; HandPose(30.3f, 6);
                controller.UpdateCalibrationCountdown(31);
                Check(controller.IsCalibrated && roles.ActiveNavigatorHand == 1, "Solo countdown ignored valid samples before a dropout");
                leftWrist = .3f; HandPose(31.1f, 4); Step(31.1f);
                var averaged = roles.RoleVisionMotion(SojuphantRole.Navigator, 31.1f);
                Check(averaged.Value.HasValue && Mathf.Abs(averaged.Value.Value) < .001f && roles.Steering == 0,
                    "Countdown did not average the independent wrist and head samples");
                controller.BeginCalibrationCountdown(32, .5f);
                controller.UpdateCalibrationCountdown(32.5f);
                Check(!controller.CalibrationPending && !controller.IsCalibrated
                    && controller.Status.StartsWith("Calibration needs more samples."),
                    "A countdown without valid samples created a false neutral");

                var trunkSamples = new SojuphantNeutralSamples();
                var trunkSample = new PerformerFrame { values = new float[6], confidence = new float[6],
                    trunkHeights = new float[15], noseHolds = new[] { Nose(.9f), Nose(.9f) } };
                trunkSample.trunkHeights[9] = .9f;
                trunkSample.trunkHeights[10] = 1;
                trunkSample.trunkHeights[11] = .2f;
                for (int i = 0; i < 3; i++) trunkSamples.Add(trunkSample, true, true, .5f, .55f);
                trunkSample.noseHolds[0] = Nose(.25f);
                trunkSample.trunkHeights[9] = .6f;
                for (int i = 0; i < 3; i++) trunkSamples.Add(trunkSample, true, true, .5f, .55f);
                Check(Mathf.Abs(trunkSamples.Average(2).trunkHeights[9] - .6f) < .001f,
                    "Trunk wrist calibration included frames before the nose hold");

                controller.simplifiedTeamControls = true;
                roles.Configure(SojuphantMode.SoloCamera, SojuphantRole.Navigator);
                leftWrist = -.4f; rightWrist = .03f;
                HandPose(33, -19); Step(33);
                Check(roles.Forward == loco.runThreshold && roles.Steering == 0 && roles.ActiveNavigatorHand == 2
                    && !roles.NeedsCalibration, "A raised right wrist did not drive forward without calibration");
                leftWrist = .05f; rightWrist = -.3f;
                HandPose(33.1f, 20); Step(33.1f);
                Check(roles.Forward == loco.runThreshold && roles.ActiveNavigatorHand == 1 && roles.Steering == 0,
                    "Switching to the raised left wrist did not preserve forward-only travel");
                leftWrist = -.2f;
                HandPose(33.2f, 2); Step(33.2f);
                Check(roles.Forward == 0 && loco.CurrentSpeed == 0, "Lowering both hands did not stop");
                roles.Configure(SojuphantMode.Hybrid, SojuphantRole.Trunk);
                HandPose(34, 2);
                Check(controller.CalibrateAt(34), "Steerer did not calibrate from upright head roll without a nose hold");
                roles.SetManualNavigation(.38f, 0);
                HandPose(34.1f, -16); Step(34.1f);
                Check(roles.Steering < 0 && Mathf.Approximately(roles.Forward, .38f)
                    && !roles.TrunkActive && roles.TrunkTarget == 0, "Steerer did not independently steer");
                roles.Configure(SojuphantMode.Legacy, SojuphantRole.Navigator);

                Check(SojuphantRoles.MotionGapWeight(.08f) == 1 && Mathf.Abs(SojuphantRoles.MotionGapWeight(.25f) - .5f) < .001f
                    && SojuphantRoles.MotionGapWeight(.40f) == 0, "Dropout input must hold briefly, then decay and expire");
                Check(DigiPhantController.DrinkNod(-1) == 0 && DigiPhantController.DrinkNod(0) == 0
                    && DigiPhantController.DrinkNod(.14f) > .4f && DigiPhantController.DrinkNod(.4f) == 1
                    && DigiPhantController.DrinkNod(.8f) < 1 && DigiPhantController.DrinkNod(1.2f) == 0,
                    "Drink nod must dip, hold, and return to neutral");

                var course = scene.GetRootGameObjects().Single(root => root.name.StartsWith("Savannah Course [layout "));
                var occluder = course.GetComponentsInChildren<MeshRenderer>().First(renderer => renderer.name == "Trunk");
                Material original = occluder.sharedMaterial;
                Vector3 camera = loco.followCamera.transform.position;
                Vector3 target = loco.travelRoot.position + Vector3.up * 1.65f;
                Vector3 eye = occluder.bounds.center * 2 - target;
                var fade = controller.gameObject.AddComponent<SojuphantCameraFade>();
                fade.ScanScenery();
                fade.UpdateFade(eye, loco.travelRoot, .1f);
                Check(occluder.sharedMaterial != original && occluder.sharedMaterial.GetColor("_BaseColor").a < 1
                    && occluder.sharedMaterial.GetColor("_BaseColor").a > .16f, "Occlusion did not fade smoothly");
                fade.UpdateFade(target + Vector3.up * 20, loco.travelRoot, 1);
                Check(occluder.sharedMaterial == original && loco.followCamera.transform.position == camera
                    && course.GetComponentsInChildren<Collider>().Length == 0, "Fade did not restore scenery or modified camera/physics");
                UnityEngine.Object.DestroyImmediate(fade);
                Debug.Log("SOJUPHANT_VALIDATION_OK | manual, solo roles, hybrid, three-player, loss, cooldown, legacy, camera fade/restore");
            }
            finally
            {
                if (controller) controller.SetInputMode(InputMode.TestSliders);
                EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }
    }
}
