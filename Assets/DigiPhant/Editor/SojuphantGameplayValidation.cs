using System;
using System.Linq;
using StudentStarter.Savannah;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DigiPhant.Editor
{
    public static class SojuphantGameplayValidation
    {
        [MenuItem("DigiPhant/Validate Sojuphant Gameplay")]
        public static void Run() => Run(DigiPhantSetup.ScenePath);

        internal static void Run(string scenePath)
        {
            var original = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene(scenePath);
            try
            {
                void Check(bool pass, string message) { if (!pass) throw new InvalidOperationException(message); }
                var game = Object.FindAnyObjectByType<SojuphantGame>();
                var course = scene.GetRootGameObjects().Single(o => o.name == SavannahCourseGenerator.RootName);
                Check(game && game.finish && game.stations.Length == 4, "Gameplay scene is incomplete");
                Check(game.stations.Select(s => s.stationId).Distinct().Count() == 4
                    && game.stations.Select(s => s.beverage).Distinct().Count() == 3, "Beverages or station IDs are missing");
                var walls = game.GetComponentsInChildren<Collider>();
                Check(walls.Length == game.stations.Length * 16 && walls.All(wall =>
                    wall is BoxCollider && wall.transform.parent.name == SojuphantStation.WellBarrierName),
                    "Only the solid well rings should contribute station collisions");
                var controller = game.controller;
                var loco = controller.GetComponent<DigiPhantLocomotion>();
                Check(loco && loco.Initialise(), "Missing rig and travel bindings");
                Vector3 origin = loco.travelRoot.position;
                Vector3[] route = SavannahCourseGenerator.Route.Select(course.transform.TransformPoint).ToArray();
                int baseMap = Shader.PropertyToID("_BaseMap");
                var signProperties = new MaterialPropertyBlock();
                foreach (var station in game.stations)
                {
                    Vector3 center = station.transform.position;
                    Check(station.liquid && station.indicator && station.signText
                        && station.signText.text.Contains(station.beverage.ToUpperInvariant()),
                        $"Station visuals missing: {station.stationId}");
                    if (station.signArtwork)
                        Check(station.servedSign && station.signArtwork.sharedMaterial.GetTexture(baseMap)
                            && !station.signText.GetComponent<MeshRenderer>().enabled, "Illustrated sign is incomplete");
                    Check(PrefabUtility.IsPartOfPrefabInstance(station), "Station is not a reusable prefab instance");
                    float best = float.PositiveInfinity;
                    Vector3 approach = origin;
                    for (int i = 1; i < route.Length; i++)
                    {
                        Vector3 span = route[i] - route[i - 1];
                        float t = Mathf.Clamp01(Vector3.Dot(center - route[i - 1], span) / span.sqrMagnitude);
                        Vector3 point = route[i - 1] + span * t;
                        float distance = station.DistanceSquared(point);
                        if (distance >= best) continue;
                        best = distance;
                        approach = point;
                    }
                    Check(best < station.radius * station.radius && best > 3.6f * 3.6f
                        && Vector3.Distance(origin, approach) < loco.stageRadius,
                        $"Unreachable or encroaching station: {station.stationId}");
                }

                foreach (var station in game.stations)
                {
                    Vector3 position = station.transform.TransformPoint(station.practiceOffset);
                    position.y = origin.y;
                    Vector3 direction = station.transform.position - position;
                    direction.y = 0;
                    loco.travelRoot.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
                    Physics.SyncTransforms();
                    loco.testForward = loco.runThreshold;
                    bool stopped = false;
                    for (int frame = 0; frame < 90; frame++)
                    {
                        loco.Evaluate(frame * .05f, .05f);
                        if (loco.MovementBlockReason != "Obstacle collision") continue;
                        stopped = true;
                        break;
                    }
                    float distance = Mathf.Sqrt(station.DistanceSquared(loco.travelRoot.position));
                    Check(stopped && distance > 1.35f && distance < station.radius,
                        $"The elephant did not stop outside the well within sip range: {station.stationId}, {distance:F2}");
                    loco.StopAnimation();
                    loco.StopMotion();
                }
                loco.ResetPosition();
                Debug.Log("SOJUPHANT_WELL_COLLISIONS_OK | locomotion capsule stopped outside all four wells within sip range");

                game.StartRun(0, origin);
                Check(!game.AttemptDrink(0), "An outside-zone gesture was accepted");
                Check(game.Feedback == "Go to a drinking well to sip", "The outside-zone gesture did not give directions");
                float now = 1;
                foreach (var station in game.stations)
                {
                    Vector3 position = station.transform.TransformPoint(station.practiceOffset);
                    game.Tick(now, position, false, 0);
                    Check(game.Nearby == station && game.TrunkReady && game.AttemptDrink(0) && station.Consumed
                        && !game.AttemptDrink(0), "Automatic sip or once-per-station handling failed");
                    Vector3 liquidStart = station.liquid.localPosition;
                    station.BeginDrain(station.SipPointFor(position));
                    station.AdvanceLiquid(.7f);
                    Check(station.liquid.gameObject.activeSelf && station.liquid.localPosition.y < liquidStart.y,
                        "A consumed well did not lower its liquid mesh");
                    station.AdvanceLiquid(2);
                    Check(!station.liquid.gameObject.activeSelf, "A consumed well did not fully drain");
                    if (station.signArtwork)
                    {
                        station.signArtwork.GetPropertyBlock(signProperties);
                        Check(signProperties.GetTexture(baseMap) == station.servedSign, "Served sign artwork did not change");
                    }
                    now += 1;
                }
                Check(game.Drinks == 4 && Mathf.Approximately(game.Tipsiness, 1), "Run progression did not reach full tipsiness");
                Vector3 front = game.finish.position - game.finish.forward;
                Vector3 back = game.finish.position + game.finish.forward;
                Check(!game.CrossesFinish(back, front) && !game.CrossesFinish(front + game.finish.right * 5, back + game.finish.right * 5),
                    "Wrong-way or out-of-gate completion");
                game.Tick(now, front, false, 0);
                game.Tick(now + 1, back, false, 0);
                Check(game.Finished && !game.AttemptDrink(0), "Finish failed or accepted another drink");
                string json = game.SessionJson("finished");
                Check(json.Contains("station_approach") && json.Contains("drink_success") && json.Contains("drink_failed")
                    && json.Contains("outside_station") && json.Contains("finishedUtc") && json.Contains("stationSeconds"),
                    "Missing session analytics");
                game.StartRun(now + 2, origin);
                Check(game.Drinks == 0 && game.Elapsed == 0 && !game.Finished && game.stations.All(s => !s.Consumed),
                    "New run did not reset progression");
                Check(game.stations.All(station => !station.signArtwork || !station.signArtwork.HasPropertyBlock()),
                    "New run did not restore the original sign artwork");
                game.Tick(now + 3, front, false, 0);
                game.Tick(now + 4, back, false, 0);
                Check(game.Finished && game.Drinks == 0, "Skipping all stations should still allow a finish");

                var rig = loco.elephantAnimator.transform;
                Quaternion originalRotation = rig.localRotation;
                var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                var sample = new Mesh();
                try
                {
                    using (var performance = new SojuphantPerformance(loco, controller))
                    {
                        var station = game.stations[0];
                        var visitor = station.transform.TransformPoint(station.practiceOffset);
                        visitor.y = origin.y;
                        loco.travelRoot.position = visitor;
                        var target = station.SipPointFor(visitor);
                        float restDistance = performance.TrunkTipDistance(target);
                        performance.BeginSip(-2, target);
                        performance.Update(-1.28f);
                        float closest = performance.TrunkTipDistance(target);
                        Debug.Log($"SOJUPHANT_SIP_REACH | rest {restDistance:F2} | reach {closest:F2}");
                        Check(closest < .55f, "The automatically aimed trunk could not reach the well liquid");
                        performance.ResetRun();
                        loco.ResetPosition();
                        performance.BeginFinish(0, true);
                        performance.Update(2);
                        skin.BakeMesh(sample);
                        float floor = sample.vertices.Min(point => skin.transform.TransformPoint(point).y);
                        Check(Quaternion.Angle(originalRotation, rig.localRotation) > 55
                            && floor >= loco.travelRoot.position.y + .018f, "Tipsy collapse did not tip or stay above the ground");
                        Check(rig.GetComponentsInChildren<Transform>().Count(t => t.name.EndsWith("cheek blush")) == 2,
                            "Localized blush did not attach to both cheeks");
                        performance.ResetPose();
                        Check(Quaternion.Angle(originalRotation, rig.localRotation) < .05f, "Finish pose did not reset");
                        performance.BeginFinish(3, false);
                        performance.Update(5);
                        Check(Quaternion.Angle(originalRotation, rig.localRotation) < .05f, "Sober finish collapsed");
                        performance.BeginStumble(6);
                        performance.Update(7.45f);
                        Check(Quaternion.Angle(originalRotation, rig.localRotation) > 55, "Third-drink stumble did not fall");
                        performance.Update(9);
                        Check(Quaternion.Angle(originalRotation, rig.localRotation) < .05f, "Third-drink stumble did not recover");
                    }
                }
                finally { Object.DestroyImmediate(sample); }
                Debug.Log("SOJUPHANT_GAMEPLAY_VALIDATION_OK | well rings and clearance | automatic sip reach | draining and once-only | fall recovery | finish | restart | JSON");
            }
            finally
            {
                EditorSceneManager.OpenScene(scenePath);
                if (original.Length > 0 && original.All(openScene => !string.IsNullOrEmpty(openScene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(original);
            }
        }
    }
}
