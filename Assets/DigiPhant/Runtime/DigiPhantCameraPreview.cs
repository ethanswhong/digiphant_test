using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace DigiPhant
{
    public enum DigiPhantCameraState
    {
        Disconnected, RequestingPermission, Connecting, Connected, PermissionDenied, ConnectionFailed
    }

    // Python still captures and tracks video. The macOS app owns the permission and the Python process.
    public class DigiPhantCameraPreview : MonoBehaviour
    {
        [Min(0)] public int cameraIndex;
        public bool showPreview = true;
        public DigiPhantCameraState State { get; private set; }
        public string Status { get; private set; } = "Select a camera control mode, then enable the camera.";
        public bool HasLiveFrame => State == DigiPhantCameraState.Connected && texture && Time.realtimeSinceStartup - lastFrame < FeedTimeout;
        public Texture2D PreviewTexture => HasLiveFrame ? texture : null;
        internal string SessionToken { get; private set; }
        internal bool ReceivesTracking => SessionToken != null &&
            (State == DigiPhantCameraState.Connecting || State == DigiPhantCameraState.Connected);

        const float FeedTimeout = 3f, ConnectTimeout = 30f;
        const string CameraSettings = "x-apple.systempreferences:com.apple.preference.security?Privacy_Camera";
        [Serializable] class Device { public string id, name; }
        [Serializable] class HelperStatus { public string state, detail; public Device[] devices; }
        [Serializable] class HelperConfig
        {
            public int ownerPid, people, port;
            public string python, tracking, device;
        }

        DigiPhantController controller;
        UdpClient receiver;
        Process launcher, windowsBridge;
        Texture2D texture;
        HelperStatus helperStatus;
        Device[] devices = Array.Empty<Device>();
        string sessionFolder, helperBundle, selectedDevice = "", lastStatusJson;
        string setupOutput;
        float lastFrame = float.NegativeInfinity, nextPoll, deadline;
        bool building;
        readonly object outputLock = new object();

        void OnEnable() => controller = GetComponent<DigiPhantController>();

        public void BeginPreview()
        {
            if (!controller || controller.inputMode != InputMode.Camera || Application.isBatchMode
                || State == DigiPhantCameraState.RequestingPermission || State == DigiPhantCameraState.Connecting)
                return;
            StopPreview();
#if UNITY_EDITOR
            if (!controller.EnsureCameraReceiver())
            {
                SetState(DigiPhantCameraState.ConnectionFailed, "Tracking port is busy or unavailable. " + controller.Status);
                return;
            }
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../DigiPhantStarter/Tracking"));
            bool mac = Application.platform == RuntimePlatform.OSXEditor;
            string executable = Path.Combine(folder, mac ? ".venv/bin/python" : ".venv/Scripts/python.exe");
            if (!File.Exists(executable) || !File.Exists(Path.Combine(folder, "pose_landmarker_full.task")))
            {
                SetState(DigiPhantCameraState.ConnectionFailed, "Camera setup is incomplete. See DIGIPHANT_SETUP.md.");
                return;
            }

            try
            {
                receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, controller.port + 2));
                receiver.Client.Blocking = false;
                SessionToken = Guid.NewGuid().ToString("N");
                deadline = Time.realtimeSinceStartup + ConnectTimeout;
                SetState(DigiPhantCameraState.Connecting, "Preparing the camera bridge…");
                if (mac)
                {
                    string root = Path.GetDirectoryName(Application.dataPath);
                    string cache = Path.Combine(root, "Library", "DigiPhantCamera");
                    sessionFolder = Path.Combine(cache, SessionToken);
                    Directory.CreateDirectory(sessionFolder);
                    File.WriteAllText(Path.Combine(sessionFolder, "config.json"), JsonUtility.ToJson(new HelperConfig
                    {
                        ownerPid = Process.GetCurrentProcess().Id, people = controller.performerCount, port = controller.port,
                        python = executable, tracking = folder, device = selectedDevice
                    }));
                    helperBundle = Path.Combine(cache, "DigiPhant Camera.app");
                    building = true;
                    launcher = Launch("/bin/sh", Quote(Path.Combine(root, "CameraSupport", "build-macos.sh")) + " " + Quote(helperBundle), root);
                }
                else
                {
                    windowsBridge = Launch(executable, "-u bridge.py --no-window --people " + controller.performerCount
                        + " --camera " + cameraIndex + " --port " + controller.port + " --session " + SessionToken, folder);
                }
            }
            catch (Exception error) { Fail("Could not prepare the camera: " + error.Message); }
#else
            SetState(DigiPhantCameraState.ConnectionFailed, "In-app camera startup is supported in the Unity Editor.");
#endif
        }

        Process Launch(string executable, string args, string directory)
        {
            lock (outputLock) setupOutput = "";
            var process = new Process { StartInfo = new ProcessStartInfo(executable, args)
            {
                WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            }};
            void Capture(object sender, DataReceivedEventArgs entry)
            {
                if (entry.Data == null) return;
                lock (outputLock)
                {
                    setupOutput += entry.Data + "\n";
                    if (setupOutput.Length > 1200) setupOutput = setupOutput.Substring(setupOutput.Length - 1200);
                }
            }
            process.OutputDataReceived += Capture;
            process.ErrorDataReceived += Capture;
            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                return process;
            }
            catch { StopProcess(ref process); throw; }
        }

        static string Quote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        void Update()
        {
            if (receiver == null) return;
            float now = Time.realtimeSinceStartup;
            if (now < nextPoll) return;
            nextPoll = now + .08f;
            try
            {
                if (launcher != null && launcher.HasExited)
                {
                    launcher.WaitForExit();
                    int code = launcher.ExitCode;
                    launcher.Dispose();
                    launcher = null;
                    if (code != 0)
                    {
                        string detail;
                        lock (outputLock) detail = setupOutput.Trim();
                        Fail((building ? "Camera helper could not build. Install Xcode Command Line Tools if missing. "
                            : "macOS could not open DigiPhant Camera. ") + detail);
                        return;
                    }
                    if (building)
                    {
                        building = false;
                        launcher = Launch("/usr/bin/open", "-g -n -a " + Quote(helperBundle) + " --args " + Quote(sessionFolder),
                            Path.GetDirectoryName(helperBundle));
                    }
                }
                if (windowsBridge != null && windowsBridge.HasExited)
                {
                    string detail;
                    lock (outputLock) detail = setupOutput.Trim();
                    Fail("Tracking stopped. Check camera availability. " + detail);
                    return;
                }

                if (sessionFolder != null && ReadHelperStatus(now)) return;
                PollPreview(now);
                AdvanceConnection(now, controller.LastCameraPacket);
            }
            catch (Exception error) { Fail("Camera connection failed: " + error.Message); }
        }

        bool ReadHelperStatus(float now)
        {
            string path = Path.Combine(sessionFolder, "status.json");
            if (!File.Exists(path)) return false;
            string json = File.ReadAllText(path);
            if (json == lastStatusJson) return false;
            lastStatusJson = json;
            helperStatus = JsonUtility.FromJson<HelperStatus>(json);
            if (helperStatus.devices != null) devices = helperStatus.devices;
            switch (helperStatus.state)
            {
                case "permission":
                    SetState(DigiPhantCameraState.RequestingPermission, helperStatus.detail);
                    break;
                case "connecting":
                    deadline = now + ConnectTimeout;
                    SetState(DigiPhantCameraState.Connecting, helperStatus.detail);
                    break;
                case "denied":
                    StopPreview();
                    SetState(DigiPhantCameraState.PermissionDenied, helperStatus.detail);
                    return true;
                case "failed":
                    Fail(helperStatus.detail);
                    return true;
            }
            return false;
        }

        internal void AdvanceConnection(float now, float lastPose)
        {
            if (State == DigiPhantCameraState.Connecting)
            {
                if (now - lastFrame < FeedTimeout && now - lastPose < FeedTimeout)
                    SetState(DigiPhantCameraState.Connected, "Camera connected · selfie preview");
                else if (now >= deadline)
                    Fail("No preview and tracking frames arrived. Check whether the camera is available and Retry.");
            }
            else if (State == DigiPhantCameraState.Connected && (now - lastFrame >= FeedTimeout || now - lastPose >= FeedTimeout))
                Fail("The camera stopped delivering preview or tracking frames. Click Retry to reconnect.");
        }

        public bool AcceptJpeg(byte[] bytes, float now)
        {
            if (bytes == null || bytes.Length < 4 || bytes.Length > 56000 || bytes[0] != 0xff || bytes[1] != 0xd8) return false;
            if (!texture) texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!ImageConversion.LoadImage(texture, bytes, false)) return false;
            lastFrame = now;
            return true;
        }

        byte[][] previewParts;
        uint previewSequence;
        bool hasPreviewSequence;
        int previewPartsReceived;

        internal byte[] ReadPreviewDatagram(byte[] packet)
        {
            if (packet.Length >= 4 && packet[0] == 0xff && packet[1] == 0xd8) return packet;
            const int header = 12;
            if (packet.Length <= header || packet.Length > header + 7800
                || packet[0] != 'S' || packet[1] != 'J' || packet[2] != 'P' || packet[3] != '1')
                return null;
            uint sequence = ((uint)packet[4] << 24) | ((uint)packet[5] << 16) | ((uint)packet[6] << 8) | packet[7];
            int index = (packet[8] << 8) | packet[9];
            int total = (packet[10] << 8) | packet[11];
            if (total < 1 || total > 8 || index >= total) return null;
            if (!hasPreviewSequence || unchecked((int)(sequence - previewSequence)) > 0)
            {
                previewSequence = sequence;
                hasPreviewSequence = true;
                previewParts = new byte[total][];
                previewPartsReceived = 0;
            }
            if (sequence != previewSequence || previewParts == null || previewParts.Length != total
                || previewParts[index] != null) return null;
            previewParts[index] = packet;
            if (++previewPartsReceived != total) return null;

            int length = 0;
            foreach (var part in previewParts) length += part.Length - header;
            if (length > 56000) { previewParts = null; return null; }
            var jpeg = new byte[length];
            int offset = 0;
            foreach (var part in previewParts)
            {
                Buffer.BlockCopy(part, header, jpeg, offset, part.Length - header);
                offset += part.Length - header;
            }
            previewParts = null;
            return jpeg;
        }

        void PollPreview(float now)
        {
            byte[] latest = null;
            var sender = new IPEndPoint(IPAddress.Loopback, 0);
            for (int i = 0; i < 32 && receiver.Available > 0; i++)
            {
                byte[] bytes = receiver.Receive(ref sender);
                if (IPAddress.IsLoopback(sender.Address) && sender.Port == controller.port + 1)
                    latest = ReadPreviewDatagram(bytes) ?? latest;
            }
            if (latest != null) AcceptJpeg(latest, now);
        }

        internal void SetState(DigiPhantCameraState state, string detail)
        {
            State = state;
            Status = detail;
        }

        void Fail(string detail)
        {
            if (sessionFolder != null) detail += " Session log: " + Path.Combine(sessionFolder, "bridge.log");
            StopPreview();
            SetState(DigiPhantCameraState.ConnectionFailed, detail);
        }

        public void StopPreview()
        {
            if (sessionFolder != null)
            {
                try { File.WriteAllText(Path.Combine(sessionFolder, "stop"), ""); }
                catch (IOException error) { UnityEngine.Debug.LogWarning("Camera stop signal could not be written: " + error.Message); }
            }
            sessionFolder = null;
            lastStatusJson = null;
            StopProcess(ref launcher);
            StopProcess(ref windowsBridge);
            receiver?.Close();
            receiver = null;
            previewParts = null;
            hasPreviewSequence = false;
            if (SessionToken != null && controller) controller.CameraDisconnected();
            SessionToken = null;
            if (texture)
            {
                if (Application.isPlaying) Destroy(texture);
                else DestroyImmediate(texture);
            }
            texture = null;
            lastFrame = float.NegativeInfinity;
            SetState(DigiPhantCameraState.Disconnected, "Select a camera control mode, then enable the camera.");
        }

        static void StopProcess(ref Process process)
        {
            if (process == null) return;
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(300);
                }
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            finally { process.Dispose(); process = null; }
        }

        void OnDisable() => StopPreview();

        internal void DrawImage(float width, bool showRoles = false, int ready = 0, int present = -1)
        {
            if (!showPreview || !HasLiveFrame) return;
            float height = Mathf.Min(width * .75f, Screen.height * .23f);
            Rect picture = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(picture, Texture2D.blackTexture, ScaleMode.StretchToFill, false);
            DrawFittedPreview(picture, showRoles, ready, 0, present);
        }

        static readonly string[] SetupZones = { "P3 Drinker", "P2 Trunk", "P1 Navigator" };
        static readonly Color[] RoleColors = {
            new Color(.96f, .66f, .39f), new Color(.52f, .92f, .77f), new Color(.49f, .76f, .99f)
        };
        static readonly string[] PoseCues = { "STAND IN FRAME", "HOLD YOUR NOSE", "WRIST AT MID HEIGHT" };
        GUIStyle setupZoneLabel, countdownLabel, poseCueLabel;
        Texture2D poseAtlas;
        bool loadedPoseAtlas;

        internal void DrawSetupPreview(Rect area, bool showRoles, int ready, int seconds,
            int present, int poseIssues, SojuphantRole soloRole)
        {
            if (!showPreview || !HasLiveFrame) return;
            GUI.DrawTexture(area, Texture2D.blackTexture);
            var content = new Rect(area.x + 12, area.y + 12, Mathf.Max(1, area.width - 24), Mathf.Max(1, area.height - 24));
            DrawFittedPreview(content, showRoles, ready, seconds, present, poseIssues, (int)soloRole);
        }

        void DrawFittedPreview(Rect content, bool showRoles, int ready, int seconds,
            int present = -1, int poseIssues = 0, int soloRole = -1)
        {
            float scale = Mathf.Min(content.width / texture.width, content.height / texture.height);
            var size = new Vector2(texture.width, texture.height) * scale;
            var image = new Rect(content.center - size / 2, size);
            GUI.DrawTexture(image, texture);
            bool guiding = soloRole >= 0;
            if (!showRoles && !guiding) return;

            if (setupZoneLabel == null)
                setupZoneLabel = new GUIStyle(GUI.skin.label)
                { font = SojuphantTypography.Display, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal };
            setupZoneLabel.fontSize = Mathf.Clamp((int)(image.width / 36), 12, 22);
            float band = setupZoneLabel.fontSize + 16;
            int count = showRoles ? 3 : 1;
            float zoneWidth = image.width / count;
            Color color = GUI.color;
            for (int zone = 0; zone < count; zone++)
            {
                int atlasIndex = showRoles ? zone : 2 - soloRole;
                int flag = 1 << (2 - atlasIndex);
                float left = image.x + zone * zoneWidth;
                if (zone > 0)
                {
                    GUI.color = new Color(1, 1, 1, .45f);
                    GUI.DrawTexture(new Rect(left, image.y, 1, image.height), Texture2D.whiteTexture);
                }

                bool inFrame = (present & flag) != 0;
                bool needsPose = (poseIssues & flag) != 0;
                bool positioned = (ready & flag) != 0 && (!guiding || !needsPose);
                GUI.color = positioned ? RoleColors[atlasIndex] : new Color(.09f, .14f, .20f, .95f);
                var heading = new Rect(left + 1, image.y + 1, zoneWidth - 2, band);
                GUI.DrawTexture(heading, Texture2D.whiteTexture);
                GUI.color = color;
                setupZoneLabel.normal.textColor = positioned ? new Color(.04f, .10f, .14f) : RoleColors[atlasIndex];
                string role = showRoles ? controller && controller.simplifiedTeamControls && atlasIndex == 1 ? "P2 Steerer" : SetupZones[atlasIndex]
                    : controller ? controller.RoleDisplayName((SojuphantRole)soloRole) : ((SojuphantRole)soloRole).ToString();
                GUI.Label(heading, !guiding && !inFrame ? $"P{3 - atlasIndex} Missing" : role, setupZoneLabel);
                if (guiding)
                {
                    var zoneRect = new Rect(left, image.y + band, zoneWidth, Mathf.Max(1, image.height - band));
                    DrawPoseGuide(zoneRect, atlasIndex, inFrame, needsPose, seconds > 0);
                }
            }
            if (seconds > 0)
            {
                if (countdownLabel == null)
                    countdownLabel = new GUIStyle(GUI.skin.label)
                    { font = SojuphantTypography.Display, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal };
                countdownLabel.fontSize = Mathf.Clamp((int)(image.height * .13f), 24, 64);
                float height = countdownLabel.fontSize + 14;
                var timer = new Rect(image.center.x - height / 2, image.y + band + 8, height, height);
                GUI.color = new Color(.08f, .12f, .15f, .92f);
                GUI.DrawTexture(timer, Texture2D.whiteTexture);
                GUI.color = color;
                GUI.Label(timer, seconds.ToString(), countdownLabel);
            }
            GUI.color = color;
        }

        void DrawPoseGuide(Rect zone, int atlasIndex, bool inFrame, bool needsPose, bool counting)
        {
            if (!loadedPoseAtlas)
            {
                poseAtlas = Resources.Load<Texture2D>("SojuphantCalibrationPoses");
                loadedPoseAtlas = true;
            }
            var color = GUI.color;
            bool relaxed = controller && controller.simplifiedTeamControls;
            if (poseAtlas)
            {
                bool upperBody = controller && controller.upperBodyOnly;
                // Crop the transparent margin and lower body so the face and hand pose read clearly.
                float cropWidth = upperBody ? .48f : 1f;
                float cropHeight = upperBody ? .62f : 1f;
                float aspect = poseAtlas.width * (cropWidth / 3) / (poseAtlas.height * cropHeight);
                float heightLimit = Mathf.Min(zone.height * .78f, zone.width * .92f / aspect);
                float figureWidth = heightLimit * aspect;
                var figure = new Rect(zone.center.x - figureWidth / 2,
                    zone.y + (zone.height - heightLimit) * .22f, figureWidth, heightLimit);
                var uv = new Rect(((relaxed ? 0 : atlasIndex) + (1 - cropWidth) / 2) / 3,
                    1 - cropHeight, cropWidth / 3, cropHeight);
                GUI.color = new Color(1, 1, 1, !inFrame || needsPose ? .65f : .25f);
                GUI.DrawTextureWithTexCoords(figure, poseAtlas, uv);
            }
            if (poseCueLabel == null)
                poseCueLabel = new GUIStyle(GUI.skin.label)
                { font = SojuphantTypography.Body, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal, wordWrap = true };
            poseCueLabel.fontSize = Mathf.Clamp((int)(zone.width / 13), 12, 18);
            poseCueLabel.normal.textColor = !inFrame ? new Color(1, .73f, .56f)
                : needsPose ? Color.white : RoleColors[atlasIndex];
            string caption = !inFrame ? "PLAYER MISSING"
                : needsPose ? "MATCH THE POSE\n" + (relaxed ? "LOOK STRAIGHT · ARMS RELAXED" : PoseCues[atlasIndex])
                : counting ? "HOLD STILL" : "READY";
            float height = poseCueLabel.fontSize * 2 + 8;
            var cue = new Rect(zone.x + 5, zone.yMax - height - 6, Mathf.Max(1, zone.width - 10), height);
            GUI.color = new Color(.04f, .08f, .12f, .92f);
            GUI.DrawTexture(cue, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.Label(cue, caption, poseCueLabel);
        }

        public void DrawInline(float width, bool showImage = true)
        {
            if (!showPreview) return;
            if (showImage) DrawImage(width);
            string status = HasLiveFrame ? $"Live camera · {texture.width} × {texture.height}" : Status;
            GUILayout.Label(status, new GUIStyle(GUI.skin.label) { wordWrap = true }, GUILayout.MaxWidth(width));
            if (!controller || controller.inputMode != InputMode.Camera) return;

            bool busy = State == DigiPhantCameraState.RequestingPermission || State == DigiPhantCameraState.Connecting;
            if (busy)
            {
                if (GUILayout.Button("Cancel camera connection")) StopPreview();
                return;
            }

            if (Application.platform == RuntimePlatform.OSXEditor)
            {
                if (devices.Length > 0)
                {
                    int selected = Array.FindIndex(devices, item => item.id == selectedDevice) + 1;
                    GUILayout.Label(selected == 0 ? "Camera · Automatic (built-in preferred)" : "Camera · " + devices[selected - 1].name);
                    if (GUILayout.Button("Choose next camera"))
                    {
                        selected = (selected + 1) % (devices.Length + 1);
                        selectedDevice = selected == 0 ? "" : devices[selected - 1].id;
                    }
                }
                if (State == DigiPhantCameraState.PermissionDenied && GUILayout.Button("Open Camera Settings"))
                    Application.OpenURL(CameraSettings);
            }
            else
            {
                GUILayout.Label("Camera index " + cameraIndex);
                if (GUILayout.Button("Try next camera index")) cameraIndex = (cameraIndex + 1) % 9;
            }
            if (GUILayout.Button(State == DigiPhantCameraState.Connected ? "Reconnect camera"
                : State == DigiPhantCameraState.Disconnected ? "Enable Camera" : "Retry camera")) BeginPreview();
            if (State == DigiPhantCameraState.Connected && GUILayout.Button("Disconnect camera")) StopPreview();
        }

        void OnGUI()
        {
            if (!showPreview || (controller && controller.showControls)) return;
            float width = Mathf.Clamp(Screen.width * .27f, 180, 350);
            GUILayout.BeginArea(new Rect(Screen.width - width - 12, 12, width, Screen.height - 24), GUI.skin.box);
            DrawInline(width - 20);
            GUILayout.EndArea();
        }
    }
}
