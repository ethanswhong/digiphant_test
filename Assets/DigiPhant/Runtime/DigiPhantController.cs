using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace DigiPhant
{
    public enum Movement { LeftHandHeight, RightHandHeight, LeftFootLift, RightFootLift, Lean, ArmSpread }
    public enum InputMode { TestSliders, Camera }

    [Serializable] public class PerformerFrame
    {
        public int slot;
        public float[] values;
        public float[] confidence;
        public float[] headRoll;
        public float[] wristImageY;
        public SojuphantHand[] hands;
        public float[] trunkHeights;
        public SojuphantNoseHold[] noseHolds;
        public float[] mouth; // Optional [distance in shoulder widths, confidence].
    }
    [Serializable] public class PoseFrame
    {
        public int version;
        public int handProtocol;
        public string roleSetup;
        public int rolesAssigned, roleLaneMask, roleConflictMask, rolePresenceMask, detectedPeople, usablePeople, recoveredPeople, roleRevision;
        public string session;
        public int performerCount;
        public bool upperBodyOnly;
        public PerformerFrame[] people;
    }
    [Serializable] public class BoneControl
    {
        public string label;
        [Range(1, 4)] public int performer = 1;
        public Movement movement;
        public Transform[] bones;
        [Tooltip("Rotation axis in each bone's local coordinates.")]
        public Vector3 localAxis = Vector3.forward;
        [Tooltip("Maximum rotation per bone for an input of 1. Negative values invert direction.")]
        public float degrees = 20;
        [Range(0, 3)] public float sensitivity = 1;
        [Range(0, 20)] public float smoothing = 8;
        [Range(-1, 1)] public float testValue;
        [Tooltip("How much of this gesture is added over locomotion animation. Zero lets the animation own this joint.")]
        [Range(0, 1)] public float locomotionWeight = 1;
        [NonSerialized] public float current;
    }

    public class DigiPhantController : MonoBehaviour
    {
        public InputMode inputMode = InputMode.TestSliders;
        [HideInInspector] public int performerCount = 3;
        public bool upperBodyOnly;
        public BoneControl[] controls = Array.Empty<BoneControl>();
        [Tooltip("Local camera bridge port. Change outside Play mode.")]
        public int port = 5055;
        [Range(0, 1)] public float minimumConfidence = .5f;
        [Min(.1f)] public float trackingTimeout = .5f;
        public bool showControls = true;
        public bool showCameraPreview = true;
        public bool enableSojuphant;
        public SojuphantGestureSettings gestures = new SojuphantGestureSettings();
        public string Status { get; private set; } = "Test sliders ready";
        public int ReceivedFrames { get; private set; }
        internal float LastCameraPacket { get; private set; } = float.NegativeInfinity;
        public bool IsCalibrated { get; private set; }
        internal bool IsRecordingPoseReady => IsCalibrated || roles && roles.Active && !roles.NeedsCalibration;
        float calibrationDeadline = -1;
        public bool CalibrationPending => calibrationDeadline >= 0;
        readonly float[,] values = new float[4, 6];
        readonly float[,] confidence = new float[4, 6];
        readonly float[,] neutral = new float[4, 6];
        readonly float[] lastSeen = { -1000, -1000, -1000, -1000 };
        readonly PerformerFrame[] gestureFrames = new PerformerFrame[4];
        readonly float[] neutralRoll = new float[4];
        internal bool HandProtocol { get; private set; }
        readonly float[] mouthDistance = new float[4], mouthConfidence = new float[4];
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        UdpClient socket;
        Vector2 scroll;
        float nextCountRequest;
        int previousCount;
        InputMode previousMode;
        bool previousUpperBodyOnly;
        SojuphantRoles roles;
        Transform drinkHead;
        float controlTime, drinkStarted = float.NegativeInfinity;
        bool gameOwnsDrinkFeedback, gamePoseLocked;
        internal bool GameplayHudReady => roles && roles.Active && (!showControls || modeConfirmed)
            && !cameraSettings && (gamePoseLocked || inputMode != InputMode.Camera
                || GetComponent<DigiPhantCameraPreview>()?.HasLiveFrame == true
                    && (!roles.NeedsCalibration || IsCalibrated));
        internal float GameplayViewportLeft => showControls ? PanelWidth + 20 : 0;
        const float DrinkDuration = 1.15f;
        GUIStyle drinkText;
        string roleSetup;
        int rolesAssigned, roleLaneMask, roleConflictMask, rolePresenceMask, detectedPeople, usablePeople, recoveredPeople, roleRevision;
        [Range(0, 1)] public float recalibrationSensitivity = .35f;
        public bool recalibrateOnRoleChange = true;
        bool groupCalibrationPaused, showGroupTuning;
        float recalibrationNoticeUntil;
        float groupReadySince = -1, groupLastReady = -1;
        const float GroupCountdownSeconds = 5;
        bool SelectingRoles => roles && roles.Mode == SojuphantMode.ThreePlayer && inputMode == InputMode.Camera;

        [Serializable] class PoseRequest
        {
            public int version = 1, performerCount;
            public bool upperBodyOnly, hdPreview;
            public float recalibrationSensitivity;
            public string roleSetup;
        }
        bool modeConfirmed, cameraSettings;
        bool showPoseDebug;
        int lastSetupStep;
        GUISkin setupSkin;
        GUIStyle sectionHeading, wordmark, phaseHeading;
        Texture2D setupButton, setupHover, setupPressed;
        float PanelWidth => roles && roles.Active ? Mathf.Min(460, Screen.width * .41f) : Mathf.Min(350, Screen.width * .32f);

        void OnEnable()
        {
            if (Application.isPlaying && !Application.isBatchMode && showCameraPreview && GetComponent<DigiPhantCameraPreview>() == null)
                gameObject.AddComponent<DigiPhantCameraPreview>();
            if (Application.isPlaying && !Application.isBatchMode && GetComponent<DigiPhantRecording>() == null)
                gameObject.AddComponent<DigiPhantRecording>();
            modeConfirmed = cameraSettings = false;
            showPoseDebug = false;
            lastSetupStep = 0;
            previousCount = performerCount;
            previousUpperBodyOnly = upperBodyOnly;
            ClearTracking();
            nextCountRequest = 0;
            ReceivedFrames = 0;
            Status = "Test sliders ready";
            CaptureRestPose();
            previousMode = inputMode;
            if (inputMode == InputMode.Camera) StartReceiver();
            if (Application.isPlaying && enableSojuphant)
            {
                var setupRoles = SetupSojuphant();
                setupRoles.DrinkRequested += StartDrinkFeedback;
                setupRoles.Configure(SojuphantMode.Manual, SojuphantRole.Navigator);
                if (!GetComponent<SojuphantCameraFade>()) gameObject.AddComponent<SojuphantCameraFade>();
            }
        }
        internal SojuphantRoles SetupSojuphant()
        {
            roles = GetComponent<SojuphantRoles>();
            if (!roles) roles = gameObject.AddComponent<SojuphantRoles>();
            roles.Bind(this);
            return roles;
        }
        public void SetPerformerCount(int count, bool updateLegacyMapping = true)
        {
            performerCount = previousCount = Mathf.Clamp(count, 1, 4);
            if (updateLegacyMapping)
            {
                foreach (var c in controls)
                {
                    switch (c.label)
                    {
                        case "Front left leg": case "Front right leg": c.performer = 1; break;
                        case "Rear left leg": case "Rear right leg": case "Tail sway":
                            c.performer = Mathf.Min(2, performerCount); break;
                        case "Head turn": case "Left ear": case "Right ear":
                            c.performer = Mathf.Min(3, performerCount); break;
                        case "Trunk curl": c.performer = performerCount; break;
                        default: c.performer = Mathf.Clamp(c.performer, 1, performerCount); break;
                    }
                }
                GetComponent<DigiPhantLocomotion>()?.ClampPerformers(performerCount);
            }
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Group size changed. Set neutral pose again in Camera mode.";
        }
        public void SetUpperBodyOnly(bool enabled)
        {
            upperBodyOnly = previousUpperBodyOnly = enabled;
            ClearTracking();
            ResetControls();
            nextCountRequest = 0;
            Status = "Movement mode changed. Wait for camera, then set neutral pose.";
        }
        public void CaptureRestPose()
        {
            drinkHead = null;
            rest.Clear();
            foreach (var c in controls)
                if (c.bones != null)
                    foreach (var bone in c.bones)
                        if (bone)
                        {
                            if (!rest.ContainsKey(bone)) rest.Add(bone, bone.localRotation);
                            if (!drinkHead && c.label == "Head turn") drinkHead = bone;
                        }
        }
        void StartReceiver()
        {
            StopReceiver();
            try
            {
                socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                socket.Client.Blocking = false;
                Status = "Waiting for local camera bridge";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { StopReceiver(); Status = "Cannot open camera port: " + e.Message; }
        }
        void StopReceiver() { socket?.Close(); socket = null; }
        internal bool EnsureCameraReceiver()
        {
            if (socket == null) StartReceiver();
            return socket != null;
        }
        public void SetInputMode(InputMode mode)
        {
            inputMode = previousMode = mode;
            ClearTracking();
            if (mode == InputMode.Camera) StartReceiver();
            else
            {
                StopReceiver();
                GetComponent<DigiPhantCameraPreview>()?.StopPreview();
                Status = "Test sliders ready";
            }
        }
        internal void CameraDisconnected()
        {
            LastCameraPacket = float.NegativeInfinity;
            ClearTracking();
            if (inputMode == InputMode.Camera) Status = "Waiting for a camera connection";
        }
        void ClearTracking()
        {
            ResetRoleSetup();
            if (roles) roles.ResetGestureInputs();
            calibrationDeadline = -1;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
            IsCalibrated = false;
            Array.Clear(confidence, 0, confidence.Length);
            Array.Clear(gestureFrames, 0, gestureFrames.Length);
            Array.Clear(mouthConfidence, 0, mouthConfidence.Length);
            Array.Clear(neutral, 0, neutral.Length);
            for (int i = 0; i < 4; i++) lastSeen[i] = -1000;
        }
        void ResetRoleSetup()
        {
            roleSetup = null;
            rolesAssigned = roleLaneMask = roleConflictMask = rolePresenceMask = detectedPeople = usablePeople = recoveredPeople = roleRevision = 0;
            groupCalibrationPaused = false;
            groupReadySince = groupLastReady = -1;
            nextCountRequest = 0;
        }

        public bool AcceptPacket(string json, float now, string expectedSession = null)
        {
            PoseFrame frame;
            try { frame = JsonUtility.FromJson<PoseFrame>(json); }
            catch (ArgumentException) { return false; }
            if (frame == null || frame.version != 1 || frame.people == null || frame.people.Length > 4) return false;
            if (expectedSession != null && frame.session != expectedSession) return false;
            if (frame.performerCount != 0 && frame.performerCount != performerCount)
            {
                Array.Clear(confidence, 0, confidence.Length);
            Array.Clear(gestureFrames, 0, gestureFrames.Length);
                Array.Clear(mouthConfidence, 0, mouthConfidence.Length);
                Status = "Updating camera group size...";
                return false;
            }
            if (frame.upperBodyOnly != upperBodyOnly)
            {
                Array.Clear(confidence, 0, confidence.Length);
            Array.Clear(gestureFrames, 0, gestureFrames.Length);
                Array.Clear(mouthConfidence, 0, mouthConfidence.Length);
                Status = "Updating camera movement mode...";
                return false;
            }
            if (SelectingRoles && expectedSession != null)
            {
                // Ignore user motion until this bridge acknowledges the current setup.
                if (string.IsNullOrEmpty(roleSetup) || frame.roleSetup != roleSetup)
                    frame.people = Array.Empty<PerformerFrame>();
            }
            var slots = new HashSet<int>();
            foreach (var p in frame.people)
            {
                if (p == null || p.slot < 1 || p.slot > 4 || !slots.Add(p.slot) ||
                    p.values == null || p.confidence == null || p.values.Length != 6 || p.confidence.Length != 6) return false;
                for (int k = 0; k < 6; k++)
                    if (!Finite(p.values[k]) || !Finite(p.confidence[k]) || p.confidence[k] < 0 || p.confidence[k] > 1) return false;
            }
            if (SelectingRoles && expectedSession != null && !string.IsNullOrEmpty(roleSetup) && frame.roleSetup == roleSetup)
            {
                if (frame.roleRevision > roleRevision)
                {
                    roleRevision = frame.roleRevision;
                    if (recalibrateOnRoleChange)
                    {
                        InvalidateCalibration();
                        roles.ResetGestureInputs();
                        groupReadySince = groupLastReady = -1;
                        recalibrationNoticeUntil = now + 4;
                        for (int i = 0; i < lastSeen.Length; i++) lastSeen[i] = -1000;
                    }
                }
                rolesAssigned = Mathf.Clamp(frame.rolesAssigned, 0, 3);
                roleLaneMask = frame.roleLaneMask & 7;
                roleConflictMask = frame.roleConflictMask & 7;
                rolePresenceMask = frame.rolePresenceMask & 7;
                recoveredPeople = Mathf.Clamp(frame.recoveredPeople, 0, 2);
                usablePeople = Mathf.Clamp(frame.usablePeople, 0, 4);
            }
            if (!CachingGroupNeutral)
            {
                Array.Clear(confidence, 0, confidence.Length);
                Array.Clear(gestureFrames, 0, gestureFrames.Length);
            }
            else
            {
                for (int i = 0; i < 3; i++)
                    if ((roleConflictMask & (1 << i)) != 0) lastSeen[i] = -1000;
            }
            Array.Clear(mouthConfidence, 0, mouthConfidence.Length);
            foreach (var p in frame.people)
            {
                int i = p.slot - 1;
                lastSeen[i] = now;
                if (frame.handProtocol == 1)
                {
                    if (p.wristImageY == null || p.wristImageY.Length != 2
                        || Array.Exists(p.wristImageY, y => !Finite(y))) p.wristImageY = null;
                    if (p.headRoll == null || p.headRoll.Length != 2 || !Finite(p.headRoll[0])
                        || Mathf.Abs(p.headRoll[0]) > 90 || !Finite(p.headRoll[1])
                        || p.headRoll[1] < 0 || p.headRoll[1] > 1) p.headRoll = null;
                    if (p.hands != null)
                    {
                        if (p.hands.Length > 2 || (p.hands.Length == 2 && p.hands[0]?.side == p.hands[1]?.side)) p.hands = null;
                        else p.hands = Array.FindAll(p.hands, ValidHand);
                    }
                    if (p.trunkHeights == null || p.trunkHeights.Length != 15
                        || Array.Exists(p.trunkHeights, number => !Finite(number))) p.trunkHeights = null;
                    if (p.noseHolds == null || p.noseHolds.Length != 2
                        || Array.Exists(p.noseHolds, hold => hold == null || !Finite(hold.distance)
                            || !Finite(hold.confidence) || hold.confidence < 0 || hold.confidence > 1)) p.noseHolds = null;
                    gestureFrames[i] = p;
                }
                if (p.mouth != null && p.mouth.Length == 2 && Finite(p.mouth[0]) && p.mouth[0] >= 0
                    && Finite(p.mouth[1]) && p.mouth[1] >= 0 && p.mouth[1] <= 1)
                {
                    mouthDistance[i] = p.mouth[0];
                    mouthConfidence[i] = p.mouth[1];
                }
                for (int k = 0; k < 6; k++)
                { values[i, k] = Mathf.Clamp(p.values[k], -3, 3); confidence[i, k] = p.confidence[k]; }
            }
            detectedPeople = Mathf.Clamp(frame.detectedPeople, 0, 4);
            HandProtocol = frame.handProtocol == 1;
            ReceivedFrames++;
            LastCameraPacket = now;
            return true;
        }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public void PollCamera(float now)
        {
            if (socket == null) return;
            var preview = Application.isPlaying ? GetComponent<DigiPhantCameraPreview>() : null;
            if (preview && !preview.ReceivesTracking) return;
            try
            {
                if (now >= nextCountRequest)
                {
                    if (SelectingRoles && roleSetup == null) roleSetup = Guid.NewGuid().ToString("N");
                    var request = new PoseRequest
                    {
                        performerCount = performerCount,
                        upperBodyOnly = upperBodyOnly,
                        roleSetup = SelectingRoles ? roleSetup : "",
                        hdPreview = true,
                        recalibrationSensitivity = recalibrationSensitivity
                    };
                    var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(request));
                    socket.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                    nextCountRequest = now + .5f;
                }
                // Bound per-frame work; use the newest datagram from this batch.
                byte[] latest = null;
                IPEndPoint sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 64 && socket.Available > 0; i++)
                {
                    byte[] packet = socket.Receive(ref sender);
                    if (!preview || IPAddress.IsLoopback(sender.Address) && sender.Port == port + 1) latest = packet;
                }
                if (latest != null && latest.Length < 16000
                    && !AcceptPacket(Encoding.UTF8.GetString(latest), now, preview ? preview.SessionToken : null))
                    Status = "Ignored invalid camera packet";
            }
            catch (SocketException e) { Status = "Camera connection: " + e.Message; }
        }
        public bool IsTracked(int slot, float now)
        {
            int i = slot - 1;
            if (i < 0 || i >= 4 || now - lastSeen[i] > trackingTimeout) return false;
            for (int k = 0; k < 6; k++) if (confidence[i, k] >= minimumConfidence) return true;
            return false;
        }
        public void ReassignPeople()
        {
            ClearTracking();
            if (SelectingRoles || socket == null) return;
            try
            {
                var request = Encoding.UTF8.GetBytes("{\"version\":1,\"performerCount\":" + performerCount + ",\"upperBodyOnly\":" + (upperBodyOnly ? "true" : "false") + ",\"reset\":true}");
                socket.Send(request, request.Length, new IPEndPoint(IPAddress.Loopback, port + 1));
                Status = "Reassigning people. Set neutral pose when visible.";
            }
            catch (SocketException e) { Status = e.Message; }
        }
        public void InvalidateCalibration()
        {
            calibrationDeadline = -1;
            IsCalibrated = false;
            GetComponent<DigiPhantLocomotion>()?.StopMotion();
        }
        static bool ValidHand(SojuphantHand hand)
        {
            if (hand == null || hand.side < 1 || hand.side > 2 || hand.metrics == null || hand.metrics.Length != 7)
                return false;
            for (int i = 0; i < hand.metrics.Length; i++)
                if (!Finite(hand.metrics[i]) || (i < 5 && (hand.metrics[i] < 0 || hand.metrics[i] > 1.001f))) return false;
            return true;
        }

        internal PerformerFrame GesturePose(int slot, float now) =>
            HasCurrentPoseSample(slot - 1, now) && now - lastSeen[slot - 1] <= .25f ? gestureFrames[slot - 1] : null;

        internal bool GroupZoneContested(int slot) => SelectingRoles && (roleConflictMask & (1 << (slot - 1))) != 0;

        internal bool CanBridgeGroupGap(int slot) =>
            SelectingRoles && rolesAssigned == 3 && !GroupZoneContested(slot);

        internal bool TryHeadRoll(int slot, float now, out float raw, out float confidence, out float delta)
        {
            var roll = GesturePose(slot, now)?.headRoll;
            raw = roll == null ? 0 : roll[0];
            confidence = roll == null ? 0 : roll[1];
            delta = IsCalibrated && roll != null ? Mathf.DeltaAngle(neutralRoll[slot - 1], raw) : 0;
            return roll != null && confidence >= minimumConfidence;
        }

        public bool IsMovementVisible(int performer, Movement movement, float now)
        {
            int i = performer - 1, k = (int)movement;
            return i >= 0 && i < performerCount && k >= 0 && k < 6 &&
                IsTracked(performer, now) && confidence[i, k] >= minimumConfidence;
        }
        public bool TryReadMovement(int performer, Movement movement, float now, out float value)
        {
            value = 0;
            if (!IsCalibrated || !IsMovementVisible(performer, movement, now)) return false;
            value = values[performer - 1, (int)movement] - neutral[performer - 1, (int)movement];
            return true;
        }

        internal bool TryReadPoseDebug(int performer, Movement movement, float now,
            out float raw, out float quality, out float? baseline)
        {
            raw = quality = 0;
            baseline = null;
            int i = performer - 1, k = (int)movement;
            if (!HasCurrentPoseSample(i, now) || k < 0 || k >= 6) return false;
            raw = values[i, k];
            quality = confidence[i, k];
            if (IsCalibrated) baseline = neutral[i, k];
            return true;
        }

        internal bool TryReadMouthDebug(int performer, float now, out float distance, out float quality)
        {
            distance = quality = 0;
            int i = performer - 1;
            if (!HasCurrentPoseSample(i, now) || now - lastSeen[i] > .25f) return false;
            quality = mouthConfidence[i];
            distance = mouthDistance[i];
            return quality > 0;
        }

        bool CachingGroupNeutral => SelectingRoles && !IsCalibrated && rolesAssigned == 3 && !string.IsNullOrEmpty(roleSetup);

        bool HasCurrentPoseSample(int index, float now) => index >= 0 && index < performerCount
            && (lastSeen[index] == LastCameraPacket && now - lastSeen[index] <= trackingTimeout
                || CachingGroupNeutral && now - lastSeen[index] <= .20f);
        public bool TryReadMouthDistance(int performer, float now, out float distance, out float sampleTime)
        {
            distance = 0;
            sampleTime = 0;
            int i = performer - 1;
            if (i < 0 || i >= performerCount || !IsTracked(performer, now)
                || now - lastSeen[i] > .25f || mouthConfidence[i] <= 0 || mouthConfidence[i] < minimumConfidence)
                return false;
            distance = mouthDistance[i];
            sampleTime = lastSeen[i];
            return true;
        }
        public void BeginCalibrationCountdown(float now, float seconds = 10)
        {
            if (inputMode != InputMode.Camera) return;
            InvalidateCalibration();
            ResetControls();
            calibrationDeadline = now + seconds;
            Status = "Get into your neutral pose and hold still.";
        }
        public void CancelCalibrationCountdown()
        {
            calibrationDeadline = -1;
            Status = "Calibration cancelled. Set neutral pose when ready.";
        }
        public void UpdateCalibrationCountdown(float now)
        {
            if (!CalibrationPending || now < calibrationDeadline) return;
            calibrationDeadline = -1;
            CalibrateAt(now);
        }

        string GroupCalibrationIssue(float now)
        {
            if (!HasCurrentPoseSample(0, now) || !IsTracked(1, now)
                || !HasCurrentPoseSample(1, now) || !IsTracked(2, now)
                || !HasCurrentPoseSample(2, now) || !IsTracked(3, now))
                return "Keep all three players visible.";
            return roles.CalibrationIssue(now);
        }

        internal void UpdateGroupCalibration(float now)
        {
            if (IsCalibrated || groupCalibrationPaused) return;
            bool ready = GroupCalibrationIssue(now) == null;
            if (ready)
            {
                if (groupReadySince < 0) groupReadySince = now;
                groupLastReady = now;
            }
            else groupReadySince = -1;

            if (CalibrationPending)
            {
                if (!ready && (now - groupLastReady >= .45f || now >= calibrationDeadline))
                    CancelCalibrationCountdown();
                else if (ready) UpdateCalibrationCountdown(now);
            }
            else if (ready && now - groupReadySince >= .35f)
                BeginCalibrationCountdown(now, GroupCountdownSeconds);
        }
        public void Calibrate() => CalibrateAt(Time.realtimeSinceStartup);
        public bool CalibrateAt(float now)
        {
            calibrationDeadline = -1;
            // Require every mapped input, so occluded landmarks cannot silently become neutral.
            if (roles == null || !roles.Active)
            {
                foreach (var c in controls)
                {
                    if (!IsMovementVisible(c.performer, c.movement, now))
                    { Status = "Calibration needs all assigned movements visible"; return false; }
                }
                var locomotion = GetComponent<DigiPhantLocomotion>();
                if (locomotion != null && locomotion.isActiveAndEnabled && !locomotion.InputsVisible(now))
                { Status = "Calibration needs speed and steering inputs visible"; return false; }
            }
            else if (roles.CalibrationIssue(now) is string issue)
            { Status = issue; return false; }
            Array.Copy(values, neutral, values.Length);
            for (int i = 0; i < neutralRoll.Length; i++)
                neutralRoll[i] = gestureFrames[i]?.headRoll?[0] ?? 0;
            if (roles && roles.Active) roles.CaptureGestureNeutral(now);
            IsCalibrated = true;
            Status = "Neutral pose saved";
            return true;
        }
        public void ResetControls()
        {
            foreach (var c in controls) { c.testValue = 0; c.current = 0; }
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
        }
        public void ApplyControls(float now, float dt)
        {
            controlTime = now;
            if (gamePoseLocked) return;
            foreach (var pair in rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            var locomotion = GetComponent<DigiPhantLocomotion>();
            var activeRoles = roles != null && roles.Active ? roles : null;
            if (activeRoles) activeRoles.Sample(now, dt);
            bool animated = locomotion != null && locomotion.isActiveAndEnabled && locomotion.Evaluate(now, dt, activeRoles);
            foreach (var c in controls)
            {
                float target = 0;
                int i = c.performer - 1, k = (int)c.movement;
                bool trunk = c.label == "Trunk curl";
                if (activeRoles)
                {
                    if (!trunk) { c.current = 0; continue; }
                    target = activeRoles.TrunkTarget;
                }
                else if (i >= 0 && i < performerCount && k >= 0 && k < 6)
                {
                    if (inputMode == InputMode.TestSliders) target = c.testValue;
                    else if (IsCalibrated && IsTracked(c.performer, now) && confidence[i, k] >= minimumConfidence)
                        target = values[i, k] - neutral[i, k];
                }
                target = Mathf.Clamp(target * c.sensitivity, -1, 1);
                float smoothing = activeRoles && HandProtocol && trunk ? gestures.trunkSmoothing : c.smoothing;
                c.current = smoothing <= 0 ? target : Mathf.Lerp(c.current, target, 1 - Mathf.Exp(-smoothing * dt));
                if (activeRoles && trunk) activeRoles.TrunkPosition = c.current;
                if (c.bones == null || c.localAxis.sqrMagnitude < .0001f) continue;
                foreach (var bone in c.bones)
                    if (bone != null && rest.ContainsKey(bone))
                        bone.localRotation *= Quaternion.AngleAxis(c.current * c.degrees * (animated ? c.locomotionWeight : 1), c.localAxis.normalized);
            }
            if (activeRoles)
            {
                activeRoles.DispatchDrink();
                float nod = DrinkNod(now - drinkStarted);
                if (drinkHead && locomotion && locomotion.travelRoot && nod > 0)
                    drinkHead.rotation = Quaternion.AngleAxis(20 * nod, locomotion.travelRoot.right) * drinkHead.rotation;
            }
        }

        void StartDrinkFeedback()
        {
            if (!gameOwnsDrinkFeedback) PlayAcceptedDrink();
        }

        internal void PlayAcceptedDrink() => drinkStarted = controlTime;
        internal void SetGameDrinkFeedback(bool owns) => gameOwnsDrinkFeedback = owns;
        internal void SetGamePoseLocked(bool locked)
        {
            gamePoseLocked = locked;
            drinkStarted = float.NegativeInfinity;
        }

        internal static float DrinkNod(float age)
        {
            if (age < 0 || age >= DrinkDuration) return 0;
            return age < .28f ? Mathf.SmoothStep(0, 1, age / .28f)
                : Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.53f, DrinkDuration, age));
        }
        void LateUpdate()
        {
            if (previousUpperBodyOnly != upperBodyOnly) SetUpperBodyOnly(upperBodyOnly);
            if (previousCount != performerCount) SetPerformerCount(performerCount);
            if (previousMode != inputMode) SetInputMode(inputMode);
            float now = Time.realtimeSinceStartup;
            if (inputMode == InputMode.Camera) PollCamera(now);
            if (SelectingRoles)
            {
                var preview = GetComponent<DigiPhantCameraPreview>();
                if (modeConfirmed && !cameraSettings && rolesAssigned == 3 && preview && preview.HasLiveFrame)
                    UpdateGroupCalibration(now);
                else
                {
                    if (CalibrationPending) CancelCalibrationCountdown();
                    groupReadySince = groupLastReady = -1;
                }
            }
            else UpdateCalibrationCountdown(now);
            ApplyControls(now, Time.deltaTime);
            var stageCamera = Camera.main;
            if (stageCamera != null)
            {
                float left = showControls ? (PanelWidth + 20) / Mathf.Max(1, Screen.width) : 0;
                stageCamera.rect = new Rect(left, 0, 1 - left, 1);
            }
        }
        void OnDisable()
        {
            if (roles) roles.DrinkRequested -= StartDrinkFeedback;
            drinkStarted = float.NegativeInfinity;
            drinkText = null;
            calibrationDeadline = -1;
            StopReceiver();
            GetComponent<DigiPhantCameraPreview>()?.StopPreview();
            GetComponent<DigiPhantLocomotion>()?.StopAnimation();
            ResetControls();
            if (setupSkin) Destroy(setupSkin);
            setupSkin = null;
            if (setupButton) Destroy(setupButton);
            if (setupHover) Destroy(setupHover);
            if (setupPressed) Destroy(setupPressed);
        }
        void OnGUI()
        {
            if (roles && roles.Active) DrawDrinkFeedback();
            if (!showControls) return;
            if (roles && roles.Active)
            {
                DrawSojuphantSetup();
                return;
            }
            float width = PanelWidth;
            GUI.DrawTexture(new Rect(0, 0, width + 20, Screen.height), Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            var labelStyle = new GUIStyle(GUI.skin.label) { font = SojuphantTypography.Body, wordWrap = true };
            void Label(string text) => GUILayout.Label(text, labelStyle, GUILayout.Width(width - 32));
            GUILayout.BeginArea(new Rect(10, 10, width, Screen.height - 20), GUI.skin.box);
            GetComponent<DigiPhantCameraPreview>()?.DrawInline(width - 20);
            GetComponent<DigiPhantRecording>()?.DrawControls(width - 32);
            scroll = GUILayout.BeginScrollView(scroll);
            if (roles) roles.DrawMode();
            Label("DIGIPHANT | collective digital twin");
            Label("Choose your group size");
            int count = GUILayout.Toolbar(performerCount - 1, new[] { "1", "2", "3", "4" }) + 1;
            if (count != performerCount) SetPerformerCount(count);
            bool upper = GUILayout.Toolbar(upperBodyOnly ? 1 : 0, new[] { "Full body", "Seated / upper body" }) == 1;
            if (upper != upperBodyOnly) SetUpperBodyOnly(upper);
            if (upperBodyOnly) Label("Keep shoulders and hands visible. Raise hands for legs; tilt shoulders for steering, head and tail. Solo: left hand also drives travel; right hand curls trunk.");
            int mode = GUILayout.Toolbar((int)inputMode, new[] { "Test sliders", "Camera" });
            if (mode != (int)inputMode) SetInputMode((InputMode)mode);
            Label(Status);
            GetComponent<DigiPhantLocomotion>()?.DrawControls(width - 32);
            if (inputMode == InputMode.Camera)
            {
                for (int i = 1; i <= performerCount; i++)
                    Label("Performer " + i + (IsTracked(i, Time.realtimeSinceStartup) ? " · visible" : " · waiting / lost"));
                DrawCameraControls(Label);
            }
            else
            {
                Label("Move a slider to test its elephant part.");
                foreach (var c in controls)
                {
                    Label(c.label + "  · P" + c.performer);
                    c.testValue = GUILayout.HorizontalSlider(c.testValue, -1, 1);
                }
                if (GUILayout.Button("Reset body sliders")) ResetControls();
            }
            GUILayout.Space(8);
            Label("To adapt: stop Play, select DigiPhant Controls,\nthen edit Controls in the Inspector.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawDrinkFeedback()
        {
            if (Event.current.type != EventType.Repaint) return;
            float age = Time.realtimeSinceStartup - drinkStarted;
            if (age < 0 || age >= DrinkDuration) return;
            if (drinkText == null)
                drinkText = new GUIStyle(GUI.skin.label)
                { font = SojuphantTypography.Display, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
            float left = showControls ? PanelWidth + 20 : 0;
            float width = Screen.width - left;
            drinkText.fontSize = Mathf.Clamp(Mathf.RoundToInt(width * .115f), 28, 104);
            float size = drinkText.fontSize;
            var title = new Rect(left, Screen.height * .68f, width, size * 1.25f);
            string message = gameOwnsDrinkFeedback ? SojuphantGame.CheersMessage : "DRINK!!!";
            float fill = Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .53f));
            float alpha = 1 - Mathf.InverseLerp(.90f, DrinkDuration, age);
            var previous = GUI.color;
            drinkText.normal.textColor = new Color(.04f, .09f, .12f, .92f * alpha);
            GUI.Label(new Rect(title.x + 2, title.y + 5, title.width, title.height), message, drinkText);
            drinkText.normal.textColor = new Color(1, .95f, .81f, alpha);
            GUI.Label(title, message, drinkText);

            float topOfFill = title.height * (1 - fill);
            if (fill > 0)
            {
                GUI.BeginGroup(new Rect(title.x, title.y + topOfFill, title.width, title.height - topOfFill));
                drinkText.normal.textColor = new Color(1, .64f, .17f, alpha);
                GUI.Label(new Rect(0, -topOfFill, title.width, title.height), message, drinkText);
                GUI.EndGroup();
            }

            float barWidth = Mathf.Min(width * .36f, 300);
            var bar = new Rect(title.center.x - barWidth / 2, title.yMax - size * .09f, barWidth, 7);
            GUI.color = new Color(.06f, .12f, .16f, .78f * alpha);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(.45f, .91f, .78f, alpha);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * fill, bar.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawSojuphantSetup()
        {
            if (!setupSkin)
            {
                setupSkin = Instantiate(GUI.skin);
                setupSkin.font = SojuphantTypography.Body;
                setupSkin.label.font = setupSkin.box.font = setupSkin.toggle.font = SojuphantTypography.Body;
                setupSkin.button.font = SojuphantTypography.Display;
                setupSkin.label.fontStyle = setupSkin.button.fontStyle = setupSkin.toggle.fontStyle = FontStyle.Normal;
                setupSkin.label.fontSize = 16;
                setupSkin.label.normal.textColor = new Color(.91f, .95f, .97f);
                setupSkin.label.wordWrap = true;
                setupSkin.button.fontSize = 16;
                setupSkin.button.fixedHeight = 42;
                setupButton = MakeButtonTexture(new Color(.95f, .91f, .81f));
                setupHover = MakeButtonTexture(new Color(1f, .96f, .85f));
                setupPressed = MakeButtonTexture(new Color(.45f, .91f, .78f));
                setupSkin.button.border = new RectOffset(10, 10, 10, 10);
                setupSkin.button.normal.background = setupButton;
                setupSkin.button.hover.background = setupHover;
                setupSkin.button.active.background = setupPressed;
                setupSkin.button.onNormal.background = setupPressed;
                setupSkin.button.onHover.background = setupPressed;
                setupSkin.button.onActive.background = setupPressed;
                setupSkin.button.normal.textColor = setupSkin.button.hover.textColor = setupSkin.button.active.textColor
                    = new Color(.05f, .13f, .17f);
                setupSkin.button.onNormal.textColor = setupSkin.button.onHover.textColor = setupSkin.button.onActive.textColor
                    = new Color(.03f, .12f, .11f);
                setupSkin.toggle.fontSize = 16;
                setupSkin.toggle.fixedHeight = 32;
                sectionHeading = new GUIStyle(setupSkin.label) { font = SojuphantTypography.Display, fontSize = 24, fontStyle = FontStyle.Normal };
                phaseHeading = new GUIStyle(sectionHeading)
                { fontSize = 21, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(15, 8, 4, 4) };
                phaseHeading.normal.textColor = new Color(.06f, .13f, .17f);
                wordmark = new GUIStyle(sectionHeading) { fontSize = 31 };
                wordmark.normal.textColor = new Color(1, .75f, .33f);
            }

            var preview = GetComponent<DigiPhantCameraPreview>();
            var recording = GetComponent<DigiPhantRecording>();
            bool usesCamera = inputMode == InputMode.Camera;
            bool connected = preview && preview.HasLiveFrame;
            bool assigning = SelectingRoles && !IsCalibrated && rolesAssigned < 3;
            int calibrationStep = SelectingRoles ? 4 : 3;
            int lastStep = usesCamera ? (roles.NeedsCalibration ? calibrationStep + 1 : calibrationStep) : 2;
            int step = !modeConfirmed ? 1 : usesCamera && (!connected || cameraSettings) ? 2
                : assigning ? 3 : usesCamera && roles.NeedsCalibration && !IsCalibrated ? calibrationStep : lastStep;
            bool largePreview = connected && usesCamera && (step == 3 && assigning
                || step == calibrationStep && roles.NeedsCalibration && !IsCalibrated);
            if (step != lastSetupStep)
            {
                scroll = Vector2.zero;
                lastSetupStep = step;
            }

            float now = Time.realtimeSinceStartup;
            float width = PanelWidth;
            var previousSkin = GUI.skin;
            GUI.skin = setupSkin;
            Color previousColor = GUI.color;
            GUI.color = new Color(.08f, .12f, .15f);
            GUI.DrawTexture(new Rect(0, 0, width + 20, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(.45f, .91f, .78f);
            GUI.DrawTexture(new Rect(width + 16, 0, 4, Screen.height), Texture2D.whiteTexture);
            GUI.color = previousColor;

            GUILayout.BeginArea(new Rect(10, 10, width, Screen.height - 20));
            GUILayout.Label("SOJUPHANT", wordmark);
            GUILayout.Space(7);
            if (usesCamera && step > 1 && (!recording || !recording.IsRecording))
                showPoseDebug = GUILayout.Toggle(showPoseDebug, "Live pose debug");
            scroll = GUILayout.BeginScrollView(scroll);
            if (step == 1)
            {
                DrawPhaseHeading("1   Choose a control mode");
                if (gameOwnsDrinkFeedback)
                    GUILayout.Label("Navigator brings the elephant to a basin. Trunk lowers the trunk. Drinker makes the sip gesture.");
                roles.DrawMode();
                GUILayout.Space(8);
                if (roles.Active && GUILayout.Button("Continue"))
                {
                    if (inputMode == InputMode.Camera && !connected && !upperBodyOnly)
                        SetUpperBodyOnly(true);
                    modeConfirmed = true;
                }
            }
            else if (step == 2 && usesCamera)
            {
                DrawPhaseHeading("2   Connect the camera");
                GUILayout.Label(roles.CameraInstruction());
                DrawFramingSelection();
                if (preview) preview.DrawInline(width - 28, false);
                else GUILayout.Label("Camera preview is disabled on DigiPhant Controls.");
                if (connected)
                {
                    if (GUILayout.Button("Reassign people")) ReassignPeople();
                    if (GUILayout.Button("Continue")) cameraSettings = false;
                }
            }
            else if (step == 3 && assigning)
            {
                DrawPhaseHeading("3   Stand in your role zone");
                GUILayout.Label("In the mirrored preview, stand left to right: Drinker, Trunk, Navigator.");
                GUILayout.Label($"Full frame {detectedPeople} · Zone recovery +{recoveredPeople} · Usable {usablePeople}");
                GUILayout.Label("Each zone controls its role. One person per zone.");
                if (GUILayout.Button("Camera framing")) cameraSettings = true;
            }
            else if (step == calibrationStep && roles.NeedsCalibration && usesCamera)
            {
                DrawPhaseHeading($"{calibrationStep}   Set your neutral pose");
                GUILayout.Label(roles.CameraInstruction());
                GUILayout.Label(roles.NeutralInstructions());
                if (SelectingRoles && now < recalibrationNoticeUntil)
                    GUILayout.Label("Player positions changed. Match the poses to get ready again.");
                string issue = SelectingRoles ? GroupCalibrationIssue(now) : roles.CalibrationIssue(now);
                if (CalibrationPending)
                {
                    GUILayout.Label($"Hold still  ·  {Mathf.Max(0, Mathf.CeilToInt(calibrationDeadline - now))}", sectionHeading);
                    if (GUILayout.Button(SelectingRoles ? "Pause auto-calibration" : "Cancel countdown"))
                    {
                        if (SelectingRoles) groupCalibrationPaused = true;
                        CancelCalibrationCountdown();
                    }
                }
                else
                {
                    GUILayout.Label(issue ?? (SelectingRoles ? "Countdown starts automatically when everyone is ready." : "Ready to calibrate."));
                    if (SelectingRoles)
                    {
                        if (groupCalibrationPaused && GUILayout.Button("Resume auto-calibration"))
                        {
                            groupCalibrationPaused = false;
                            groupReadySince = -1;
                        }
                    }
                    else
                    {
                        bool enabled = GUI.enabled;
                        GUI.enabled = enabled && issue == null;
                        if (GUILayout.Button("Set neutral pose · 5 seconds")) BeginCalibrationCountdown(now, 5);
                        GUI.enabled = enabled;
                    }
                }
                if (GUILayout.Button("Reassign people")) ReassignPeople();
                if (GUILayout.Button("Camera framing")) cameraSettings = true;
            }
            else
            {
                DrawPhaseHeading($"{lastStep}   Test your controls");
                if (usesCamera)
                {
                    string issue = roles.CalibrationIssue(now);
                    if (issue != null) GUILayout.Label(issue);
                    else if (roles.NeedsCalibration) GUILayout.Label("Neutral pose saved");
                }
                roles.DrawControls(now);
                if (usesCamera && roles.NeedsCalibration && GUILayout.Button("Set neutral again"))
                    InvalidateCalibration();
                if (usesCamera && GUILayout.Button("Camera settings")) cameraSettings = true;
                if (usesCamera) recording?.DrawControls(width - 28);
            }

            if (SelectingRoles && step > 1)
            {
                GUILayout.Space(8);
                if (GUILayout.Button(showGroupTuning ? "Hide tracking settings" : "Tracking settings"))
                    showGroupTuning = !showGroupTuning;
                if (showGroupTuning)
                {
                    recalibrateOnRoleChange = GUILayout.Toggle(recalibrateOnRoleChange, "Recalibrate when players change");
                    GUILayout.Label($"Recalibration sensitivity  {recalibrationSensitivity:P0}");
                    GUILayout.Label("Low: tolerate gaps  ·  High: react faster");
                    recalibrationSensitivity = GUILayout.HorizontalSlider(recalibrationSensitivity, 0, 1);
                    if (!recalibrateOnRoleChange) GUILayout.Label("Set neutral again after changing players.");
                }
            }
            if (usesCamera && step > 1 && showPoseDebug && (!recording || !recording.IsRecording))
            {
                GUILayout.Space(10);
                GUILayout.Label("Live pose signals", sectionHeading);
                GUILayout.Label($"Confidence cutoff: {minimumConfidence:0.00}  ·  Normalized pose features");
                roles.DrawPoseDebug(now);
            }
            if (usesCamera && step > 1 && preview && !largePreview)
                preview.DrawImage(width - 28, SelectingRoles, roleLaneMask, rolePresenceMask | roleLaneMask);
            if (step != 1 && GUILayout.Button("Change control mode"))
            {
                modeConfirmed = false;
                cameraSettings = false;
                roles.StopNavigation();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (largePreview)
            {
                var area = new Rect(width + 20, 0, Screen.width - width - 20, Screen.height);
                int ready = roleLaneMask;
                if (!SelectingRoles && !assigning)
                {
                    ready = 0;
                    for (int slot = 1; slot <= 3; slot++)
                        if (IsTracked(slot, now)) ready |= 1 << (slot - 1);
                }
                int seconds = SelectingRoles && CalibrationPending ? Mathf.Max(1, Mathf.CeilToInt(calibrationDeadline - now)) : 0;
                var guideRole = roles.SelectedRole;
                int present = SelectingRoles ? rolePresenceMask | roleLaneMask
                    : detectedPeople > 0 || IsTracked(1, now) ? 1 << (int)guideRole : 0;
                int poseIssues = 0;
                for (int index = 0; index < 2; index++)
                    if (roles.CalibrationIssue(now, (SojuphantRole)index) != null) poseIssues |= 1 << index;
                if (!SelectingRoles) ready = present & ~poseIssues;
                preview.DrawSetupPreview(area, SelectingRoles, ready, seconds, present, poseIssues, guideRole);
            }
            GUI.skin = previousSkin;
        }

        void DrawPhaseHeading(string title)
        {
            var heading = GUILayoutUtility.GetRect(new GUIContent(title), phaseHeading, GUILayout.MinHeight(46));
            var color = GUI.color;
            GUI.DrawTexture(heading, setupButton, ScaleMode.StretchToFill);
            GUI.color = new Color(1, .67f, .24f);
            GUI.DrawTexture(new Rect(heading.x + 4, heading.y + 7, 4, heading.height - 14), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.Label(heading, title, phaseHeading);
            GUILayout.Space(6);
        }

        static Texture2D MakeButtonTexture(Color fill)
        {
            const int size = 28, radius = 10;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, radius - Mathf.Min(x + .5f, size - x - .5f));
                float dy = Mathf.Max(0, radius - Mathf.Min(y + .5f, size - y - .5f));
                var pixel = fill;
                pixel.a = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = pixel;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void DrawFramingSelection()
        {
            int framing = GUILayout.Toolbar(upperBodyOnly ? 0 : 1, new[] { "Upper body", "Full body" });
            if ((framing == 0) != upperBodyOnly) SetUpperBodyOnly(framing == 0);
            GUILayout.Label(upperBodyOnly ? "Frame your face, both shoulders and hands. Feet can stay out of frame."
                : "Keep shoulders and hips in frame.");
        }

        void DrawCameraControls(Action<string> label)
        {
            if (!IsCalibrated)
                label("Set neutral pose for camera navigation and trunk control.");
            if (CalibrationPending)
            {
                int seconds = Mathf.Max(0, Mathf.CeilToInt(calibrationDeadline - Time.realtimeSinceStartup));
                label("Setting neutral pose in " + seconds + " seconds — hold your resting pose.");
                if (GUILayout.Button("Cancel countdown")) CancelCalibrationCountdown();
            }
            else if (GUILayout.Button("Set neutral pose (10 seconds)"))
                BeginCalibrationCountdown(Time.realtimeSinceStartup);
            if (GUILayout.Button("Reassign people")) ReassignPeople();
        }
    }
}
