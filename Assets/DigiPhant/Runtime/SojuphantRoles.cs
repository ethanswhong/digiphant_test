using System;
using UnityEngine;

namespace DigiPhant
{
    public enum SojuphantMode { Manual, SoloCamera, Hybrid, ThreePlayer, Legacy }
    public enum SojuphantRole { Navigator, Trunk, Drinker }

    internal readonly struct VisionGateMetric
    {
        public readonly string Label, Value, Limit, Detail;
        public readonly bool Pass;

        public VisionGateMetric(string label, string value, string limit, bool pass, string detail = "")
        {
            Label = label;
            Value = value;
            Limit = limit;
            Pass = pass;
            Detail = detail;
        }
    }

    internal readonly struct VisionMotionMetric
    {
        public readonly string Label, Reference, Output, Status;
        public readonly float? Value;
        public readonly bool Signed;

        public VisionMotionMetric(string label, float? value, string reference, string output, string status, bool signed = false)
        {
            Label = label;
            Value = value;
            Reference = reference;
            Output = output;
            Status = status;
            Signed = signed;
        }
    }

    public sealed partial class SojuphantRoles : MonoBehaviour
    {
        enum CalibrationBlock { None, Head, Wrist, Nose, TrunkHeight, LegacyWrist, LegacyLean, LegacyTrunk }
        static readonly string[] ModeNames = { "Manual", "Solo Camera", "Hybrid", "Three Player", "Legacy" };
        static readonly string[] RoleNames = { "Navigator", "Trunk", "Drinker" };
        const float MouthNear = .40f, MouthFar = .62f, HoldSeconds = .18f, Cooldown = 1.5f;
        DigiPhantController controller;
        DigiPhantLocomotion locomotion;
        float manualForward, manualTurn, manualTrunk;
        bool manualTrunkActive, cameraTrunkOverride, manualDrink;
        bool drinkArmed, navigationBrake, drinkPending;
        bool drinkConsumed;
        float nearSince = -1, lastDrink = float.NegativeInfinity, lastMouthSample = -1;
        int navigatorSide, trunkSide, drinkSide;
        float lastTrunkEvidence = float.NegativeInfinity, lastTrunkTarget;
        readonly float?[] trunkNeutral = new float?[5];
        readonly float[] trunkNeutralImageY = new float[5];
        static readonly string[] TrunkSignalNames = { "Mouth", "Eyes", "Nose", "Left wrist", "Right wrist" };
        static readonly float[] TrunkSignalWeights = { .60f, .24f, .32f, .32f, .32f };
        float trunkDisplacement, trunkConfidence;
        int trunkSignalMask;
        float? neutralHand, neutralShoulderWrist;
        float calibratedUpRange, calibratedDownRange;
        float[] neutralWristImageY;
        float handHeight, handDelta, handConfidence, activeWristNeutral;
        string wristSource;
        float navigatorLastSeen = float.NegativeInfinity, filteredSteering;
        bool navigatorMustRelease;
        const float MotionGap = .40f;
        const float MotionHold = .10f;
        float lastWristValid = float.NegativeInfinity, lastRollValid = float.NegativeInfinity;
        float lastWristCommand, lastRollCommand;

        internal static float MotionGapWeight(float age) => 1 - Mathf.InverseLerp(MotionHold, MotionGap, age);
        public int ActiveNavigatorHand => navigatorSide;
        public int ActiveTrunkHand => trunkSide;
        public float HeadRoll { get; private set; }
        public float IndexExtension { get; private set; }
        public float ThumbExtension { get; private set; }
        public string GestureState { get; private set; }
        int legacyCount;
        InputMode legacyMode;
        public SojuphantMode Mode { get; private set; } = SojuphantMode.Legacy;
        public SojuphantRole SelectedRole { get; private set; }
        public bool Active => Mode != SojuphantMode.Legacy;
        public float Forward { get; private set; }
        public float Steering { get; private set; }
        public float TrunkTarget { get; private set; }
        public float TrunkPosition { get; internal set; }
        public bool TrunkActive { get; private set; }
        public bool TrunkLowered => Active && TrunkActive && TrunkPosition <= -.5f;
        public Vector3 NavigationPosition => locomotion.travelRoot.position;
        public float MouthDistance { get; private set; } = -1;
        public bool NeedsCalibration => (!controller.simplifiedTeamControls && CameraSlot(SojuphantRole.Navigator) != 0)
            || CameraSlot(SojuphantRole.Trunk) != 0;
        public event Action DrinkRequested;

        internal void Bind(DigiPhantController owner)
        {
            controller = owner;
            locomotion = GetComponent<DigiPhantLocomotion>();
        }

        public void Configure(SojuphantMode mode, SojuphantRole role)
        {
            if (Mode == mode && SelectedRole == role) return;
            if (Mode == SojuphantMode.Legacy && mode != SojuphantMode.Legacy)
            {
                legacyCount = controller.performerCount;
                legacyMode = controller.inputMode;
            }
            Mode = mode;
            SelectedRole = role;
            StopNavigation();
            navigationBrake = false;
            manualTrunk = 0;
            manualTrunkActive = cameraTrunkOverride = manualDrink = false;
            ResetGestureInputs();
            if (!Active)
            {
                if (controller.performerCount != legacyCount) controller.SetPerformerCount(legacyCount, false);
                if (controller.inputMode != legacyMode) controller.SetInputMode(legacyMode);
                return;
            }
            int count = mode == SojuphantMode.ThreePlayer ? 3 : 1;
            if (controller.performerCount != count) controller.SetPerformerCount(count, false);
            var inputMode = mode == SojuphantMode.Manual ? InputMode.TestSliders : InputMode.Camera;
            if (controller.inputMode != inputMode) controller.SetInputMode(inputMode);
            if (mode == SojuphantMode.ThreePlayer) controller.ReassignPeople();
            if (NeedsCalibration) controller.InvalidateCalibration();
        }

        internal int CameraSlot(SojuphantRole role) => Mode == SojuphantMode.ThreePlayer ? (int)role + 1
            : (Mode == SojuphantMode.SoloCamera || Mode == SojuphantMode.Hybrid) && SelectedRole == role ? 1 : 0;
        bool IsManual(SojuphantRole role) => Mode == SojuphantMode.Manual
            || Mode == SojuphantMode.Hybrid && SelectedRole != role;

        internal string CalibrationIssue(float now, SojuphantRole? only = null)
        {
            if (controller.simplifiedTeamControls)
            {
                int steerer = CameraSlot(SojuphantRole.Trunk);
                return steerer != 0 && (!only.HasValue || only == SojuphantRole.Trunk)
                    && (controller.GroupZoneContested(steerer) || !controller.TryHeadRoll(steerer, now, out _, out _, out _))
                    ? $"P{steerer} Steerer: look straight ahead with both eyes visible." : null;
            }
            int first = only.HasValue ? (int)only.Value : 0;
            int last = only.HasValue ? first : (int)SojuphantRole.Trunk;
            for (int i = first; i <= last; i++)
            {
                var role = (SojuphantRole)i;
                int slot = CameraSlot(role);
                string issue = GetCalibrationBlock(role, slot, now) switch
                {
                    CalibrationBlock.Head => "Face the camera with both eyes visible.",
                    CalibrationBlock.Wrist => "Show your chosen wrist and both shoulders.",
                    CalibrationBlock.Nose => "Hold your nose while looking straight ahead.",
                    CalibrationBlock.TrunkHeight => "Show both shoulders and your face or nose-holding wrist.",
                    CalibrationBlock.LegacyWrist => "Show your left wrist and both shoulders (hips too in Full body).",
                    CalibrationBlock.LegacyLean => "Show both shoulders and, in Full body, both hips.",
                    CalibrationBlock.LegacyTrunk => "Show your right wrist and both shoulders (hips too in Full body).",
                    _ => null
                };
                if (issue != null) return $"P{slot} {role}: {issue}";
            }
            return null;
        }

