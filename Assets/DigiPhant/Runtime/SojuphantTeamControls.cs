using UnityEngine;

namespace DigiPhant
{
    public sealed partial class SojuphantRoles
    {
        static readonly string[] TeamRoleNames = { "Navigator", "Steerer", "Drinker" };
        int raisedTeamHand;

        bool ReadTeamWrist(int slot, int side, float now, out float height, out float quality)
        {
            if (controller.HandProtocol)
            {
                var pose = controller.GesturePose(slot, now);
                return ReadPoseWrist(pose, side, out height, out quality)
                    || ReadShoulderWrist(pose, side, out height, out quality);
            }
            var movement = side == 1 ? Movement.LeftHandHeight : Movement.RightHandHeight;
            return controller.TryReadPoseDebug(slot, movement, now, out height, out quality, out _)
                && quality > 0 && quality >= controller.minimumConfidence;
        }

        void SampleTeamMovement(float now, float dt)
        {
            TrunkActive = false;
            TrunkTarget = 0;
            int steerer = CameraSlot(SojuphantRole.Trunk);
            if (IsManual(SojuphantRole.Trunk)) Steering = manualTurn;
            else if (steerer != 0) SampleHeadSteering(steerer, now, dt);

            int navigator = CameraSlot(SojuphantRole.Navigator);
            if (IsManual(SojuphantRole.Navigator)) Forward = Mathf.Clamp01(manualForward);
            else if (navigator != 0) SampleRaisedArm(navigator, now);
            if (!navigationBrake) return;

            bool released = navigator == 0 || GestureState == "Both hands below shoulders" || GestureState == "Hand below shoulder";
            if (released && Mathf.Abs(Steering) < .015f) navigationBrake = false;
            Forward = Steering = 0;
            if (locomotion) locomotion.StopTravelInput();
            if (navigationBrake) GestureState = "Stop held · lower hands and center steering";
        }

        void SampleRaisedArm(int slot, float now)
        {
            bool contested = controller.GroupZoneContested(slot);
            bool left = ReadTeamWrist(slot, 1, now, out float leftHeight, out _);
            bool right = ReadTeamWrist(slot, 2, now, out float rightHeight, out _);
            bool leftRaised = left && leftHeight > 0;
            bool rightRaised = right && rightHeight > 0;
            if (!contested && (leftRaised || rightRaised))
            {
                raisedTeamHand = leftRaised && (!rightRaised || leftHeight >= rightHeight) ? 1 : 2;
                navigatorSide = raisedTeamHand;
                lastWristValid = controller.LastCameraPacket;
                lastWristCommand = locomotion ? locomotion.runThreshold : 1;
                Forward = lastWristCommand;
                GestureState = $"{WristName(raisedTeamHand)} hand above shoulder · walking";
                return;
            }

            bool raisedHandLost = raisedTeamHand == 1 && !left || raisedTeamHand == 2 && !right;
            if (!contested && raisedHandLost && !navigationBrake && now - lastWristValid < MotionGap)
            {
                Forward = lastWristCommand * MotionGapWeight(now - lastWristValid);
                GestureState = "Brief wrist gap · easing";
                return;
            }
            raisedTeamHand = navigatorSide = 0;
            lastWristCommand = 0;
            if (locomotion) locomotion.StopTravelInput();
            GestureState = contested ? "Navigator zone contested" : left && right ? "Both hands below shoulders"
                : left || right ? "Hand below shoulder" : "No reliable wrist";
        }

        VisionGateMetric TeamVisionGate(SojuphantRole role, float now)
        {
            int slot = CameraSlot(role);
            float quality;
            bool ready;
            if (role == SojuphantRole.Trunk)
            {
                ready = controller.TryHeadRoll(slot, now, out _, out quality, out _);
                return new VisionGateMetric("Head roll confidence", quality.ToString("F2"),
                    $"MIN {controller.minimumConfidence:F2}", ready, "Head upright for neutral");
            }
            bool left = ReadTeamWrist(slot, 1, now, out _, out float leftQuality);
            bool right = ReadTeamWrist(slot, 2, now, out _, out float rightQuality);
            quality = Mathf.Max(leftQuality, rightQuality);
            return new VisionGateMetric("Wrist confidence", quality.ToString("F2"),
                $"MIN {controller.minimumConfidence:F2}", left || right, "Either hand · no wrist calibration");
        }

