using System;
using UnityEngine;

namespace DigiPhant
{
    public enum SojuphantMode { Manual, SoloCamera, Hybrid, ThreePlayer, Legacy }
    public enum SojuphantRole { Navigator, Trunk, Drinker }

    public sealed class SojuphantRoles : MonoBehaviour
    {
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
        float neutralHand, calibratedUpRange, calibratedDownRange;
        float[] neutralWristImageY;
        float handHeight, handDelta, handConfidence;
        float navigatorLastSeen = float.NegativeInfinity, filteredSteering;
        bool navigatorMustRelease;
        const float GroupMotionGap = .20f;
        float lastWristValid = float.NegativeInfinity, lastRollValid = float.NegativeInfinity;
        float lastWristCommand, lastRollCommand;

        internal static float GroupGapWeight(float age) => 1 - Mathf.Clamp01(age / GroupMotionGap);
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
        public bool NeedsCalibration => CameraSlot(SojuphantRole.Navigator) != 0 || CameraSlot(SojuphantRole.Trunk) != 0;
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

        int CameraSlot(SojuphantRole role) => Mode == SojuphantMode.ThreePlayer ? (int)role + 1
            : (Mode == SojuphantMode.SoloCamera || Mode == SojuphantMode.Hybrid) && SelectedRole == role ? 1 : 0;
        bool IsManual(SojuphantRole role) => Mode == SojuphantMode.Manual
            || Mode == SojuphantMode.Hybrid && SelectedRole != role;

        internal string CalibrationIssue(float now, SojuphantRole? only = null)
        {
            int navigator = only.HasValue && only != SojuphantRole.Navigator ? 0 : CameraSlot(SojuphantRole.Navigator);
            int trunk = only.HasValue && only != SojuphantRole.Trunk ? 0 : CameraSlot(SojuphantRole.Trunk);
            if (controller.HandProtocol)
            {
                if (navigator != 0 && !controller.TryHeadRoll(navigator, now, out _, out _, out _))
                    return $"P{navigator} Navigator: face the camera with both eyes visible.";
                if (navigator != 0 && !controller.gestures.experimentalFingerTravel
                    && PreferredWrist(navigator, now, out _) == 0)
                    return $"P{navigator} Navigator: show your chosen wrist and both shoulders.";
                if (trunk != 0)
                {
                    var pose = controller.GesturePose(trunk, now);
                    int side = NoseSide(pose);
                    if (side == 0) return $"P{trunk} Trunk: hold your nose while looking straight ahead.";
                    if (!TryTrunkSignal(pose, side, false, out _, out _, out _))
                        return $"P{trunk} Trunk: show both shoulders and your face or nose-holding wrist.";
                }
                return null;
            }
            if (navigator != 0 && !controller.IsMovementVisible(navigator, Movement.LeftHandHeight, now))
                return $"P{navigator} Navigator: show your left wrist and both shoulders (hips too in Full body).";
            if (navigator != 0 && !controller.IsMovementVisible(navigator, Movement.Lean, now))
                return $"P{navigator} Navigator: show both shoulders and, in Full body, both hips.";
            if (trunk != 0 && !controller.IsMovementVisible(trunk, Movement.RightHandHeight, now))
                return $"P{trunk} Trunk: show your right wrist and both shoulders (hips too in Full body).";
            return null;
        }