        CalibrationBlock GetCalibrationBlock(SojuphantRole role, int slot, float now)
        {
            if (slot == 0 || role == SojuphantRole.Drinker) return CalibrationBlock.None;
            if (controller.HandProtocol)
                return GestureCalibrationBlock(role, controller.GesturePose(slot, now), controller.GroupZoneContested(slot));
            if (role == SojuphantRole.Navigator)
            {
                if (!controller.IsMovementVisible(slot, Movement.LeftHandHeight, now)) return CalibrationBlock.LegacyWrist;
                return controller.IsMovementVisible(slot, Movement.Lean, now) ? CalibrationBlock.None : CalibrationBlock.LegacyLean;
            }
            return controller.IsMovementVisible(slot, Movement.RightHandHeight, now) ? CalibrationBlock.None : CalibrationBlock.LegacyTrunk;
        }

        CalibrationBlock GestureCalibrationBlock(SojuphantRole role, PerformerFrame pose, bool contested)
        {
            if (role == SojuphantRole.Navigator)
            {
                if (pose?.headRoll == null || pose.headRoll[1] < controller.minimumConfidence) return CalibrationBlock.Head;
                return !controller.gestures.experimentalFingerTravel && (contested || PreferredWrist(pose) == 0)
                    ? CalibrationBlock.Wrist : CalibrationBlock.None;
            }
            int side = NoseSide(pose);
            if (side == 0) return CalibrationBlock.Nose;
            return TryTrunkSignal(pose, side, false, out _, out _, out _) ? CalibrationBlock.None : CalibrationBlock.TrunkHeight;
        }

        internal string AveragedCalibrationIssue(PerformerFrame[] samples, bool hands)
        {
            if (controller.simplifiedTeamControls)
            {
                int steerer = CameraSlot(SojuphantRole.Trunk);
                return steerer != 0 && (!hands || samples[steerer - 1].headRoll == null)
                    ? "Steerer: too few valid head-roll samples." : null;
            }
            for (int i = 0; i <= (int)SojuphantRole.Trunk; i++)
            {
                var role = (SojuphantRole)i;
                int slot = CameraSlot(role);
                if (slot == 0) continue;
                var pose = samples[slot - 1];
                if (hands)
                {
                    var block = GestureCalibrationBlock(role, pose, false);
                    if (block != CalibrationBlock.None)
                    {
                        string feature = block == CalibrationBlock.Head ? "face orientation" : block == CalibrationBlock.Wrist ? "wrist"
                            : block == CalibrationBlock.Nose ? "nose hold" : "face or wrist height";
                        return $"{role}: too few valid {feature} samples.";
                    }
                }
                else if (role == SojuphantRole.Navigator ? pose.confidence[0] <= 0 || pose.confidence[4] <= 0
                    : pose.confidence[1] <= 0)
                    return $"{role}: too few valid pose samples.";
            }
            return null;
        }

        internal VisionGateMetric RoleVisionGate(SojuphantRole role, float now)
        {
            if (controller.simplifiedTeamControls && role != SojuphantRole.Drinker) return TeamVisionGate(role, now);
            int slot = CameraSlot(role);
            var block = GetCalibrationBlock(role, slot, now);
            float cutoff = controller.minimumConfidence;
            VisionGateMetric Confidence(string label, float quality, bool pass, string detail = "") =>
                new VisionGateMetric(label, quality.ToString("F2"), $"MIN {cutoff:F2}", pass, detail);

            if (!controller.HandProtocol || role == SojuphantRole.Drinker)
            {
                Movement movement = block == CalibrationBlock.LegacyLean ? Movement.Lean
                    : role == SojuphantRole.Trunk ? Movement.RightHandHeight : Movement.LeftHandHeight;
                if (role == SojuphantRole.Drinker)
                    return Confidence("Assigned pose confidence", controller.PeakPoseConfidence(slot, now),
                        controller.IsTracked(slot, now), "Drinker has no neutral gesture requirement");
                controller.TryReadPoseDebug(slot, movement, now, out _, out float quality, out _);
                return Confidence(block == CalibrationBlock.LegacyLean ? "Body lean confidence" : "Wrist confidence",
                    quality, block == CalibrationBlock.None);
            }

            var pose = controller.GesturePose(slot, now);
            if (role == SojuphantRole.Navigator)
            {
                bool rollPass = controller.TryHeadRoll(slot, now, out _, out float roll, out _);
                bool liveWrist = controller.IsCalibrated && navigatorSide != 0 && !controller.gestures.experimentalFingerTravel;
                var wrist = WristVisionGate(pose, now, liveWrist);
                return block == CalibrationBlock.Wrist || liveWrist && rollPass && !wrist.Pass
                    ? new VisionGateMetric(wrist.Label, wrist.Value, wrist.Limit, false, $"Head roll confidence {roll:F2}")
                    : Confidence("Head roll confidence", roll, rollPass,
                        controller.gestures.experimentalFingerTravel ? "Experimental finger travel"
                            : $"{wrist.Label} {wrist.Value}  /  {wrist.Limit}");
            }

            int noseSide = NoseSide(pose);
            float bestNoseConfidence = 0, closestValidDistance = float.PositiveInfinity;
            if (pose?.noseHolds != null)
                foreach (var hold in pose.noseHolds)
                {
                    if (hold.distance >= 0) bestNoseConfidence = Mathf.Max(bestNoseConfidence, hold.confidence);
                    if (ValidNoseHold(hold)) closestValidDistance = Mathf.Min(closestValidDistance, hold.distance);
                }
            if (block == CalibrationBlock.TrunkHeight)
            {
                float best = 0;
                if (pose.trunkHeights != null)
                    for (int i = 0; i < trunkNeutral.Length; i++)
                        if (i < 3 || i == noseSide + 2) best = Mathf.Max(best, pose.trunkHeights[i * 3 + 1]);
                return Confidence("Face or wrist height confidence", best, false,
                    $"Nose distance {closestValidDistance:F2} · MAX {controller.gestures.trunkNoseRadius:F2}");
            }
            return float.IsPositiveInfinity(closestValidDistance)
                ? Confidence("Nose-hold confidence", bestNoseConfidence, false, "No sufficiently confident nose distance")
                : new VisionGateMetric("Hand-to-nose distance", closestValidDistance.ToString("F2"),
                    $"MAX {controller.gestures.trunkNoseRadius:F2}", block == CalibrationBlock.None,
                    $"Shoulder widths · Nose confidence {bestNoseConfidence:F2} / MIN {cutoff:F2}");
        }

        VisionGateMetric WristVisionGate(PerformerFrame pose, float now, bool activeOnly)
        {
            float usable = 0;
            float? outsideY = null;
            if (pose != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (activeOnly && i != navigatorSide - 1) continue;
                    float? y = pose.wristImageY?[i];
                    if (!activeOnly || neutralHand.HasValue) Read(y, pose.confidence[i]);
                    int index = (i + 3) * 3;
                    if (pose.trunkHeights != null && (!activeOnly || neutralShoulderWrist.HasValue))
                        Read(pose.trunkHeights[index + 2], pose.trunkHeights[index + 1]);
                }
            }
            bool ready = activeOnly
                ? neutralHand.HasValue && ReadPoseWrist(pose, navigatorSide, out _, out _)
                    || neutralShoulderWrist.HasValue && ReadShoulderWrist(pose, navigatorSide, out _, out _)
                : PreferredWrist(CameraSlot(SojuphantRole.Navigator), now) != 0;
            string wrist = activeOnly ? navigatorSide == 1 ? "Left wrist" : "Right wrist" : "Wrist";
            return !ready && outsideY.HasValue
                ? new VisionGateMetric($"{wrist} screen Y", outsideY.Value == -1 ? "MISSING" : outsideY.Value.ToString("P0"), "0–100%", false)
                : new VisionGateMetric($"{wrist} confidence", usable.ToString("F2"), $"MIN {controller.minimumConfidence:F2}", ready);

