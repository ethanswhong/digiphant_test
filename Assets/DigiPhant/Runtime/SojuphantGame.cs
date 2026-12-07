using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DigiPhant
{
    [DefaultExecutionOrder(150)]
    public sealed class SojuphantGame : MonoBehaviour
    {
        internal const string CheersMessage = "CHEERS!";
        public DigiPhantController controller;
        public SojuphantStation[] stations = Array.Empty<SojuphantStation>();
        public Transform finish;
        [Min(.1f)] public float finishHalfWidth = 3;
        [Range(-1, 0)] public float loweredThreshold = -.42f;
        [Min(0)] public float trunkGrace = .4f;
        [Min(0)] public float maximumSipSpeed = .9f;
        public bool showGameplayDebug;
        [SerializeField] AudioClip cheersClip;

        public int Drinks { get; private set; }
        public int TotalStations => stations.Length;
        public bool Finished { get; private set; }
        public float Elapsed => startedAt < 0 ? 0 : Mathf.Max(0, clock - startedAt);
        public float Tipsiness => debugTipsiness >= 0 ? debugTipsiness : Drinks / (float)Mathf.Max(1, TotalStations);
        public SojuphantStation Nearby { get; private set; }
        public bool TrunkReady { get; private set; }
        public bool AutomaticSip => controller && controller.simplifiedTeamControls;
        public bool SipInProgress => poseAction == PoseAction.Sip;
        public bool StumbleInProgress => poseAction == PoseAction.Stumble;
        public bool IsSettled => locomotion && Mathf.Abs(locomotion.CurrentSpeed) <= maximumSipSpeed;
        public string Feedback { get; private set; }
        public float FeedbackRemaining => feedbackUntil - clock;
        public string ExportedPath { get; private set; }

        SojuphantRoles roles;
        DigiPhantLocomotion locomotion;
        SojuphantPerformance performance;
        AudioSource audioSource;
        AudioClip generatedCheers;
        float clock, startedAt, lowerUntil, feedbackUntil, debugTipsiness = -1;
        Vector3 previousPosition, startingPosition;
        RunLog log;
        readonly Dictionary<SojuphantStation, float> firstApproaches = new Dictionary<SojuphantStation, float>();
        bool initialLocomotion;
        enum PoseAction { None, Sip, Stumble }
        PoseAction poseAction;
        float poseUntil;

        [Serializable] class RunEvent
        {
            public string type, stationId, beverage, reason;
            public float elapsedSeconds, stationSeconds;
        }

        [Serializable] class RunLog
        {
            public string id, startedUtc, finishedUtc, exportedUtc, outcome, inputMode;
            public int drinks, totalStations;
            public bool debugUsed;
            public float elapsedSeconds;
            public List<string> completedStationIds = new List<string>();
            public List<RunEvent> events = new List<RunEvent>();
        }

        void Start()
        {
            if (!controller || !finish || stations.Length == 0) { enabled = false; return; }
            locomotion = controller.GetComponent<DigiPhantLocomotion>();
            roles = controller.GetComponent<SojuphantRoles>();
            if (!roles || !locomotion || !locomotion.Initialise()) { enabled = false; return; }
            initialLocomotion = locomotion.enableLocomotion;
            controller.SetGameDrinkFeedback(true);
            roles.DrinkRequested += OnDrink;
            performance = new SojuphantPerformance(locomotion, controller);
            foreach (var station in stations)
            {
                station.ConfigureFont(SojuphantTypography.Display);
                if (!AutomaticSip) continue;
                station.EnsureWellBarrier();
                station.EnableServingEffects();
            }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            if (!cheersClip) generatedCheers = MakeCheers();
            StartRun(Time.realtimeSinceStartup, locomotion.travelRoot.position);
        }

        internal void StartRun(float now, Vector3 position)
        {
            clock = now;
            startedAt = -1;
            Drinks = 0;
            Finished = TrunkReady = false;
            poseAction = PoseAction.None;
            poseUntil = 0;
            Nearby = null;
            lowerUntil = feedbackUntil = -1;
            debugTipsiness = -1;
            Feedback = ExportedPath = null;
            previousPosition = startingPosition = position;
            firstApproaches.Clear();
            foreach (var station in stations) station.ResetStation();
            log = new RunLog { id = Guid.NewGuid().ToString("N"), startedUtc = DateTime.UtcNow.ToString("O"),
                totalStations = TotalStations };
            AddEvent("session_start");
        }

        void LateUpdate()
        {
            if (log == null) return;
            float now = Time.realtimeSinceStartup;
            if (!Finished)
                Tick(now, locomotion.travelRoot.position, roles.TrunkActive, roles.TrunkPosition);
            performance.Update(now);
            if (!Finished) UpdatePoseAction(now);
        }

        internal void Tick(float now, Vector3 position, bool trunkActive, float trunkPosition)
        {
            if (Finished) return;
            clock = now;
            if (startedAt < 0 && (position - startingPosition).sqrMagnitude > .0225f) BeginTimer();
            if (CrossesFinish(previousPosition, position))
            {
                Complete(now);
                return;
            }
            previousPosition = position;
            UpdateInteraction(position, trunkActive, trunkPosition);
        }

        internal void UpdateInteraction(Vector3 position, bool trunkActive, float trunkPosition)
        {
            SojuphantStation closest = null, completed = null;
            float distance = float.PositiveInfinity, completedDistance = distance;
            foreach (var station in stations)
            {
                float square = station.DistanceSquared(position);
                if (square > station.radius * station.radius) continue;
                if (!station.Consumed && square < distance) { closest = station; distance = square; }
                if (station.Consumed && square < completedDistance) { completed = station; completedDistance = square; }
            }
            if (!closest) closest = completed;
            if (closest != Nearby)
            {
                Nearby = closest;
                lowerUntil = -1;
                if (Nearby && !Nearby.Consumed)
                {
                    if (!firstApproaches.ContainsKey(Nearby)) firstApproaches.Add(Nearby, Elapsed);
                    AddEvent("station_approach", Nearby);
                }
            }

            if (Nearby && !Nearby.Consumed && trunkActive && trunkPosition <= loweredThreshold)
                lowerUntil = clock + trunkGrace;
            TrunkReady = Nearby && !Nearby.Consumed && (AutomaticSip || clock <= lowerUntil);
            foreach (var station in stations)
                station.SetVisualState(station == Nearby, station == Nearby && TrunkReady);
        }

        internal void DebugAttempt()
        {
            if (log == null || Finished) return;
            log.debugUsed = true;
            OnDrink();
        }

        internal void DebugFinish()
        {
            if (log == null || Finished) return;
            log.debugUsed = true;
            AddEvent("debug_finish");
            Complete(Time.realtimeSinceStartup);
        }

        internal void PracticeNextStation()
        {
            if (log == null || Finished || !locomotion || !showGameplayDebug) return;
            foreach (var station in stations)
            {
                if (station.Consumed) continue;
                var target = station.transform.TransformPoint(station.practiceOffset);
                target.y = locomotion.TravelOrigin.y;
                roles.StopNavigation();
                locomotion.travelRoot.position = previousPosition = target;
                Physics.SyncTransforms();
                log.debugUsed = true;
                BeginTimer();
                AddEvent("debug_station_warp", station);
                return;
            }
        }

        void OnDrink()
        {
            if (log == null || Finished) return;
            clock = Time.realtimeSinceStartup;
            UpdateInteraction(locomotion.travelRoot.position, roles.TrunkActive, roles.TrunkPosition);
            AttemptDrink(Mathf.Abs(locomotion.CurrentSpeed));
        }

        internal bool AttemptDrink(float speed)
        {
            if (Finished || poseAction != PoseAction.None) return false;
            string reason = !Nearby ? "outside_station" : Nearby.Consumed ? "already_consumed"
                : !AutomaticSip && speed > maximumSipSpeed ? "moving_too_fast" : !TrunkReady ? "lower_trunk" : null;
            if (reason != null)
            {
                AddEvent("drink_failed", Nearby, reason);
                Feedback = reason == "outside_station" ? "Go to a drinking well to sip"
                    : reason == "already_consumed" ? "Already served"
                    : reason == "moving_too_fast" ? "Slow down to take a sip" : "Lower the trunk first";
                feedbackUntil = clock + (reason == "outside_station" ? 2.5f : 1.3f);
                return false;
            }

            BeginTimer();
            if (!Nearby.Consume()) return false;
            Drinks++;
            log.completedStationIds.Add(Nearby.stationId);
            firstApproaches.TryGetValue(Nearby, out float entered);
            AddEvent("drink_success", Nearby, stationSeconds: Mathf.Max(0, Elapsed - entered));
            if (AutomaticSip && performance != null)
            {
                Vector3 target = Nearby.SipPointFor(locomotion.travelRoot.position);
                roles.StopNavigation();
                locomotion.StopAnimation();
                controller.SetGamePoseLocked(true);
                performance.BeginSip(clock, target);
                Nearby.BeginDrain(target);
                poseAction = PoseAction.Sip;
                poseUntil = clock + SojuphantPerformance.SipSeconds;
            }
            Feedback = CheersMessage;
            feedbackUntil = clock + 1.2f;
            if (controller) controller.PlayAcceptedDrink();
            if (audioSource) audioSource.PlayOneShot(cheersClip ? cheersClip : generatedCheers, .52f);
            TrunkReady = false;
            lowerUntil = -1;
            return true;
        }

        void UpdatePoseAction(float now)
        {
            if (poseAction == PoseAction.None || now < poseUntil) return;
            if (poseAction == PoseAction.Sip && Drinks == 3)
            {
                performance.BeginStumble(now);
                poseAction = PoseAction.Stumble;
                poseUntil = now + SojuphantPerformance.StumbleSeconds;
                Feedback = "A little tipsy!";
                feedbackUntil = now + SojuphantPerformance.StumbleSeconds;
                AddEvent("third_drink_stumble");
                return;
            }
            performance.ResetPose();
            controller.SetGamePoseLocked(false);
            poseAction = PoseAction.None;
        }

        internal bool CrossesFinish(Vector3 previous, Vector3 current)
        {
            if (!finish) return false;
            var a = finish.InverseTransformPoint(previous);
            var b = finish.InverseTransformPoint(current);
            if (a.z >= 0 || b.z < 0) return false;
            float lateral = Mathf.Lerp(a.x, b.x, -a.z / (b.z - a.z));
            return Mathf.Abs(lateral) <= finishHalfWidth;
        }

        internal void Complete(float now)
        {
            if (Finished) return;
            clock = now;
            BeginTimer();
            Finished = true;
            TrunkReady = false;
            poseAction = PoseAction.None;
            Nearby = null;
            log.finishedUtc = DateTime.UtcNow.ToString("O");
            AddEvent("finish");
            if (roles) roles.StopNavigation();
            if (locomotion)
            {
                locomotion.StopAnimation();
                locomotion.enableLocomotion = false;
            }
            if (controller) controller.SetGamePoseLocked(true);
            performance?.BeginFinish(now, Drinks > 0 || debugTipsiness > 0);
            if (Application.isPlaying) ExportRun("finished");
        }

        public void Restart()
        {
            if (log == null || !locomotion) return;
            if (!Finished) { clock = Time.realtimeSinceStartup; ExportRun("restarted"); }
            performance?.ResetRun();
            controller.SetGamePoseLocked(false);
            locomotion.enableLocomotion = initialLocomotion;
            roles.ResetGameplayInputs();
            locomotion.ResetPosition();
            StartRun(Time.realtimeSinceStartup, locomotion.travelRoot.position);
        }

        internal float DebugTipsiness
        {
            get => debugTipsiness;
            set
            {
                debugTipsiness = Mathf.Clamp(value, -1, 1);
                if (log != null && debugTipsiness >= 0) log.debugUsed = true;
            }
        }

        internal string SessionJson(string outcome)
        {
            log.outcome = outcome;
            log.exportedUtc = DateTime.UtcNow.ToString("O");
            log.drinks = Drinks;
            log.elapsedSeconds = Elapsed;
            log.inputMode = roles ? roles.Mode.ToString() : "Simulation";
            return JsonUtility.ToJson(log, true);
        }

        void BeginTimer()
        {
            if (startedAt >= 0) return;
            startedAt = clock;
            AddEvent("gameplay_start");
        }

        void AddEvent(string type, SojuphantStation station = null, string reason = null, float stationSeconds = 0)
        {
            log.events.Add(new RunEvent { type = type, stationId = station ? station.stationId : "",
                beverage = station ? station.beverage : "", reason = reason ?? "", elapsedSeconds = Elapsed,
                stationSeconds = stationSeconds });
        }

        void ExportRun(string outcome)
        {
            if (ExportedPath != null || log == null) return;
            try
            {
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Recordings/SojuphantSessions"));
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, log.id + ".json");
                File.WriteAllText(path + ".tmp", SessionJson(outcome));
                File.Move(path + ".tmp", path);
                ExportedPath = path;
            }
            catch (IOException error) { Debug.LogWarning($"Sojuphant session could not be saved: {error.Message}"); }
            catch (UnauthorizedAccessException error) { Debug.LogWarning($"Sojuphant session path is unavailable: {error.Message}"); }
        }

        void OnDisable()
        {
            if (roles) roles.DrinkRequested -= OnDrink;
            if (Application.isPlaying && log != null)
            {
                if (!Finished) clock = Time.realtimeSinceStartup;
                ExportRun(Finished ? "finished" : "stopped");
            }
            performance?.Dispose();
            performance = null;
            if (controller) { controller.SetGamePoseLocked(false); controller.SetGameDrinkFeedback(false); }
            if (locomotion && log != null) locomotion.enableLocomotion = initialLocomotion;
            if (generatedCheers) Destroy(generatedCheers);
        }

        static AudioClip MakeCheers()
        {
            const int rate = 22050;
            var samples = new float[rate / 2];
            float[] notes = { 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < samples.Length; i++)
            for (int note = 0; note < notes.Length; note++)
            {
                float age = i / (float)rate - note * .073f;
                if (age < 0) continue;
                float envelope = Mathf.Min(1, age * 170) * Mathf.Exp(-age * 13);
                samples[i] += .28f * envelope * (Mathf.Sin(age * notes[note] * 2 * Mathf.PI)
                    + .16f * Mathf.Sin(age * notes[note] * 4 * Mathf.PI));
            }
            var clip = AudioClip.Create("Original Sojuphant cheers", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