        VisionMotionMetric TeamVisionMotion(SojuphantRole role, float now)
        {
            int slot = CameraSlot(role);
            if (role == SojuphantRole.Trunk)
            {
                bool seen = controller.TryHeadRoll(slot, now, out float raw, out _, out float delta);
                string reference = controller.IsCalibrated ? $"Head tilt ° · Dead zone ±{controller.gestures.rollDeadZone:F1}°"
                    : "Raw head tilt ° · Neutral not saved";
                string state = !controller.IsCalibrated ? "Look straight ahead and set neutral"
                    : controller.GroupZoneContested(slot) ? "Steerer zone contested" : seen ? "Tilt left or right to steer" : "Head tracking lost · easing";
                return new VisionMotionMetric("Head roll", seen ? controller.IsCalibrated ? delta : raw : null,
                    reference, $"Turn command {Steering:+0.00;-0.00;0.00}", state, true);
            }
            bool left = ReadTeamWrist(slot, 1, now, out float leftHeight, out _);
            bool right = ReadTeamWrist(slot, 2, now, out float rightHeight, out _);
            float? highest = left ? right ? Mathf.Max(leftHeight, rightHeight) : leftHeight : right ? rightHeight : null;
            string wrists = $"Left {(left ? leftHeight.ToString("+0.00;-0.00;0.00") : "—")} · Right {(right ? rightHeight.ToString("+0.00;-0.00;0.00") : "—")}";
            string status = locomotion ? locomotion.MovementBlockReason ?? GestureState : GestureState;
            return new VisionMotionMetric("Wrist above shoulder", highest, wrists + " · Walk above 0",
                $"Forward {Forward:F2} · Speed {(locomotion ? locomotion.CurrentSpeed : 0):F2}", status ?? "Waiting for a wrist", true);
        }

        void DrawTeamDebug(float now)
        {
            for (int i = 0; i < TeamRoleNames.Length; i++)
            {
                var role = (SojuphantRole)i;
                int slot = CameraSlot(role);
                if (slot == 0) continue;
                var motion = RoleVisionMotion(role, now);
                GUILayout.Label($"P{slot} {TeamRoleNames[i]} · {motion.Label} {motion.Value?.ToString("F3") ?? "—"}");
                GUILayout.Label(motion.Reference);
                GUILayout.Label($"{motion.Output} · {motion.Status}");
            }
        }

        void DrawTeamMovementControls(float now)
        {
            if (IsManual(SojuphantRole.Navigator))
            {
                GUILayout.Label("Navigator · Forward");
                manualForward = GUILayout.HorizontalSlider(manualForward, 0, 1);
            }
            else if (CameraSlot(SojuphantRole.Navigator) != 0)
                GUILayout.Label($"Navigator · {Source(SojuphantRole.Navigator, now)} · Raise either hand to walk");

            if (IsManual(SojuphantRole.Trunk))
            {
                GUILayout.Label("Steerer · Left / right");
                manualTurn = GUILayout.HorizontalSlider(manualTurn, -1, 1);
            }
            else if (CameraSlot(SojuphantRole.Trunk) != 0)
                GUILayout.Label($"Steerer · {Source(SojuphantRole.Trunk, now)} · Tilt your head to turn");

            if (GUILayout.Button("Stop moving"))
            {
                navigationBrake = CameraSlot(SojuphantRole.Navigator) != 0 || CameraSlot(SojuphantRole.Trunk) != 0;
                StopNavigation();
            }
            if (GUILayout.Button("Return to starting position")) { StopNavigation(); locomotion.ResetPosition(); }
            GUILayout.Space(8);
        }
    }
}