            void Read(float? y, float quality)
            {
                if (!y.HasValue || y.Value >= 0 && y.Value <= 1) usable = Mathf.Max(usable, quality);
                else if (quality > 0 && quality >= controller.minimumConfidence) outsideY = y;
            }
        }

        internal VisionMotionMetric RoleVisionMotion(SojuphantRole role, float now)
        {
            if (controller.simplifiedTeamControls && role != SojuphantRole.Drinker) return TeamVisionMotion(role, now);
            int slot = CameraSlot(role);
            var pose = controller.GesturePose(slot, now);
            return role switch
            {
                SojuphantRole.Navigator => NavigatorVisionMotion(slot, pose, now),
                SojuphantRole.Trunk => TrunkVisionMotion(slot, pose, now),
                _ => DrinkerVisionMotion(slot, pose, now)
            };
        }

        VisionMotionMetric NavigatorVisionMotion(int slot, PerformerFrame pose, float now)
        {
            var settings = controller.gestures;
            string output = $"Travel {Forward:+0.00;-0.00;0.00} · Turn {Steering:+0.00;-0.00;0.00} · {locomotion.CurrentSpeed:F2} u/s";
            string status = !locomotion.enableLocomotion ? "Locomotion disabled"
                : locomotion.MovementBlockReason ?? GestureState ?? "Waiting for Navigator input";
            if (!controller.HandProtocol)
            {
                bool hasPose = controller.TryReadPoseDebug(slot, Movement.LeftHandHeight, now,
                    out float height, out _, out float? neutral);
                return new VisionMotionMetric(neutral.HasValue ? "Left wrist Δ" : "Left wrist height",
                    hasPose ? height - (neutral ?? 0) : null, neutral.HasValue ? $"Neutral {neutral.Value:F2} · Dead zone ±0.12"
                        : "Neutral not saved", output, status, true);
            }
            if (settings.experimentalFingerTravel)
                return new VisionMotionMetric("Finger travel command", pose == null ? null : Forward,
                    $"Index {IndexExtension:F2} · Thumb {ThumbExtension:F2}", output, status, true);

            if (controller.IsCalibrated && navigatorSide != 0)
            {
                bool valid = TryReadWristControl(pose, out float height, out _, out float neutral, out string source);
                float delta = height - neutral;
                string reference = valid ? $"Neutral {neutral:F2} · Gain {delta * settings.travelSensitivity:+0.00;-0.00;0.00} · Dead zone ±{settings.travelDeadZone:F2}"
                    : "Waiting for the selected wrist";
                if (valid && source == "Shoulder-relative wrist") reference += " · Shoulder";
                return new VisionMotionMetric($"{WristName(navigatorSide)} wrist Δ", valid ? delta : null, reference, output, status, true);
            }

            int side = PreferredWrist(slot, now);
            bool visible = ReadPoseWrist(pose, side, out float previewHeight, out _)
                || ReadShoulderWrist(pose, side, out previewHeight, out _);
            return new VisionMotionMetric(visible ? $"{WristName(side)} wrist height" : "Wrist height", visible ? previewHeight : null,
                "Shoulder-relative height · Neutral not saved", output, "Set neutral to enable wrist travel", true);
        }

        VisionMotionMetric TrunkVisionMotion(int slot, PerformerFrame pose, float now)
        {
            bool calibrated = controller.IsCalibrated;
            string output = $"Target {TrunkTarget:+0.00;-0.00;0.00} · Trunk {TrunkPosition:+0.00;-0.00;0.00}";
            if (!controller.HandProtocol)
            {
                bool hasPose = controller.TryReadPoseDebug(slot, Movement.RightHandHeight, now,
                    out float wrist, out _, out float? neutral);
                return new VisionMotionMetric("Trunk wrist input", hasPose ? wrist - (neutral ?? 0) : null,
                    calibrated ? "Relative to neutral · Legacy" : "Neutral not saved", output,
                    TrunkActive ? "Trunk active" : "Trunk inactive", true);
            }

            int side = trunkSide != 0 ? trunkSide : NoseSide(pose);
            bool visible = TryTrunkSignal(pose, side, calibrated, out float height, out _, out _);
            var settings = controller.gestures;
            float gained = height * (height >= 0 ? settings.trunkUpGain : settings.trunkDownGain);
            string reference = calibrated ? (visible ? $"Gain {gained:+0.000;-0.000;0.000} · Dead zone ±{settings.trunkDisplacementDeadZone:F3}"
                : "No current head or wrist sample") : "Shoulder-relative height · Neutral not saved";
            string status = !calibrated ? "Hold your nose while setting neutral" : !TrunkActive ? "Nose hold inactive"
                : trunkSignalMask == 0 ? "Holding briefly through tracking loss" : "Nose hold active";
            return new VisionMotionMetric(calibrated ? "Head up / down Δ" : "Head height", visible ? height : null,
                reference, output, status, true);
        }

        VisionMotionMetric DrinkerVisionMotion(int slot, PerformerFrame pose, float now)
        {
            var settings = controller.gestures;
            bool usesHands = controller.HandProtocol;
            float near = usesHands ? settings.drinkNear : MouthNear;
            float hold = usesHands ? settings.drinkHold : HoldSeconds;
            float cooldown = usesHands ? settings.drinkCooldown : Cooldown;
            float? distance = null;
            SojuphantHand hand = null;
            if (usesHands && pose?.hands != null)
            {
                bool current = MouthDistance >= 0 && lastMouthSample == controller.LastCameraPacket;
                foreach (var candidate in pose.hands)
                {
                    if (candidate.MouthDistance < 0) continue;
                    if (current && candidate.side == drinkSide) { hand = candidate; break; }
                    if (hand == null || candidate.MouthDistance < hand.MouthDistance) hand = candidate;
                }
                if (hand != null) distance = hand.MouthDistance;
            }
            bool estimated = false;
            if (!distance.HasValue && controller.TryReadMouthDebug(slot, now, out float poseDistance, out _))
            {
                estimated = true;
                distance = poseDistance;
            }
            string reference = usesHands ? $"Near ≤ {near:F2} · Direct ≤ {Mathf.Min(near, settings.drinkDirectNear):F2}"
                : $"Near ≤ {near:F2} · Reset ≥ {MouthFar:F2}";
            string output = hand != null ? $"{WristName(hand.side)} hand · Grip {hand.Grip:F2} / max {settings.drinkGrip:F2}"
                : estimated && usesHands ? "Pose estimate · Hand not matched" : "Distance in shoulder widths";
            string status = Mode == SojuphantMode.ThreePlayer && !controller.IsCalibrated ? "Waiting for group neutral"
                : now - lastDrink < cooldown ? "Drink cooldown" : drinkConsumed ? "Move hand away to rearm"
                : nearSince >= 0 ? $"Hold {Mathf.Max(0, lastMouthSample - nearSince):F2} / {hold:F2} s"
                : !distance.HasValue ? "Show a hand and your mouth"
                : estimated && usesHands ? "Need a matched hand for the gesture"
                : drinkArmed ? "Armed · Bring hand closer" : "Waiting for a close gesture";
            return new VisionMotionMetric("Hand to mouth", distance, reference, output, status);
        }

        static string WristName(int side) => side == 1 ? "Left" : "Right";