        internal string CameraInstruction()
        {
            if (Mode == SojuphantMode.ThreePlayer)
                return "Keep each player visible in their labeled zone.";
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

            int drinker = Mode == SojuphantMode.ThreePlayer && !controller.IsCalibrated ? 0 : CameraSlot(SojuphantRole.Drinker);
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
            var settings = controller.gestures;
            bool hasRoll = controller.IsCalibrated && controller.TryHeadRoll(slot, now, out _, out _, out _);
            controller.TryHeadRoll(slot, now, out _, out _, out float angle);
            HeadRoll = hasRoll ? angle : 0;
            float target = hasRoll ? Map(angle * settings.rollSensitivity, settings.rollDeadZone,
                Mathf.Max(settings.rollDeadZone + .1f, settings.fullRoll)) : 0;
            filteredSteering = !hasRoll || target == 0 || settings.rollSmoothing <= 0 ? target
                : Mathf.Lerp(filteredSteering, target, 1 - Mathf.Exp(-settings.rollSmoothing * dt));
            Steering = filteredSteering;
            if (hasRoll)
            {
                lastRollValid = controller.LastCameraPacket;
                lastRollCommand = Steering;
            }
            else if (controller.CanBridgeGroupGap(slot))
                Steering = lastRollCommand * GroupGapWeight(now - lastRollValid);

            if (!settings.experimentalFingerTravel)
            {
                SampleWristTravel(slot, now, target);
                return;
            }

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

        bool TryWrist(int slot, int side, float now, out float height, out float confidence)
        {
            height = confidence = 0;
            if (side == 0 || controller.GesturePose(slot, now) == null) return false;
            var movement = side == 1 ? Movement.LeftHandHeight : Movement.RightHandHeight;
            return controller.TryReadPoseDebug(slot, movement, now, out height, out confidence, out _)
                && confidence >= controller.minimumConfidence;
        }

        int PreferredWrist(int slot, float now, out float height)
        {
            bool left = TryWrist(slot, 1, now, out float leftHeight, out _);
            bool right = TryWrist(slot, 2, now, out float rightHeight, out _);
            int side = left && (!right || leftHeight >= rightHeight) ? 1 : right ? 2 : 0;
            height = side == 1 ? leftHeight : side == 2 ? rightHeight : 0;
            return side;
        }

        internal void CaptureGestureNeutral(float now)
        {
            if (!controller.HandProtocol) return;
            var settings = controller.gestures;
            int navigator = CameraSlot(SojuphantRole.Navigator);
            if (navigator != 0 && !settings.experimentalFingerTravel)
            {
                navigatorSide = PreferredWrist(navigator, now, out neutralHand);
                neutralWristImageY = controller.GesturePose(navigator, now)?.wristImageY;
                calibratedUpRange = settings.travelUpRange;
                calibratedDownRange = settings.travelDownRange;
                navigatorMustRelease = false;
                lastWristValid = controller.LastCameraPacket;
                lastWristCommand = 0;
            }
            int trunk = CameraSlot(SojuphantRole.Trunk);
            if (trunk != 0)
            {
                var pose = controller.GesturePose(trunk, now);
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
            bool visible = TryWrist(slot, navigatorSide, now, out handHeight, out handConfidence);
            if (!visible && controller.IsCalibrated && !navigatorMustRelease && !navigationBrake
                && controller.CanBridgeGroupGap(slot) && now - lastWristValid < GroupMotionGap)
            {
                Forward = lastWristCommand * GroupGapWeight(now - lastWristValid);
                GestureState = "Bridging a brief wrist gap";
                return;
            }
            handDelta = visible ? handHeight - neutralHand : 0;
            bool centered = Mathf.Abs(handDelta * settings.travelSensitivity) <= settings.travelDeadZone;
            if (!visible) navigatorMustRelease = true;
            else if (centered) navigatorMustRelease = false;

            bool blocked = !controller.IsCalibrated || !visible || navigatorMustRelease || navigationBrake;
            if (!blocked)
            {
                float range = handDelta >= 0 ? calibratedUpRange : calibratedDownRange;
                Forward = Map(handDelta * settings.travelSensitivity, settings.travelDeadZone,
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
            GestureState = !controller.IsCalibrated ? "Set neutral first" : !visible ? "Control wrist lost"
                : navigatorMustRelease ? "Return the same wrist to neutral"
                : navigationBrake ? "Stop held: return wrist and head to neutral"
                : centered ? "Inside wrist dead zone"
                : handDelta < 0 && !settings.enableReverse ? "Reverse disabled" : "Wrist locked";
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
            TrunkTarget = TrunkActive ? lastTrunkTarget : 0;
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
                role = (SojuphantRole)GUILayout.SelectionGrid((int)role, RoleNames, 2);
            Configure(mode, role);
        }

        internal void DrawControls(float now)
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
                    && TryWrist(CameraSlot(SojuphantRole.Navigator), navigatorSide, now, out float wrist, out _))
                {
                    var settings = controller.gestures;
                    float delta = (wrist - neutralHand) * settings.travelSensitivity;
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
                        string screen = imageY != null && imageY[side - 1] >= 0 ? $"{imageY[side - 1]:P1}" : "—";
                        string neutralY = controller.IsCalibrated && neutralWristImageY != null
                            && neutralWristImageY[side - 1] >= 0 ? $"{neutralWristImageY[side - 1]:P1}" : "—";
                        string lost = quality < controller.minimumConfidence ? " · below cutoff" : "";
                        GUILayout.Label($"{label} · Y {screen} · Neutral Y {neutralY}\nBody height {height:F3} · Confidence {quality:F2}{lost}");
                    }
                    if (controller.IsCalibrated)
                        GUILayout.Label($"Control neutral {neutralHand:F3} · Body Δ {handDelta:+0.000;-0.000;0.000} · Dead zone ±{controller.gestures.travelDeadZone:F3} after gain");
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
