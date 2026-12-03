# Sojuphant vision and game UI integration

This is the handoff for merging Sojuphant's working camera and gesture system
with a teammate's Unity game screen. Use the teammate's screen as the
presentation layer and keep this branch's vision and role pipeline behind it.
For a working reference, open
[`Assets/DigiPhant/Scenes/DigiPhant.unity`](Assets/DigiPhant/Scenes/DigiPhant.unity)
in Unity **6000.6.10f1** (URP 17.6.0). The branch is `obstacle-course`.

## Get the reference running

1. Follow [README.md](README.md#restore-a-fresh-checkout). Use the pinned
   upstream checkout and apply **all three** patches in README order.
   `DigiPhantStarter` is a separate, ignored checkout. The bridge modifications
   are distributed as patches, and `hand_landmarker.task` is a separate download.
2. Keep `DigiPhantStarter/Tracking` beside `Assets` in the Unity project root.
   Preserve the Python virtual environment location, both models and
   `encode_recording.py`. The reference uses Python 3.14.6, MediaPipe 0.10.35
   and OpenCV 4.14.0 on Apple Silicon macOS. The macOS camera helper requires
   Xcode Command Line Tools. Restore `Assets/Elephant/` and its folder metadata
   from the pinned starter.
3. Enter **Play → Game → Manual**. Test travel, trunk and **Simulate drink
   gesture**. Then use **Solo Camera**, choose a role, and click **Enable Camera**.
   Approve **DigiPhant Camera** in the macOS prompt when asked.
4. Test the unmodified reference before merging, so camera setup and scene
   integration can be diagnosed independently.

## Merge into the teammate's scene

1. Keep the teammate's scene, Canvas, art, HUD and scene composition. If the
   teammate's work is a separate Unity project, bring over
   `Assets/DigiPhant/Runtime/` with its `.meta` files plus the root
   `CameraSupport/` and `Patches/` folders. If both branches already have
   DigiPhant, merge the existing scripts and preserve their GUIDs. Duplicate
   classes or metadata GUIDs will break Unity imports. Bring the pose guide
   textures in `Assets/DigiPhant/Resources/` if the new UI will reuse them.
2. Keep **one** active `DigiPhantController` and `DigiPhantLocomotion` on the
   controller object (named **DigiPhant Controls** in the reference). Enable
   **Enable Sojuphant** on the controller. It creates and binds
   `SojuphantRoles` in Play, alongside the optional camera preview, recording,
   and scenery fade components. Resolve these runtime components after scene
   startup, or assign them through the UI bootstrap after initialization.
3. Copy the elephant rig and control bindings from the reference if the
   destination has no vision-ready rig. Bind `travelRoot`, `elephantAnimator`,
   `animationMotionRoot`, clips and `followCamera` in the Inspector. Preserve
   the existing parent-child hierarchy and the configured `Trunk curl` and
   `Head turn` bone mappings. `travelRoot` is the world-motion parent, the
   animator owns the gait, and the controller overlays gestures after
   evaluating locomotion. The enabled CharacterController handles solid
   colliders. Avoid a second movement script or vendor keyboard controller on
   the same elephant.
4. First connect the new UI as a read-only observer of the working pipeline.
   Then replace the reference IMGUI controls with the teammate's Canvas/UI.
   The authoritative input loop is `DigiPhantController.LateUpdate`:
   **poll bridge → calibration → role sampling → locomotion and rig pose →
   drink feedback**. Keep that order. Do not call `ApplyControls` a second
   time from the UI or start another bridge.
5. Set `DigiPhantController.showControls = false` for the replacement HUD.
   There are three presentation details to wire explicitly:
   - The built-in camera preview has a standalone `OnGUI` panel when
     `showControls` is false. Suppress that rendering when using a Canvas
     preview. Keep the preview receiver and lifecycle enabled; `showPreview`
     controls drawing, and `PreviewTexture` remains the Canvas image source.
   - `LateUpdate` writes `Camera.main.rect`. Move the viewport assignment to
     the new presentation layer if the teammate's screen uses a split view
     or non-full-screen camera. Tag the intended game camera **MainCamera**,
     and wire `followCamera` separately.
   - The reference Three Player auto-countdown is gated by the reference
     wizard state (`modeConfirmed`, `cameraSettings`, the verified role setup
     and a live preview). Hiding IMGUI alone does not replace the wizard.
     Extract an explicit “setup confirmed” action for the custom UI or keep
     the reference setup temporarily. Reuse the group readiness and
     `UpdateGroupCalibration` logic in the controller, including the
     countdown, dropout tolerance and final capture checks.
6. If the teammate's camera does its own following, choose one source of
   camera movement. The reference follow keeps its offset, and
   `SojuphantCameraFade` handles Savannah decorative occluders. It scans the
   named Savannah roots and URP Lit renderers. A different environment
   needs its own occluder configuration. Savannah is a reference test course
   and is not required for pose detection or gesture input.
7. Use the existing virtual drink event as the bridge to the teammate's
   game rules or visual feedback. Without its gameplay subscriber, the
   reference plays an additive head dip and a bottom-up **DRINK!!!** fill.
   With the subscriber, accepted sips have the corresponding **CHEERS!** cue. Put the new graphic behind the
   same event and remove the old draw call if the new graphic replaces it,
   so the drink is announced once.

## UI and gameplay bindings

| Role or UI action | Source or existing API |
| --- | --- |
| Mode and solo/hybrid role | `SojuphantRoles.Configure(SojuphantMode, SojuphantRole)` |
| Framing | `DigiPhantController.SetUpperBodyOnly(bool)` |
| Camera connection | `DigiPhantCameraPreview.BeginPreview()`, `StopPreview()`, `State`, `Status`, `HasLiveFrame` |
| Mirrored camera image | `DigiPhantCameraPreview.PreviewTexture` directly in a `RawImage` with aspect fit |
| Neutral pose | `BeginCalibrationCountdown`, `CancelCalibrationCountdown`, `CalibrationPending`, `IsCalibrated` on the controller |
| Group reassignment | `DigiPhantController.ReassignPeople()` |
| Per-role live tracking | `DigiPhantController.IsTracked(slot, now)`, using Unity realtime seconds |
| Navigation | `SojuphantRoles.Forward`, `Steering`, `NavigationPosition`, `ActiveNavigatorHand`; `DigiPhantLocomotion.CurrentSpeed` and `MovementBlockReason` |
| Trunk | `SojuphantRoles.TrunkActive`, `TrunkTarget`, `TrunkPosition`, `TrunkLowered` |
| Drink gesture | Subscribe to `SojuphantRoles.DrinkRequested`; unsubscribe on disable |
| Manual testing | `SetManualNavigation`, `SetManualTrunk`, `RequestManualDrink`, `StopNavigation` on the role component |
| Recording | `DigiPhantRecording.BeginRecording()`, `StopRecording()`, `IsRecording`, `Status` |

`Forward`, `Steering` and trunk targets are signed normalized inputs. The
locomotion component maps travel to world speed and the controller maps trunk
input to the rig. `DrinkRequested` is a discrete virtual gesture attempt.
Keep game-side rules such as stations, scoring or any accepted consumption in
a separate subscriber. The reference scene now includes an optional `SojuphantGame` subscriber
that evaluates station requirements. Keep that subscriber and its HUD out
of a vision-only merge when the destination has its own game rules.

## Vision pipeline and role behavior

- **Capture and permission.** Unity requests a connection through
  [`DigiPhantCameraPreview.cs`](Assets/DigiPhant/Runtime/DigiPhantCameraPreview.cs).
  On macOS, [`CameraSupport/`](CameraSupport) builds and starts a locally
  signed `DigiPhant Camera` helper via Launch Services. AVFoundation
  authorizes that app identity, which supervises the Python child. Running
  Python directly from Unity Hub changes macOS permission attribution and
  caused the original camera failures. The bridge uses its own
  authorization preflight, OpenCV's AVFoundation backend, and a reserved
  command port before capture. Manual mode and Play exit release the bridge.
- **Models.** `DigiPhantStarter/Tracking/bridge.py` reads one camera.
  The full Pose Landmarker runs in VIDEO mode with up to four poses. The
  float16 Hand Landmarker uses the same frames at a reduced cadence, with
  up to six hands. The bridge adds a cropped pose pass in missing three-player
  lanes, maps recovered points back to the full frame and rejects nearby
  duplicates. `hand_controls.py` matches hands to anatomical pose wrists,
  rejecting ambiguous candidates. Visibility, presence, assignment and
  freshness checks are distinct. A skeleton in the preview does not guarantee
  that a role received usable input.
- **Coordinates.** Inference and geometry use unmirrored coordinates. Python
  mirrors the annotated preview once. The on-screen Three Player order is
  **left P3 Drinker, center P2 Trunk, right P1 Navigator**. Keep that order
  in a replacement HUD, and do not mirror the Unity texture a second time.
- **Modes.** Manual uses UI inputs only. Solo Camera sends one tracked
  person to the selected role. Hybrid uses one camera role with two manual
  roles. Three Player assigns roles by lane, suspends a contested lane,
  and locks group setup after the first frame with three usable occupants.
  Legacy keeps the original pose-only DigiPhant mapping.
- **Navigator.** The default input is shoulder- or torso-relative wrist
  height compared with a calibrated neutral. The active wrist is fixed
  during calibration. Height above neutral drives forward travel and height
  below drives slower reverse. Head roll drives steering independently.
  In Three Player a short dropout can bridge the last valid command, which
  decays to zero over 0.20 seconds. Long wrist loss requires returning that
  wrist to neutral. Experimental finger travel is optional.
- **Trunk.** Holding the nose with either hand enables the role. The
  opposite arm is optional. Mouth, eyes, nose and the calibrated
  nose-holding wrist give confidence-weighted vertical displacement relative
  to the shoulder line. Separate upward/downward gains and a dead zone
  map small movements to the trunk. Brief occlusion is tolerated and release
  eases the trunk to neutral.
- **Drinker.** A hand approaches the mouth with a loose grip, or enters directly
  within 0.25 shoulder widths and holds for about 0.18 seconds. The direct
  path can accept an open hand. A cooldown and rearm state prevent
  repeated events from held gestures or brief occlusion. No drink event
  is synthesized from missing frames.
- **Calibration and diagnostics.** Group setup waits for three usable roles,
  then shows a five-second countdown. Reassignment or a detected occupant
  change can invalidate the neutral. `recalibrationSensitivity` and
  `recalibrateOnRoleChange` live on the controller. Role input thresholds
  are on [`SojuphantGestureSettings.cs`](Assets/DigiPhant/Runtime/SojuphantGestureSettings.cs).
  **Live pose debug** shows raw Y, normalized controls, active hand,
  confidence, trunk landmark deltas and drink state. During capture,
  **MATCH THE POSE** and **PLAYER MISSING** distinguish two common setup
  failures in the reference preview.

## Loopback wire protocol

Keep ports and wire format if replacing only the Unity presentation. These
are relative to `DigiPhantController.port`, which defaults to 5055.

| Socket | Direction | Data |
| --- | --- | --- |
| 5055 | Python → Unity | JSON pose snapshots, `version: 1`, managed `session`, `performerCount`, `upperBodyOnly`, `people` |
| 5056 | Unity → Python | JSON commands for count, framing, reset, `roleSetup`, HD preview and recalibration sensitivity |
| 5057 | Python → Unity | Annotated mirrored JPEG, or negotiated HD chunks |

Each person has a 1-based `slot`. The legacy `values` and `confidence`
arrays have six entries in this order: left wrist height, right wrist height,
left foot lift, right foot lift, lean, arm spread. `handProtocol: 1` adds
per-person `headRoll`, `wristImageY`, `hands`, `trunkHeights`, and
`noseHolds`. `mouth` is the optional pose-only distance/confidence fallback.
Three Player snapshots echo the current role setup, lane masks, role revision
and detection/recovery counts. Unity checks the managed session and source
port to avoid reading stale bridge instances.

The HD JPEG target is up to 640×480 at the source aspect ratio, with a
56,000-byte frame cap. Each datagram has the 12-byte big-endian header
`SJP1`, frame sequence (uint32), chunk index (uint16), chunk count (uint16).
Only complete frames are decoded. Use Unity's `PreviewTexture` instead of
adding a second preview receiver. Recording captures the Game view and
exports via Python. Test that the teammate's Canvas and camera feed appear
in a short MP4. The capture requires a live preview and a valid neutral
when that role uses calibration.

## Handoff checks

- Unity menu **DigiPhant → Validate Camera Connection** and
  **DigiPhant → Validate Sojuphant**. Run the locomotion validator and both
  Savannah validators if shipping the reference scene/course.
- Python regression suite:
  `DigiPhantStarter/Tracking/.venv/bin/python -m unittest discover -s DigiPhantStarter/Tracking -p 'test*.py'`.
- Smoke test **Manual → Solo Navigator → Solo Trunk → Hybrid Drinker →
  Three Player**. Verify loss and reacquisition, role overlap, auto-countdown,
  correct left/right orientation, one drink announcement, and a short
  recording. Synthetic tests cover the transport and routing. The merged
  screen still needs a real three-person camera and recording test.
- Preserve `.meta` files alongside any moved assets. Keep model downloads,
  virtual environments, `Library/`, `DigiPhantStarter/`, and recordings out
  of the main Git repository.

See [DIGIPHANT_SETUP.md](DIGIPHANT_SETUP.md) for operational troubleshooting
and [SOJUPHANT_DESIGN.md](SOJUPHANT_DESIGN.md) for the future station design.