        internal string CameraInstruction()
        {
            if (Mode == SojuphantMode.ThreePlayer)
                return "Keep each player visible in their labeled zone.";
            if (controller.simplifiedTeamControls)
                return SelectedRole == SojuphantRole.Navigator ? "Show both shoulders and either wrist."
                    : SelectedRole == SojuphantRole.Trunk ? "Face the camera. Keep your head upright for neutral."
                    : "Show your face and the hand you will drink with.";
            if (controller.HandProtocol)
                return SelectedRole == SojuphantRole.Navigator ? "Face the camera and show either hand."
                    : SelectedRole == SojuphantRole.Trunk ? "Show both shoulders and hold your nose with either hand."
                    : "Show your face, shoulders and the hand you will drink with.";
            return SelectedRole == SojuphantRole.Navigator ? "Show both shoulders and your left wrist."
                : SelectedRole == SojuphantRole.Trunk ? "Show both shoulders and your right wrist."
                : "Show your face, both shoulders, and at least one wrist.";
        }

        internal string NeutralInstructions()
        {
            if (controller.simplifiedTeamControls) return "Steerer: look straight ahead with your head upright and arms relaxed.";
            bool nav = CameraSlot(SojuphantRole.Navigator) != 0;
            bool trunk = CameraSlot(SojuphantRole.Trunk) != 0 && controller.HandProtocol;
            string navigation = nav ? "Navigator: hold your chosen wrist at middle height and lower the other hand." : "";
            string trunkText = trunk ? "Trunk: hold your nose and keep looking straight ahead." : "";
            if (nav && trunk) return navigation + " " + trunkText;
            return trunk ? trunkText : nav ? navigation : "Hold a comfortable neutral pose.";
        }

        public void SetManualNavigation(float travel, float turn)
        {
            manualForward = Mathf.Clamp(travel, -1, 1);
            manualTurn = Mathf.Clamp(turn, -1, 1);
        }

        public void SetManualTrunk(bool active, float position)
        {
            manualTrunkActive = active;
            manualTrunk = Mathf.Clamp(position, -1, 1);
        }

        public void SetTrunkActivationOverride(bool active) => cameraTrunkOverride = active;
        public void RequestManualDrink() { if (IsManual(SojuphantRole.Drinker)) manualDrink = true; }
        public void StopNavigation()
        {
            manualForward = manualTurn = Forward = Steering = 0;
            if (locomotion) locomotion.StopMotion();
        }

        // A future Hand Landmarker adapter can replace this input independently of trunk height.
        public Func<int, bool> TrunkGestureActivated { get; set; }

        internal void Sample(float now, float dt)
        {
            Forward = Steering = 0;
            if (controller.simplifiedTeamControls) SampleTeamMovement(now, dt);
            else SampleOriginalMovement(now, dt);
            SampleDrink(now);
        }

        void SampleOriginalMovement(float now, float dt)
        {
            int navigator = CameraSlot(SojuphantRole.Navigator);
            if (IsManual(SojuphantRole.Navigator))
            {
                Forward = manualForward;
                Steering = manualTurn;
            }
            else if (navigator != 0 && controller.HandProtocol) SampleNavigator(navigator, now, dt);
            else if (navigator != 0)
            {
                if (controller.TryReadMovement(navigator, Movement.LeftHandHeight, now, out float travel)
                    && controller.TryReadMovement(navigator, Movement.Lean, now, out float turn))
                {
                    float mappedTravel = Map(travel, .12f, .80f);
                    float mappedTurn = Map(turn, .07f, .40f);
                    if (mappedTravel == 0 && mappedTurn == 0) navigationBrake = false;
                    if (!navigationBrake) { Forward = mappedTravel; Steering = mappedTurn; }
                }
                else locomotion.StopMotion();
            }

            int trunk = CameraSlot(SojuphantRole.Trunk);
            float height = 0;
            TrunkActive = IsManual(SojuphantRole.Trunk)
                ? manualTrunkActive
                : trunk != 0 && (cameraTrunkOverride || (TrunkGestureActivated?.Invoke(trunk) ?? false))
                    && controller.TryReadMovement(trunk, Movement.RightHandHeight, now, out height);
            TrunkTarget = !TrunkActive ? 0 : trunk == 0 ? manualTrunk : Map(height, .08f, .65f);
            if (trunk != 0 && controller.HandProtocol) SampleTrunk(trunk, now);
        }

        void SampleDrink(float now)
        {
            int drinker = Mode == SojuphantMode.ThreePlayer && !controller.IsCalibrated && !controller.simplifiedTeamControls
                ? 0 : CameraSlot(SojuphantRole.Drinker);
            if (drinker != 0 && controller.HandProtocol) SampleDrinker(drinker, now);
            else if (drinker != 0 && controller.TryReadMouthDistance(drinker, now, out float distance, out float sampleTime))
            {
                if (lastMouthSample >= 0 && sampleTime - lastMouthSample > .25f) ResetDetector();
                lastMouthSample = sampleTime;
                MouthDistance = distance;
                if (distance >= MouthFar) { drinkArmed = true; nearSince = -1; }
                else if (drinkArmed && distance <= MouthNear)
                {
                    if (nearSince < 0) nearSince = sampleTime;
                    if (sampleTime - nearSince >= HoldSeconds)
                    {
                        drinkArmed = false;
                        if (now - lastDrink >= Cooldown) EmitDrink(now);
                    }
                }
                else nearSince = -1;
            }
            else ResetDetector();

            if (manualDrink)
            {
                manualDrink = false;
                if (IsManual(SojuphantRole.Drinker) && now - lastDrink >= Cooldown) EmitDrink(now);
            }
        }

        static SojuphantHand PickHand(PerformerFrame pose, int side, Predicate<SojuphantHand> matches)
        {
            if (pose?.hands == null) return null;
            SojuphantHand chosen = null;
            foreach (var hand in pose.hands)
                if ((side == 0 || hand.side == side) && matches(hand) && (chosen == null || hand.side < chosen.side))
                    chosen = hand;
            return chosen;
        }

        void SampleNavigator(int slot, float now, float dt)
        {
            float target = SampleHeadSteering(slot, now, dt);
            if (!controller.gestures.experimentalFingerTravel) SampleWristTravel(slot, now, target);
            else SampleFingerTravel(slot, now, target);
        }

        float SampleHeadSteering(int slot, float now, float dt)
        {
            var settings = controller.gestures;
            bool rollVisible = controller.TryHeadRoll(slot, now, out _, out _, out float angle);
            bool canBridge = Mode != SojuphantMode.ThreePlayer || controller.CanBridgeGroupGap(slot);
            bool hasRoll = controller.IsCalibrated && rollVisible && canBridge;
            HeadRoll = hasRoll ? angle : 0;
            float target = hasRoll ? Map(angle * settings.rollSensitivity, settings.rollDeadZone,
                Mathf.Max(settings.rollDeadZone + .1f, settings.fullRoll)) : 0;
            if (controller.IsCalibrated && !hasRoll && canBridge)
                target = lastRollCommand * MotionGapWeight(now - lastRollValid);
            filteredSteering = !hasRoll || target == 0 || settings.rollSmoothing <= 0 ? target
                : Mathf.Lerp(filteredSteering, target, 1 - Mathf.Exp(-settings.rollSmoothing * dt));
            Steering = filteredSteering;
            if (hasRoll)
            {
                lastRollValid = controller.LastCameraPacket;
                lastRollCommand = Steering;
            }

            return target;
        }

        void SampleFingerTravel(int slot, float now, float target)
        {
            var settings = controller.gestures;
            var pose = controller.GesturePose(slot, now);
            var hand = PickHand(pose, navigatorSide, _ => true);
            if (hand == null)
            {
                if (now - navigatorLastSeen >= settings.handSwitchDelay) navigatorSide = 0;
                navigatorMustRelease = true;
            }
            // Require a neutral hand after tracking loss, including when the other hand takes over.
            if (hand != null)
            {
                navigatorSide = hand.side;
                navigatorLastSeen = now;
            }
            IndexExtension = hand?.Index ?? 0;
            ThumbExtension = hand?.Thumb ?? 0;
            float index = hand == null ? 0 : Scale(hand.Index, settings.indexStart, settings.indexFull);
            float thumb = hand == null || !settings.enableReverse ? 0 : Scale(hand.Thumb, settings.thumbStart, settings.thumbFull);
            if (hand != null && index == 0 && thumb == 0) navigatorMustRelease = false;
            bool ambiguous = index > 0 && thumb > 0;
            Forward = !controller.IsCalibrated || ambiguous || navigatorMustRelease || navigationBrake ? 0 : index - thumb;
            if (Forward == 0) locomotion.StopTravelInput();
            if (navigationBrake && index == 0 && thumb == 0 && target == 0) navigationBrake = false;
            if (navigationBrake) Steering = 0;
            GestureState = hand == null ? "Hand lost" : ambiguous ? "Index + thumb: stopped"
                : navigatorMustRelease ? "Close hand to resume" : "Hand locked";
        }

        static float Scale(float value, float start, float full) =>
            Mathf.InverseLerp(start, Mathf.Max(start + .001f, full), value);

        bool ReadPoseWrist(PerformerFrame pose, int side, out float height, out float confidence)
        {
            height = confidence = 0;
            if (pose == null || side == 0) return false;
            height = Mathf.Clamp(pose.values[side - 1], -3, 3);
            confidence = pose.confidence[side - 1];
            float imageY = pose.wristImageY?[side - 1] ?? .5f;
            return imageY >= 0 && imageY <= 1 && confidence > 0 && confidence >= controller.minimumConfidence;
        }

        bool ReadShoulderWrist(PerformerFrame pose, int side, out float height, out float confidence)
        {
            height = confidence = 0;
            if (side == 0 || !ReadTrunkHeight(pose, side + 2, out height, out confidence)) return false;
            float imageY = pose.trunkHeights[(side + 2) * 3 + 2];
            return imageY >= 0 && imageY <= 1;
        }

        bool TryWristDelta(PerformerFrame pose)
        {
            if (!TryReadWristControl(pose, out handHeight, out handConfidence, out activeWristNeutral, out wristSource))
                return false;
            handDelta = handHeight - activeWristNeutral;
            return true;
        }

        bool TryReadWristControl(PerformerFrame pose, out float height, out float confidence, out float neutral, out string source)
        {
            height = confidence = neutral = 0;
            if (neutralHand.HasValue && ReadPoseWrist(pose, navigatorSide, out height, out confidence))
            {
                source = "Pose wrist";
                neutral = neutralHand.Value;
                return true;
            }
            if (neutralShoulderWrist.HasValue && ReadShoulderWrist(pose, navigatorSide, out height, out confidence))
            {
                source = "Shoulder-relative wrist";
                neutral = neutralShoulderWrist.Value;
                return true;
            }
            source = "No valid wrist";
            return false;
        }

        int PreferredWrist(int slot, float now)
        {
            if (controller.GroupZoneContested(slot)) return 0;
            return PreferredWrist(controller.GesturePose(slot, now));
        }

        int PreferredWrist(PerformerFrame pose)
        {
            bool left = ReadPoseWrist(pose, 1, out float leftHeight, out _);
            bool right = ReadPoseWrist(pose, 2, out float rightHeight, out _);
            bool leftShoulder = ReadShoulderWrist(pose, 1, out float leftBody, out _);
            bool rightShoulder = ReadShoulderWrist(pose, 2, out float rightBody, out _);
            if (!left && !leftShoulder) return right || rightShoulder ? 2 : 0;
            if (!right && !rightShoulder) return 1;
            if (left && right) return leftHeight >= rightHeight ? 1 : 2;
            if (leftShoulder && rightShoulder) return leftBody >= rightBody ? 1 : 2;
            if (pose.wristImageY != null && Array.TrueForAll(pose.wristImageY, y => y >= 0 && y <= 1))
                return pose.wristImageY[0] <= pose.wristImageY[1] ? 1 : 2;
            return left ? 1 : 2;
        }

        bool SaveNavigatorWrist(int slot, int side, float now)
        {
            if (side < 1 || side > 2 || controller.GroupZoneContested(slot)) return false;
            return SaveNavigatorWrist(controller.GesturePose(slot, now), side);
        }

        bool SaveNavigatorWrist(PerformerFrame pose, int side)
        {
            if (side == 0) return false;
            bool primary = ReadPoseWrist(pose, side, out float height, out _);
            bool backup = ReadShoulderWrist(pose, side, out float shoulderHeight, out _);
            if (!primary && !backup) return false;
            navigatorSide = side;
            neutralHand = primary ? height : null;
            neutralShoulderWrist = backup ? shoulderHeight : null;
            neutralWristImageY = pose.wristImageY;
            calibratedUpRange = controller.gestures.travelUpRange;
            calibratedDownRange = controller.gestures.travelDownRange;
            navigatorMustRelease = false;
            lastWristValid = controller.LastCameraPacket;
            lastWristCommand = 0;
            return true;
        }

        internal bool RecenterNavigatorWrist(int side, float now)
        {
            int slot = CameraSlot(SojuphantRole.Navigator);
            if (slot == 0 || !controller.IsCalibrated || controller.gestures.experimentalFingerTravel
                || !SaveNavigatorWrist(slot, side, now)) return false;
            Forward = 0;
            locomotion.StopTravelInput();
            return true;
        }

        internal void CaptureGestureNeutral(float now, PerformerFrame[] averaged = null)
        {
            if (!controller.HandProtocol || controller.simplifiedTeamControls) return;
            int navigator = CameraSlot(SojuphantRole.Navigator);
            if (navigator != 0 && !controller.gestures.experimentalFingerTravel)
            {
                if (averaged == null) SaveNavigatorWrist(navigator, PreferredWrist(navigator, now), now);
                else
                {
                    var pose = averaged[navigator - 1];
                    SaveNavigatorWrist(pose, PreferredWrist(pose));
                }
            }
            int trunk = CameraSlot(SojuphantRole.Trunk);
            if (trunk != 0)
            {
                var pose = averaged == null ? controller.GesturePose(trunk, now) : averaged[trunk - 1];
                int side = NoseSide(pose);
                Array.Clear(trunkNeutral, 0, trunkNeutral.Length);
                for (int i = 0; i < trunkNeutral.Length; i++)
                {
                    if ((i >= 3 && i != side + 2) || !ReadTrunkHeight(pose, i, out float height, out _)) continue;
                    trunkNeutral[i] = height;
                    trunkNeutralImageY[i] = pose.trunkHeights[i * 3 + 2];
                }
                trunkSide = 0;
                lastTrunkEvidence = float.NegativeInfinity;
                lastTrunkTarget = 0;
            }
        }

        void SampleWristTravel(int slot, float now, float steeringTarget)
        {
            var settings = controller.gestures;
            var pose = controller.GesturePose(slot, now);
            bool contested = controller.GroupZoneContested(slot);
            if (contested) wristSource = "No valid wrist";
            bool visible = !contested && TryWristDelta(pose);
            bool allowBriefGap = Mode != SojuphantMode.ThreePlayer || controller.CanBridgeGroupGap(slot);
            float wristAge = now - lastWristValid;
            if (!visible && controller.IsCalibrated && !navigatorMustRelease && !navigationBrake
                && allowBriefGap && wristAge < MotionGap)
            {
                Forward = lastWristCommand * MotionGapWeight(wristAge);
                GestureState = "Bridging a brief wrist gap";
                return;
            }
            float input = visible ? handDelta * settings.travelSensitivity : 0;
            bool centered = Mathf.Abs(input) <= settings.travelDeadZone;
            if (!visible) navigatorMustRelease = true;
            else if (centered) navigatorMustRelease = false;

            bool blocked = !controller.IsCalibrated || !visible || navigatorMustRelease || navigationBrake;
            if (!blocked)
            {
                float range = handDelta >= 0 ? calibratedUpRange : calibratedDownRange;
                Forward = Map(input, settings.travelDeadZone,
                    Mathf.Max(range, settings.travelDeadZone + .01f));
                if (Forward < 0 && !settings.enableReverse) Forward = 0;
            }
            if (visible)
            {
                lastWristValid = controller.LastCameraPacket;
                lastWristCommand = Forward;
            }
            if (blocked || centered) locomotion.StopTravelInput();
            if (navigationBrake && visible && centered && steeringTarget == 0) navigationBrake = false;
            if (navigationBrake) Steering = 0;
            GestureState = !controller.IsCalibrated ? "Set neutral first" : contested ? "Navigator zone contested"
                : !visible ? (pose == null ? "No current Navigator assignment" : "Control wrist outside frame or below cutoff")
                : navigatorMustRelease ? "Return the same wrist to neutral"
                : navigationBrake ? "Stop held: return wrist and head to neutral"
                : centered ? "Inside wrist dead zone"
                : handDelta < 0 && !settings.enableReverse ? "Reverse disabled" : Forward > 0 ? "Driving forward" : "Driving in reverse";
        }

        bool ValidNoseHold(SojuphantNoseHold hold) => hold != null && hold.distance >= 0
            && hold.confidence >= controller.minimumConfidence;

        int NoseSide(PerformerFrame pose)
        {
            var holds = pose?.noseHolds;
            if (holds == null) return 0;
            int side = 0;
            for (int i = 0; i < holds.Length; i++)
                if (ValidNoseHold(holds[i]) && holds[i].distance <= controller.gestures.trunkNoseRadius
                    && (side == 0 || holds[i].distance < holds[side - 1].distance))
                    side = i + 1;
            return side;
        }

        bool ReadTrunkHeight(PerformerFrame pose, int index, out float height, out float confidence)
        {
            var data = pose?.trunkHeights;
            height = data == null ? 0 : data[index * 3];
            confidence = data == null ? 0 : data[index * 3 + 1];
            return data != null && confidence > 0 && confidence >= controller.minimumConfidence;
        }

        bool TryTrunkSignal(PerformerFrame pose, int side, bool relative, out float value,
            out float confidence, out int signals)
        {
            float sum = 0, weightSum = 0, confidenceSum = 0;
            signals = 0;
            for (int i = 0; i < trunkNeutral.Length; i++)
            {
                if (i >= 3 && i != side + 2 || relative && !trunkNeutral[i].HasValue
                    || !ReadTrunkHeight(pose, i, out float height, out float quality)) continue;
                float delta = relative ? height - trunkNeutral[i].Value : height;
                // When face evidence is available, reject independent wrist movement.
                if (relative && i >= 3 && weightSum > 0 && Mathf.Abs(delta - sum / weightSum) > .045f) continue;
                float weight = TrunkSignalWeights[i] * quality * quality;
                sum += delta * weight;
                confidenceSum += quality * weight;
                weightSum += weight;
                signals |= 1 << i;
            }
            value = weightSum > 0 ? sum / weightSum : 0;
            confidence = weightSum > 0 ? confidenceSum / weightSum : 0;
            return signals != 0;
        }

        void SampleTrunk(int slot, float now)
        {
            var settings = controller.gestures;
            var pose = controller.GesturePose(slot, now);
            if (!controller.IsCalibrated || controller.GroupZoneContested(slot))
            {
                trunkSide = 0;
                TrunkActive = false;
                TrunkTarget = 0;
                trunkSignalMask = 0;
                return;
            }

            var holds = pose?.noseHolds;
            if (trunkSide == 0) trunkSide = NoseSide(pose);
            var sample = holds == null || trunkSide == 0 ? null : holds[trunkSide - 1];
            bool holdValid = ValidNoseHold(sample);
            bool released = holdValid && sample.distance > settings.trunkNoseRadius + settings.trunkNoseReleaseSlack;
            trunkSignalMask = 0;
            if (holdValid && !released && TryTrunkSignal(pose, trunkSide, true,
                out trunkDisplacement, out trunkConfidence, out trunkSignalMask))
            {
                lastTrunkEvidence = controller.LastCameraPacket;
                bool up = trunkDisplacement >= 0;
                float amplified = trunkDisplacement * (up ? settings.trunkUpGain : settings.trunkDownGain);
                float range = up ? settings.trunkUpRange : settings.trunkDownRange;
                lastTrunkTarget = Mathf.Sign(amplified) * Mathf.InverseLerp(settings.trunkDisplacementDeadZone,
                    Mathf.Max(range, settings.trunkDisplacementDeadZone + .001f), Mathf.Abs(amplified));
            }
            if (released || now - lastTrunkEvidence > settings.trunkOcclusionGrace) trunkSide = 0;
            TrunkActive = trunkSide != 0;
            float age = now - lastTrunkEvidence;
            float weight = trunkSignalMask != 0 ? 1 : 1 - Mathf.InverseLerp(MotionHold,
                Mathf.Max(MotionHold + .001f, settings.trunkOcclusionGrace), age);
            TrunkTarget = TrunkActive ? lastTrunkTarget * weight : 0;
        }

        void SampleDrinker(int slot, float now)
        {
            var settings = controller.gestures;
            var pose = controller.GesturePose(slot, now);
            float sample = controller.LastCameraPacket;
            float away = Mathf.Max(settings.drinkNear, settings.drinkAway);
            float direct = Mathf.Min(settings.drinkDirectNear, settings.drinkNear);
            if (lastMouthSample >= 0 && now - lastMouthSample > .60f) ResetDetector();
            else if (lastMouthSample >= 0 && now - lastMouthSample > .25f) ClearDrinkCandidate();
            var hand = PickHand(pose, drinkSide, h => h.MouthDistance >= 0
                && (drinkSide != 0 || h.MouthDistance >= away || !drinkConsumed && h.MouthDistance <= direct));
            if (!drinkConsumed && nearSince < 0 && (hand == null || hand.MouthDistance > settings.drinkNear))
            {
                var closeHand = PickHand(pose, 0, h => h.MouthDistance >= 0 && h.MouthDistance <= direct);
                if (closeHand != null)
                {
                    if (closeHand.side != drinkSide) drinkArmed = false;
                    hand = closeHand;
                }
            }
            if (hand == null) { ClearDrinkCandidate(); return; }
            drinkSide = hand.side;
            lastMouthSample = sample;
            MouthDistance = hand.MouthDistance;
            if (MouthDistance >= away)
            {
                drinkConsumed = false;
                drinkArmed = hand.Grip <= settings.drinkGrip;
                nearSince = -1;
            }
            else if (!drinkConsumed && (MouthDistance <= direct
                || drinkArmed && MouthDistance <= settings.drinkNear && hand.Grip <= settings.drinkGrip))
            {
                if (nearSince < 0) nearSince = sample;
                if (sample - nearSince >= settings.drinkHold)
                {
                    drinkArmed = false;
                    drinkConsumed = true;
                    if (now - lastDrink >= settings.drinkCooldown) EmitDrink(now);
                }
            }
            else nearSince = -1;
        }

        internal void ResetGestureInputs()
        {
            navigatorSide = trunkSide = 0;
            raisedTeamHand = 0;
            neutralHand = neutralShoulderWrist = null;
            neutralWristImageY = null;
            wristSource = null;
            lastWristValid = lastRollValid = float.NegativeInfinity;
            lastWristCommand = lastRollCommand = 0;
            lastTrunkEvidence = float.NegativeInfinity;
            lastTrunkTarget = 0;
            navigatorMustRelease = true;
            navigatorLastSeen = float.NegativeInfinity;
            filteredSteering = 0;
            ResetDetector();
        }

        internal void ResetGameplayInputs()
        {
            StopNavigation();
            manualTrunk = 0;
            manualTrunkActive = manualDrink = drinkPending = navigationBrake = false;
            lastDrink = float.NegativeInfinity;
            ResetGestureInputs();
        }

        static float Map(float value, float deadZone, float fullScale) =>
            Mathf.Sign(value) * Mathf.InverseLerp(deadZone, fullScale, Mathf.Abs(value));

        internal void ResetDetector()
        {
            drinkConsumed = false;
            lastMouthSample = -1;
            ClearDrinkCandidate();
        }

        void ClearDrinkCandidate()
        {
            if (!drinkConsumed) drinkSide = 0;
            drinkArmed = false;
            nearSince = -1;
            MouthDistance = -1;
        }
        void EmitDrink(float now) { lastDrink = now; drinkPending = true; }

        internal void DispatchDrink()
        {
            if (!drinkPending) return;
            drinkPending = false;
            DrinkRequested?.Invoke();
        }

        internal void DrawMode()
        {
            var mode = (SojuphantMode)GUILayout.SelectionGrid((int)Mode, ModeNames, 2);
            var role = SelectedRole;
            if (mode == SojuphantMode.SoloCamera || mode == SojuphantMode.Hybrid)
                role = (SojuphantRole)GUILayout.SelectionGrid((int)role, controller.simplifiedTeamControls ? TeamRoleNames : RoleNames, 2);
            Configure(mode, role);
        }

        internal void DrawControls(float now)
        {
            if (controller.simplifiedTeamControls) DrawTeamMovementControls(now);
            else DrawOriginalMovementControls(now);
            DrawDrinkerControls(now);
        }

        void DrawOriginalMovementControls(float now)
        {
            if (IsManual(SojuphantRole.Navigator) || CameraSlot(SojuphantRole.Navigator) != 0)
            {
                GUILayout.Label($"Navigator · {Source(SojuphantRole.Navigator, now)}");
                if (IsManual(SojuphantRole.Navigator))
                {
                    GUILayout.Label("Travel · reverse / forward");
                    manualForward = GUILayout.HorizontalSlider(manualForward, -1, 1);
                    GUILayout.Label("Turn · left / right");
                    manualTurn = GUILayout.HorizontalSlider(manualTurn, -1, 1);
                }
                GUILayout.Label($"Travel {Forward:+0.00;-0.00;0.00}   Turn {Steering:+0.00;-0.00;0.00}");
                if (GUILayout.Button("Stop moving"))
                {
                    navigationBrake = CameraSlot(SojuphantRole.Navigator) != 0;
                    StopNavigation();
                }
                if (GUILayout.Button("Return to starting position")) { StopNavigation(); locomotion.ResetPosition(); }
                if (navigationBrake) GUILayout.Label("Return your controls to neutral to resume.");
                else if (CameraSlot(SojuphantRole.Navigator) != 0) GUILayout.Label(controller.HandProtocol
                    ? controller.gestures.experimentalFingerTravel
                        ? "Extend index to travel, thumb to reverse. Tilt your head to turn."
                        : "Raise the calibrated wrist to travel, lower it to reverse. Tilt your head to turn."
                    : "Lift your left wrist to travel. Lean or tilt your shoulders to turn.");
                if (CameraSlot(SojuphantRole.Navigator) != 0 && controller.HandProtocol
                    && !controller.gestures.experimentalFingerTravel && controller.IsCalibrated
                    && !controller.GroupZoneContested(CameraSlot(SojuphantRole.Navigator))
                    && TryWristDelta(controller.GesturePose(CameraSlot(SojuphantRole.Navigator), now)))
                {
                    var settings = controller.gestures;
                    float delta = handDelta * settings.travelSensitivity;
                    if (Mathf.Abs(delta) > settings.travelDeadZone + .05f
                        && GUILayout.Button(delta > 0 ? "Save this forward limit" : "Save this reverse limit"))
                    {
                        if (delta > 0) calibratedUpRange = delta;
                        else calibratedDownRange = -delta;
                        navigationBrake = true;
                        StopNavigation();
                    }
                }
                GUILayout.Space(12);
            }
            if (IsManual(SojuphantRole.Trunk) || CameraSlot(SojuphantRole.Trunk) != 0)
            {
                GUILayout.Label($"Trunk · {Source(SojuphantRole.Trunk, now)}");
                if (IsManual(SojuphantRole.Trunk))
                {
                    manualTrunkActive = GUILayout.Toggle(manualTrunkActive, "Activate trunk");
                    GUILayout.Label("Lower / Raise");
                    manualTrunk = GUILayout.HorizontalSlider(manualTrunk, -1, 1);
                }
                else if (CameraSlot(SojuphantRole.Trunk) != 0 && !controller.HandProtocol)
                    cameraTrunkOverride = GUILayout.Toggle(cameraTrunkOverride, "Enable trunk control");
                GUILayout.Label($"{(TrunkActive ? "Active" : "Inactive")}   Position {TrunkPosition:+0.00;-0.00;0.00}");
                if (CameraSlot(SojuphantRole.Trunk) != 0)
                    GUILayout.Label(controller.HandProtocol ? "Hold your nose. Lift or lower your head slightly to move the trunk."
                        : cameraTrunkOverride ? "Raise or lower your right wrist." : "Enable trunk control, then move your right wrist.");
                GUILayout.Space(12);
            }
        }

        void DrawDrinkerControls(float now)
        {
            if (IsManual(SojuphantRole.Drinker) || CameraSlot(SojuphantRole.Drinker) != 0)
            {
                GUILayout.Label($"Drinker · {Source(SojuphantRole.Drinker, now)}");
                if (IsManual(SojuphantRole.Drinker) && GUILayout.Button("Simulate drink gesture")) RequestManualDrink();
                if (CameraSlot(SojuphantRole.Drinker) != 0)
                {
                    if (MouthDistance >= 0) GUILayout.Label($"Wrist-to-mouth distance: {MouthDistance:0.00}");
                    GUILayout.Label(MouthDistance < 0 ? "Show your face, shoulders and wrist."
                        : drinkArmed ? "Bring your wrist toward your mouth and hold briefly."
                        : "Bring your hand close to your mouth and hold briefly.");
                }
                if (now - lastDrink < (controller.HandProtocol ? controller.gestures.drinkCooldown : Cooldown))
                    GUILayout.Label("Drink gesture detected");
            }
        }

        internal void DrawPoseDebug(float now)
        {
            if (controller.simplifiedTeamControls) { DrawTeamDebug(now); return; }
            void Signal(int slot, Movement movement, string label)
            {
                if (!controller.TryReadPoseDebug(slot, movement, now, out float raw, out float confidence, out float? neutral))
                {
                    GUILayout.Label($"{label}: no fresh sample");
                    return;
                }
                string comparison = neutral.HasValue
                    ? $"Neutral {neutral.Value:+0.00;-0.00;0.00}  ·  Δ {raw - neutral.Value:+0.00;-0.00;0.00}"
                    : "Neutral not set";
                GUILayout.Label($"{label}  ·  Raw {raw:+0.00;-0.00;0.00}  ·  Confidence {confidence:0.00}\n{comparison}");
            }

            if (controller.HandProtocol)
            {
                DrawHandDebug(now);
                return;
            }
            int navigator = CameraSlot(SojuphantRole.Navigator);
            if (navigator != 0)
            {
                GUILayout.Label($"P{navigator} Navigator");
                Signal(navigator, Movement.LeftHandHeight, "Left wrist height");
                Signal(navigator, Movement.Lean, controller.upperBodyOnly ? "Shoulder tilt" : "Body lean");
                GUILayout.Label($"Target travel {Forward:0.00}  ·  Turn {Steering:0.00}  ·  Speed command {locomotion.CurrentSpeed:0.00}");
            }

            int trunk = CameraSlot(SojuphantRole.Trunk);
            if (trunk != 0)
            {
                GUILayout.Label($"P{trunk} Trunk");
                Signal(trunk, Movement.RightHandHeight, "Right wrist height");
                GUILayout.Label($"Target {TrunkTarget:0.00}  ·  Applied {TrunkPosition:0.00}  ·  {(TrunkActive ? "Active" : "Inactive")}");
            }

            int drinker = CameraSlot(SojuphantRole.Drinker);
            if (drinker != 0)
            {
                GUILayout.Label($"P{drinker} Drinker");
                if (controller.TryReadMouthDebug(drinker, now, out float distance, out float quality))
                    GUILayout.Label($"Wrist to mouth {distance:0.00} shoulder widths  ·  Confidence {quality:0.00}");
                else GUILayout.Label("Wrist to mouth: no fresh sample");
                string state = now - lastDrink < Cooldown ? "Cooldown" : drinkArmed ? "Armed" : "Waiting for hand away";
                GUILayout.Label($"Gesture gate: {state}  ·  Near ≤ {MouthNear:0.00}  ·  Rearm ≥ {MouthFar:0.00}");
            }
        }

        void DrawHandDebug(float now)
        {
            string Side(int side) => side == 1 ? "Left" : side == 2 ? "Right" : "None";
            int slot = CameraSlot(SojuphantRole.Navigator);
            if (slot != 0)
            {
                bool valid = controller.TryHeadRoll(slot, now, out float raw, out float confidence, out float delta);
                GUILayout.Label($"P{slot} Navigator · {Side(navigatorSide)} hand · {GestureState}");
                GUILayout.Label(valid ? $"Head roll {raw:F1}° · Neutral delta {delta:F1}° · Confidence {confidence:F2}" : "Head roll unavailable");
                if (controller.gestures.experimentalFingerTravel)
                    GUILayout.Label($"Index {IndexExtension:F2} · Thumb {ThumbExtension:F2}");
                else
                {
                    var imageY = controller.GesturePose(slot, now)?.wristImageY;
                    GUILayout.Label("Screen Y · 0% top, 100% bottom");
                    for (int side = 1; side <= 2; side++)
                    {
                        var movement = side == 1 ? Movement.LeftHandHeight : Movement.RightHandHeight;
                        string label = Side(side) + (side == navigatorSide ? " (control)" : "");
                        if (!controller.TryReadPoseDebug(slot, movement, now, out float height, out float quality, out _))
                        {
                            GUILayout.Label($"{label}: no assigned pose sample");
                            continue;
                        }
                        string screen = imageY != null && imageY[side - 1] >= 0 && imageY[side - 1] <= 1
                            ? $"{imageY[side - 1]:P1}" : "Outside frame / missing";
                        string neutralY = controller.IsCalibrated && neutralWristImageY != null
                            && neutralWristImageY[side - 1] >= 0 ? $"{neutralWristImageY[side - 1]:P1}" : "—";
                        string lost = quality < controller.minimumConfidence ? " · below cutoff" : "";
                        string secondary = ReadShoulderWrist(controller.GesturePose(slot, now), side, out float shoulder, out float shoulderQuality)
                            ? $"Shoulder-relative {shoulder:F3} ({shoulderQuality:F2})" : "Shoulder-relative unavailable";
                        GUILayout.Label($"{label}  ·  Y {screen}  ·  Neutral Y {neutralY}\nPose height {height:F3} ({quality:F2}){lost}  ·  {secondary}");
                    }
                    if (controller.IsCalibrated && wristSource != null && wristSource != "No valid wrist")
                        GUILayout.Label($"{wristSource}   Height {handHeight:F3}   Neutral {activeWristNeutral:F3}   Confidence {handConfidence:F2}\n"
                            + $"Delta {handDelta:+0.000;-0.000;0.000}   After gain {handDelta * controller.gestures.travelSensitivity:+0.000;-0.000;0.000}");
                    GUILayout.Label($"Dead zone ±{controller.gestures.travelDeadZone:F3}   Full input +{calibratedUpRange:F2} / -{calibratedDownRange:F2}");
                }
                GUILayout.Label($"Forward {Mathf.Max(0, Forward):F2} · Reverse {Mathf.Max(0, -Forward):F2} · Steering {Steering:F2}");
                GUILayout.Label($"Speed command {locomotion.CurrentSpeed:F2} · {locomotion.MovementBlockReason ?? locomotion.CurrentAction}");
            }
            slot = CameraSlot(SojuphantRole.Trunk);
            if (slot != 0)
            {
                var holds = controller.GesturePose(slot, now)?.noseHolds;
                GUILayout.Label($"P{slot} Trunk · Nose hand {Side(trunkSide)} · {(TrunkActive ? "Active" : "Inactive")}");
                if (holds != null)
                    for (int i = 0; i < holds.Length; i++)
                        GUILayout.Label($"{Side(i + 1)} nose distance {holds[i].distance:F2} · Confidence {holds[i].confidence:F2}");
                var pose = controller.GesturePose(slot, now);
                for (int i = 0; i < TrunkSignalNames.Length; i++)
                {
                    if (!ReadTrunkHeight(pose, i, out float height, out float confidence)) continue;
                    string baseline = trunkNeutral[i].HasValue
                        ? $"Neutral {trunkNeutral[i]:F3} · Body Δ {height - trunkNeutral[i].Value:+0.000;-0.000;0.000}"
                            + $" · Image Δ {(trunkNeutralImageY[i] - pose.trunkHeights[i * 3 + 2]) * 100:+0.0;-0.0;0.0}%"
                        : $"Body {height:F3} · Neutral unset";
                    string selected = (trunkSignalMask & (1 << i)) != 0 ? " · Used" : "";
                    GUILayout.Label($"{TrunkSignalNames[i]} · {baseline} · Confidence {confidence:F2}{selected}");
                }
                GUILayout.Label(trunkSignalMask != 0
                    ? $"Combined Δ {trunkDisplacement:+0.000;-0.000;0.000} · Confidence {trunkConfidence:F2}"
                    : "No fresh control signal");
                GUILayout.Label($"Up gain {controller.gestures.trunkUpGain:F2} · Down gain {controller.gestures.trunkDownGain:F2}");
                GUILayout.Label($"Amplified target {TrunkTarget:F2} · Applied {TrunkPosition:F2}");
            }
            slot = CameraSlot(SojuphantRole.Drinker);
            if (slot != 0)
                GUILayout.Label($"P{slot} Drinker · {Side(drinkSide)} hand · Distance {MouthDistance:F2} · {(drinkConsumed ? "Move away" : nearSince >= 0 ? "Holding near mouth" : drinkArmed ? "Armed" : "Waiting for hand")}");
        }

        internal void DrawNavigatorTuning(float now)
        {
            if (controller.simplifiedTeamControls || CameraSlot(SojuphantRole.Navigator) == 0 || !controller.IsCalibrated
                || !controller.HandProtocol || controller.gestures.experimentalFingerTravel) return;
            var settings = controller.gestures;
            GUILayout.Space(10);
            GUILayout.Label($"Navigator sensitivity {settings.travelSensitivity:F2}");
            float sensitivity = GUILayout.HorizontalSlider(settings.travelSensitivity, .40f, 3f);
            if (sensitivity != Mathf.Clamp(settings.travelSensitivity, .40f, 3f)) settings.travelSensitivity = sensitivity;
            GUILayout.Label("Hold the chosen wrist at rest before setting its neutral height.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Set left wrist neutral"))
                wristCalibrationMessage = RecenterNavigatorWrist(1, now) ? "Left wrist neutral saved." : "Show the left wrist and both shoulders.";
            if (GUILayout.Button("Set right wrist neutral"))
                wristCalibrationMessage = RecenterNavigatorWrist(2, now) ? "Right wrist neutral saved." : "Show the right wrist and both shoulders.";
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(wristCalibrationMessage)) GUILayout.Label(wristCalibrationMessage);
        }

        string wristCalibrationMessage;

        string Source(SojuphantRole role, float now)
        {
            if (IsManual(role)) return "manual";
            int slot = CameraSlot(role);
            if (slot == 0) return "inactive";
            string status = controller.IsTracked(slot, now) ? "visible" : "waiting / lost";
            return $"P{slot} {status}";
        }
    }
}
