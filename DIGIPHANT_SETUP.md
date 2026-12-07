# DigiPhant setup

## This Mac and project

| Item | Setup |
| --- | --- |
| Computer | Apple Silicon (arm64), macOS 26.5.1 (25F80) |
| Unity | Installed editor 6000.6.10f1, URP 17.6.0, PC quality profile |
| Python | 3.14.6, environment at `DigiPhantStarter/Tracking/.venv` |
| Packages | MediaPipe 0.10.35, opencv-contrib-python 4.14.0.94 (cv2 reports 4.14.0), NumPy 2.5.5 |
| Camera | Built-in MacBook Pro camera preferred. In-app capture uses the DigiPhant Camera helper on macOS. |
| Starter | `https://github.com/kommanderpi/studentstarter.git` at `4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f` |
| Scene | `Assets/DigiPhant/Scenes/DigiPhant.unity`, default three performers, full body, Test sliders |

Imported `DigiPhant` and `Elephant` with their Unity metadata. The separate
DigiPhant scene uses the supplied rig, stage, mappings, locomotion, camera launcher
and recorder. `SampleScene`, its assets, the package configuration and project
settings were preserved. The vendor keyboard controller is disabled on the
DigiPhant elephant, so the project can keep the existing Input System settings.
The imported editor validator now selects Camera mode before injecting seated
tracking packets. The original left it in Test sliders after the UDP check.
The shared elephant assets use the starter versions. See the later sections for runtime and Python changes.

## How movement reaches the elephant

1. In a camera control mode, **Enable Camera** starts the authorization flow.
   After approval, DigiPhant Camera launches `DigiPhantStarter/Tracking/bridge.py`
   in the existing virtual environment. OpenCV opens the selected camera and
   MediaPipe estimates up to four poses with the bundled model.
2. Python assigns IDs left-to-right in the unmirrored image once the selected
   number are visible. Subsequent matching uses hip centers in full-body mode
   and shoulder centers in seated mode. It sends version-1 JSON snapshots with
   left/right hand height, left/right foot lift, lean and arm spread, plus a
   confidence for each signal. These are body-relative image measurements.
3. On localhost, Unity reads tracking on UDP 5055 and sends count, mode and reset
   commands to Python on 5056. The annotated JPEG preview uses UDP 5057, up to
   10 Hz. The camera and tracking data stay on this computer.
4. Unity takes a fresh, confident baseline at the end of the 10-second countdown.
   Controls subtract that baseline, multiply by sensitivity, clamp to [-1, 1]
   and smooth before applying each joint's configured angle. The default joint
   smoothing value is 8, minimum confidence is 0.5 and tracking times out after
   0.5 seconds. Lost joint inputs ease toward rest. Missing locomotion inputs
   stop world movement. The manual animation graph blends in-place gait clips
   before adding the gesture rotations. A parent transform handles travel.

## Legacy live test

1. Open the DigiPhant scene and select **Play → Game → Legacy**.
2. Select **1 person**, **Seated / upper body**, and **Camera**. Click **Enable
   Camera** and allow **DigiPhant Camera** if macOS asks.
3. Wait for a P1 skeleton and visible status. Click **Set neutral pose (10
   seconds)**. Keep shoulders and hands in frame with hands at mid-height.
4. Raise your right hand and check for trunk curl and right-leg motion. Raise
   your left hand to check travel, then return to neutral. Step out of frame,
   verify visible status clears and movement stops, then return. If the ID is
   wrong, use **Reassign people** and recalibrate. **Return to starting position**
   resets travel and also requires recalibration. Stop Play to close Unity's bridge.
5. For three people choose **3 people** and **Full body**, line up left-to-right
   with shoulders, hips, hands and feet visible, and recalibrate. Hold P1's left
   hand near the waist for travel calibration.

| Performer | Full-body test |
| --- | --- |
| P1 | Lift each foot for front-leg controls. Raise/lower the left hand to travel. Lean to steer. |
| P2 | Lift each foot for rear-leg controls. Lean for tail sway. |
| P3 | Lean for head turn, raise the right hand for trunk curl, spread the hands for ears. |

Seated mode substitutes hand lifts for foot lifts and shoulder tilt for lean.
Solo assigns all controls to P1, so some gestures move several parts together.

## Recording and Drive

In Camera mode with a live preview and neutral pose, click **Record performance**.
Keep the Game view visible at a fixed size, preferably 1280×720 or larger. Perform
a short take with both preview and elephant visible. Click **Stop recording and
save** and wait for **Saved**. Unity captures timestamped JPEGs up to 1280×720
at a target of 10 fps. Python exports a silent MP4 using OpenCV and preserves
elapsed time by holding frames across capture gaps.

Play `Recordings/<session>/performance.mp4` and check both panels, the beginning
and end, and each performer's action. Upload the checked MP4 to the team's Drive
folder, verify playback and instructor access, and add the link to the README.
The project has no supplied Drive destination or share link. Git ignores the
recording directory, frame logs and video. To retry export from retained frames:

```sh
DigiPhantStarter/Tracking/.venv/bin/python DigiPhantStarter/Tracking/encode_recording.py --session "Recordings/SESSION_FOLDER"
```

## Verification on 2026-11-24

- Asset provenance passed for 124 fingerprints before the editor-only validation
  adjustment. Python imports and `pip check` passed. All 11 supplied Python tests
  passed, including assignment, confidence/normalization, preview UDP and writing
  and decoding an MP4 with timing gaps.
- Unity imported and compiled the scene and scripts. The supplied batch checks
  passed for rig references, sliders, synthetic camera packets, seated calibration,
  timeout, localhost UDP, group presets, gait playback, additive joints, world
  travel, turns and reset.
- The standalone camera probe detected an OpenCV authorization failure on macOS
  before it could open index 0. It received zero tracking packets and preview
  frames. Live preview, performer assignment, calibration, loss/recovery,
  visual material appearance and a real Game view recording still need the
  interactive checks above. The encoder test used generated frames.
- On the webcam follow-up, the first Terminal launch requested permission and
  exited. A second Terminal launch opened index 0 and processed live camera
  frames in MediaPipe. This confirms camera capture through Terminal. The
  interactive Unity preview and rig test is still pending.

## Repository reconstruction

Initialized the outer repository on `main`. It tracks the original scene and
project configuration, the imported DigiPhant scene and scripts, and their
metadata. The nested starter checkout, vendor assets, pose model, Python
environment, Unity caches and recordings are ignored. The first commit contains
98 tracked files and its largest file is the DigiPhant scene (about 80 KiB).

Verified the README restore in a separate fresh checkout of `dc5e67f` with no
Unity Library. Cloned the starter from GitHub at the pinned commit, restored the
vendor folder with its metadata, created a new Python environment and passed
`pip check`. Unity imported the project and passed both validation suites.
All 15 non-builtin scene GUIDs resolved uniquely to restored assets or installed
packages, including the URP materials and their shader references. The
reconstructed worktree was clean. The working project's DigiPhant scene was
also opened in the graphical editor for the live check.

## Savannah course integration on 2026-11-29

The course came from the starter's GitHub `main` at
`4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f`. A separate checkout at
`/private/tmp/digiphant-savannah-main` supplied only `SavannahCourse/` and
`SavannahCourse.meta`. The existing `DigiPhantStarter` checkout and its Python
environment were left in place. The import was verified byte for byte against
the checkout, including the Unity metadata.

In Unity 6000.6.10f1 with URP 17.6.0, the saved
`Assets/DigiPhant/Scenes/DigiPhant.unity` was open outside Play mode. A temporary
editor script invoked **DigiPhant → Savannah → Inject Course into Open Scene**
through Unity's menu API, then ran the two validation menu commands. The
temporary script and validation folder were removed. The injector used
`DigiPhantLocomotion`'s `Elephant Travel` transform to anchor the course.
The course is layout 4, seed 20261005, with a 144.28-unit route and decorative
scenery. It adds no collision or gameplay logic.

Files changed locally:

- Added `Assets/SavannahCourse/` and its folder metadata.
- Saved `Assets/DigiPhant/Scenes/DigiPhant.unity` with the generated
  `Savannah Course [layout 4]` root. Unity also serialized the existing full-body
  default (`upperBodyOnly: 0`) and added default URP light data to the existing
  Key Light. The original light settings, camera, rig and locomotion data
  matched the pre-injection scene. The runtime scripts, tracker, model,
  recording files and project settings were untouched.
- Added `Assets/DigiPhant/Scenes/DigiPhant_BeforeSavannah.unity` and its
  metadata. The backup scene matches the pre-injection file byte for byte.
- Updated this guide.

**Validate Shareable Environment** passed the dependency, mesh and material
checks. **Validate Generator** passed deterministic generation (130 renderers
and 4,852 triangles), scene-copy preservation, regeneration, save/reload,
same-scene injection, exact backups, repeat injection and protection of custom
components. The live Game view, camera control and recording on the course
still need an interactive test.

### Initial course dry run (15-unit radius, historical)

1. Open `Assets/DigiPhant/Scenes/DigiPhant.unity`, press **Play**, and select
   **Game**. Use **Test sliders** for this first pass. Check that the elephant
   starts at the course entrance and that the terrain and route are visible.
2. Under **Enable locomotion**, move **Travel** slightly toward **forward** and
   follow the opening straight. Use **Turn** to steer left at the first bend
   and check that the camera follows. Use **Stop moving**, then **Return to
   starting position** to repeat.
3. The elephant's existing travel radius is 15 Unity units from the start. The
   route starts with a 6-unit straight, then approaches the clamp near the end
   of the first leftward leg. The finish arch is about 24 units from the start,
   beyond the current limit. The generator reports a 30-unit radius for the
   full course. Leave the radius at 15 for this dry run.
4. For a live pass, switch to **Camera**, select the performer count and
   tracking mode, and recalibrate using the Live test above. Repeat the
   reachable section and use the Recording and Drive steps for a short capture
   if you want to verify recording with the new scenery.

## Savannah navigation baseline on 2026-11-30

The manual Test sliders run exposed an invisible stop on the outer circuit.
The original 15-unit horizontal clamp around `Elephant Travel` was the cause.
The finish is 24.08 units from the start, and the route includes multiple outer
legs beyond 15 units. The prefab's CharacterController was disabled, world
movement wrote directly to the travel transform, and the course had no
colliders. The existing Stage has a flat mesh collider. No wall, collider, or
clearance pinch point accounted for the original stops.

The scene now uses a 30-unit radius. That covers the course centerline, the
4.20-unit road ribbon, and the approach and exit at the finish. The scene also
enables the prefab's existing CharacterController while leaving the vendor
keyboard script disabled. DigiPhant sweeps the capsule for each travel step,
then transfers the accepted horizontal motion to `Elephant Travel`, which
still owns movement, reset and camera following. Reset synchronizes the
collider after returning the rig to the start. The course and its decorative
objects retain their original geometry and collider configuration. Solid
scene obstacles can block travel when they have colliders.

The resting rig measures about 2.52 units wide, 3.50 high and 5.07 long. The
capsule is 3.94 units across and the finish posts have a 5.40-unit clear span.
At maximum steering, full walk and run trace radii of approximately 1.72 and
4.30 units, respectively. With travel stopped, the root turns in place.
The centerline and its corners are traversable, but the capsule is a body
proxy. The trunk and tail can extend beyond it, and decorative meshes,
including the finish beam, can visually intersect the animated elephant.
The automated test did not measure animated mesh intersections.

**Show Navigation Debug**, on the DigiPhant Locomotion component, defaults to
off. With it and Scene view **Gizmos** enabled, yellow marks the travel radius
and labels the latest blocking reason, cyan shows the capsule footprint, and
orange boxes show the bounds of enabled solid scene colliders. During Play,
keep applying travel input to see a boundary or obstacle label. The overlay is
limited to the Scene view and stays out of Game view recordings.

### Automated verification

Unity 6000.6.10f1 passed the DigiPhant rig and locomotion suites plus both
Savannah validators. The navigation check drove all 10 legs through the
existing slider input code, pivoted at each corner, and continued 5.4 units
past the finish. It checked camera offset on every leg and reset of position,
heading and camera. A temporary wall stopped the capsule and reported
**Obstacle collision**. Reverse travel cleared the wall. The locomotion suite
also verified the boundary label with a small test radius. The traversal ran
in the editor with fixed steps and input smoothing set to zero for predictable
waypoint alignment. These are automated checks, separate from the earlier
manual run on the 15-unit scene.

Changed the saved DigiPhant scene, locomotion runtime and editor validator,
and added the editor-only navigation overlay and its metadata. The original
`DigiPhant_BeforeSavannah.unity` backup still matches the pre-injection scene.

### Manual Play-mode verification

1. Open `Assets/DigiPhant/Scenes/DigiPhant.unity`. Press **Play**, select
   **Game → Test sliders**, and make sure **Enable locomotion** is checked.
2. Use modest forward travel and follow the chevrons. For a sharp bend, click
   **Stop moving**, use **Turn** with **Travel** centered, then center **Turn**
   and resume walking. Pass the outer straights, turn onto the last straight,
   and walk through the finish arch.
3. Check that the camera follows through the corners. Click **Return to
   starting position** and confirm that the elephant, its heading, and the
   camera return to their starting positions.
4. To inspect a stop, enable **Show Navigation Debug** during Play and switch
   to the Scene view with Gizmos enabled. The course scenery is decorative,
   so use the edge of the 30-unit circle to check the **Travel boundary**
   message. The automated wall check covers the obstacle case.

A manual Play-mode run of the updated scene, live MediaPipe input and a real
recording on the updated course remain to be checked.

## Sojuphant Phase 2 (pose-only fallback)

The Phase 1 navigation fix was manually confirmed before this phase. Open
`Assets/DigiPhant/Scenes/DigiPhant.unity`, press **Play**, and select **Game**.
The scene starts in **Sojuphant → Manual** with the camera off. Select a camera
mode and click **Enable Camera** before starting any of the live tests below.
**Legacy** restores the original
DigiPhant test sliders or camera mapping. The course layout, 30-unit travel
radius, obstacle collision capsule, camera follow offset and original scene
backup are carried forward.

### Test each role alone

1. **Manual**. Move **Travel** toward forward and use **Turn** or **Stop
   moving**. With travel centered, use Turn to pivot before resuming the route.
   Enable **Activate trunk** and move **Lower / Raise**. Click **Simulate drink
   gesture** and check for **Drink gesture detected**. The three controls can
   be used independently or together.
2. **Solo Camera → Navigator**. Wait for **P1 visible**, choose **Full body**
   or **Seated / upper body**, and set neutral. Hold your left wrist near a
   comfortable midpoint. Raise it to move forward, return to neutral to stop,
   or lower it to reverse. Lean to turn in Full body. In Seated, tilt your
   shoulders. **Stop moving** stops immediately and waits for neutral before
   accepting further camera navigation. Observe Travel and Turn readouts.
3. **Solo Camera → Trunk**. Set neutral with your right wrist at a comfortable
   midpoint. Enable **Activate camera trunk (override)**. Raise and lower your
   right wrist and watch the Position readout and trunk as they ease toward the
   new pose. Disable the override to release the trunk back toward neutral.
   The left hand and lean do not drive the elephant in this mode.
4. **Solo Camera → Drinker**. Keep both shoulders, your face and a wrist in
   view. Start with hands away from your mouth. Bring a wrist toward your mouth
   and briefly hold it there. Verify the distance falls and **Drink gesture
   detected** appears once. Move the hand away before repeating. This role
   requires no neutral calibration. Switching solo roles keeps the camera
   running. Recalibrate when switching to Navigator or Trunk.
5. **Hybrid → Drinker**. Use manual Travel, Turn and trunk activation and
   position while testing the same camera drink gesture. For the other hybrid
   combinations, choose the live role and use the manual inputs for the
   remaining two. A role has one input source at a time.
6. **Three Player** uses the explicit registration flow below. Wait for all
   three players to be visible, assign each role, then calibrate.

### Signals, camera and recording

- The Navigator reuses calibrated P1 left wrist height and lean with dead
  zones. The gait graph owns the legs in Sojuphant modes. Lost navigation
  inputs stop travel immediately.
- The Trunk Controller uses calibrated right wrist height. The seven existing
  joints share one bend axis, up to 12° per joint. An editor measurement of
  the resting rig put the end bone at about 0.93 units above and 3.69 units
  ahead of the travel root when lowered, and 1.43 above and 1.67 ahead when
  raised. The actual gait and pose will change those coordinates. Future
  interactions should read the smoothed `TrunkPosition` and `TrunkLowered`
  instead of targeting that bone. A modular activation provider is available;
  the manual override is the current camera activation mechanism.
- The Drinker uses the nearest confident wrist-to-mouth distance in shoulder
  widths, corrected for frame aspect ratio. The hand must start at or above
  0.62 shoulder widths, stay within 0.40 for at least 0.18 seconds of fresh
  samples, then return away before another event. Both inputs share a 1.5-second
  cooldown. Stale or missing samples clear the gesture. The detector uses
  image-plane distances, so camera angle, occlusion and foreshortening can
  affect it. Thresholds still need live tuning.
- The fixed follow camera uses three sightlines to the elephant. Intersecting
  Savannah foliage, trunks and landmark renderers fade toward 16% opacity
  using temporary URP material copies, then restore their shared materials.
  The road, stage, and collider geometry are untouched. Bounding-box sight
  tests can fade a nearby branch whose visible mesh only partly covers a ray.
- Recording uses the existing Game view capture and MP4 export. Select a
  camera input mode and wait for a live preview. Calibrate camera navigation
  and trunk modes before recording. A camera Drinker can record without a
  neutral pose, including when used alongside manual roles in Hybrid.
  Record a short pass near a tree and check both panels and the fade in
  `Recordings/<session>/performance.mp4`.

The local starter's `Tracking/bridge.py` includes an optional `mouth` pair
per performer on the same version-1 UDP packet. The six original motion
channels remain. Managed sessions also include a session ID to reject stale
or unrelated bridge packets. For a fresh checkout, apply both tracking patches
as shown in the README.
The model, virtual environment, pose assignment and UDP ports are the existing
ones. The role adapter, camera fade, editor validator and scene opt-in are
under `Assets/DigiPhant`. Future station behavior is in
[SOJUPHANT_DESIGN.md](SOJUPHANT_DESIGN.md).

### Verification

Unity editor validation covered Manual, Solo Camera, Hybrid, Three Player,
Legacy, synthetic tracking loss and recovery, gesture hold and cooldown, and
recording readiness. The occlusion test confirmed a gradual fade and exact
material restoration with no camera movement or collider changes. The course
test used the Sojuphant Manual navigation path to reach all ten waypoints,
continue past the finish, follow and reset the camera, and stop and retreat
at a temporary wall. The supplied DigiPhant and Savannah validators passed.
All 11 existing Python tests passed, including loopback preview and MP4
encoding. A synthetic landmark check covered wrist selection, confidence,
aspect ratio and normalization.

These checks used editor-driven inputs, synthetic camera packets and generated
encoder frames. Live performer gestures, the appearance of the fade in the
Game view and a new Phase 2 Game view recording still need interactive
verification.

## macOS camera authorization and recovery

The earlier flow automatically launched Python from Unity and allowed OpenCV to
request camera permission while opening the device. On this Mac the TCC logs
showed `org.python.python` as the process making the camera request and
`com.unity3d.unityhub` as the responsible app. macOS refused the prompt because
hardened Unity Hub lacked the camera entitlement. Unity Editor's own usage
description did not change that attribution. OpenCV 4.14 also returns from its
undetermined-permission path before waiting for the user's decision. Its
generic backend selection then produced the additional FFMPEG message. The
failure happened before device selection. Terminal worked under its separate
authorization. [Apple's macOS authorization guide](https://developer.apple.com/documentation/bundleresources/requesting-authorization-for-media-capture-on-macos) · [OpenCV 4.14 AVFoundation source](https://github.com/opencv/opencv/blob/4.14.0/modules/videoio/src/cap_avfoundation_mac.mm#L294)

### Connecting

1. Open the DigiPhant scene, enter **Play**, and select **Solo Camera**,
   **Hybrid**, **Three Player**, or **Legacy → Camera**. Click **Enable Camera**.
   The first click builds and signs the helper with the installed Xcode Command
   Line Tools. Subsequent connections reuse it.
2. If macOS asks, choose **Allow** for **DigiPhant Camera**. During the prompt
   Unity shows the permission wait. Once approved, wait for **Camera connected**
   and the mirrored selfie preview. A person does not have to be detected for the
   connection to succeed.
3. **Automatic** prefers the built-in camera. After authorization, use
   **Choose next camera** and **Reconnect camera** to use another listed device.
   The choice is retained during that Play session.
4. If access is denied, use **Open Camera Settings**, enable **DigiPhant Camera**
   under **Privacy & Security → Camera**, then use **Retry camera**. When
   macOS reports a restriction, check Screen Time or device management. If
   a device is busy or unavailable, close competing camera apps, reconnect
   the device or select another, then retry. Stop any previously started
   Terminal bridge because it may already own the command port.
5. **Disconnect camera**, switching back to Manual, and exiting Play stop
   the owned bridge. Switching among camera-based roles keeps the active
   camera and updates the tracking group over the existing command port.
   Re-enter Play and click **Enable Camera** to reconnect with the saved
   macOS authorization.

### Implementation

- `CameraSupport/` contains the AVFoundation helper, usage description,
  camera entitlement, and build script. Launch Services starts the separately
  named `org.digiphant.camera` app from
  `Library/DigiPhantCamera/DigiPhant Camera.app`. It requests access only
  after the Unity button is pressed and only when status is undetermined.
  It waits for the native result before launching Python. Python checks its
  own authorization again before managed capture. The Editor and Hub bundles
  retain their installed signatures.
- `DigiPhantCameraPreview.cs` handles disconnected, permission request,
  connecting, connected, denied and failed states. Success requires a
  decodable preview and a fresh pose packet from the current session.
  Bringing a new camera online requires an explicit retry or reconnect.
  The helper owns the child process and watches Unity's session stop signal
  and process lifetime. The Python bridge reserves the command socket before
  opening the camera and uses `CAP_AVFOUNDATION` explicitly on macOS.
- `DigiPhantController.cs` releases the camera when switching to manual,
  clears stale calibration and tracking on disconnect, and isolates managed
  version-1 packets by session. The pose model, virtual environment, UDP ports,
  performer routing, preview encoding, and Game view recorder are shared
  with the existing setup. The local bridge changes are reproducible with
  `Patches/digiphant-camera-connection.patch` after the Sojuphant mouth patch.
- The capture-app approach preserves OpenCV and MediaPipe in the same Python
  pipeline. Unity-native or plug-in capture would move frame ownership to
  Unity and require another transport to Python. This helper uses macOS
  authorization under a verified app identity without that extra frame path.

On this Mac the verified stack is Unity 6000.6.10f1, macOS 26.5.1 on Apple
Silicon, Python 3.14.6, OpenCV 4.14.0 with AVFoundation, and MediaPipe 0.10.35.
The local helper is ad-hoc signed. Clearing Unity's Library or rebuilding
changed helper source may make macOS ask again. The managed macOS flow targets
the Unity Editor. The Windows Editor retains explicit indexed Python capture
and was not tested here. Session diagnostics are in
`Library/DigiPhantCamera/<session>/bridge.log` after Python starts.

### Verification on 2026-12-01

- Built the helper with the local Command Line Tools and verified its signed
  camera entitlement. A read-only Launch Services probe returned
  `helper=0 python=0` (undetermined) without opening the camera or presenting
  a prompt. TCC attributed both checks to `org.digiphant.camera`, including
  the request made by the Python child.
- **DigiPhant → Validate Camera Connection** passed with synthetic Unity
  inputs. It covered permission wait and denied states, rejecting old
  session packets, requiring both preview and tracking, connection timeout,
  lost feed, reconnect and return to Manual. The Sojuphant role, DigiPhant
  locomotion, and Savannah suites also passed in a separate Unity project
  copy, including traversal through the finish.
- A synthetic OpenCV camera test passed denial, unavailable device and occupied
  command-port cases, then ran generated image frames through the real
  MediaPipe Pose Landmarker and JPEG preview pipeline. It received both
  loopback datagrams with the managed session and passed process stop and
  reconnect. All 11 existing Python tests passed, including MP4 encoding.
- The physical permission dialog and hardware capture require your
  interaction. Verify a first **Allow**, restart Play and reconnect on the
  saved grant, then switch to Manual and confirm the camera indicator turns
  off. For the denied recovery test, change only **DigiPhant Camera** in
  System Settings and retry. Check a short recording after a live preview
  and calibration. The test run did not change macOS privacy settings.

### Guided Sojuphant controls (pose-only instructions)

The left panel now guides the operator through **Choose a control mode**,
**Connect the camera**, **Set your neutral pose**, and **Test your controls**.
Manual skips both camera steps. Camera Drinker modes skip neutral calibration.
Only the controls for the selected mode and roles appear in the test step.

For a solo navigation check, choose **Solo Camera → Navigator → Continue**.
Leave framing on **Upper body** for a laptop webcam, then click **Enable
Camera**. Show your shoulders and left wrist. When the panel says **Ready to
calibrate**, click **Set neutral pose · 5 seconds** and hold your wrist at a
comfortable middle height. In the next step lift your wrist to travel and tilt
your shoulders to turn. A calibration failure identifies the missing
landmarks. The preview may display joints before the required landmarks have
enough confidence to control the role. Select **Camera framing** to change
framing or **Reassign people** if the preview no longer assigns the right
person. For Trunk, enable **Enable trunk control** in the test step.

Enable **Live pose debug** near the top of the Sojuphant panel in a camera
mode. During calibration or testing, the panel shows the role's normalized
vision values, confidence, neutral baseline and delta, plus its control
target. The trunk also shows the applied position, and the Drinker shows
wrist-to-mouth distance and the gesture state. The debug view starts off and
hides during recording.

## Sojuphant Phase 3 hand controls

Use the existing DigiPhant scene and guided panel. For a solo test, choose
**Solo Camera** and a role, then connect the camera. **Hybrid** enables the
camera only for the chosen role. The other roles use manual controls.
In **Three Player**, stand in the labeled role zones in the mirrored preview. Pose and hand tracking continue in camera coordinates. The bridge mirrors the image and projects both landmark sets
onto it before drawing readable labels. Recording captures the same preview.

1. **Navigator**. Face the camera and choose **Upper body** for a laptop
   webcam. Hold the wrist you want to use at a comfortable middle height and
   lower your other hand. Set neutral with your head upright. Raise the
   calibrated wrist to walk or run forward, lower it for slower reverse,
   and return it to the dead zone to stop. Tilt your head left or right to
   steer as before. If the control wrist is lost, return that wrist to neutral
   before resuming. Recalibrate to switch wrists.
2. **Trunk (코끼리 코)**. Face the camera and hold your nose with either hand and set neutral
   while looking straight ahead. With that hand in place, lift your head a
   little to raise the trunk or lower your head slightly to lower it. Straight ahead returns toward neutral. Release your nose
   and the trunk eases back to neutral. You can thread your opposite arm
   through the bend for the traditional pose. Keep both shoulders and the nose-holding wrist in frame.
3. **Drinker**. Bring either hand toward your mouth. The usual loose-grip
   gesture still works from farther away. A hand that first appears close
   also registers if the measured hand center is within .25 shoulder widths
   of the mouth for about .18 seconds, regardless of grip. Move it away
   before repeating. The cooldown and brief-occlusion protection prevent
   repeats when you keep the hand near your mouth. **Drink Direct Near** is
   adjustable under **DigiPhant Controller → Gestures**.

Turn on **Live pose debug** to see the active wrist, normalized wrist height,
neutral delta, confidence, forward/reverse commands, steering, nose-holding
hand, selected landmark displacements and target/applied trunk position. Use **Save this
forward limit** or **Save this reverse limit** at a comfortable reach to set
the corresponding full-speed point for that calibration. Default ranges,
dead zones, sensitivity, nose radius and separate trunk gains and ranges are under
**DigiPhant Controls → DigiPhant Controller → Gestures**. Enable
**Experimental Finger Travel** before calibrating to try the old method.
The existing locomotion smoothing and movement speeds are on **DigiPhant
Locomotion**. Reverse retains its 1.2-unit/s maximum versus 4.5 forward.

### Tracking implementation

The MediaPipe 0.10.35 Python bridge uses Google's Hand Landmarker float16/1
model alongside the existing Pose Landmarker, sharing one camera frame.
Hand inference is capped at approximately 17 Hz and supports six hands.
Wrist matching uses aspect-corrected distance normalized to shoulder width.
Near-ties and duplicate matches are discarded, including conflicts with
detected people who lack a performer ID. Finger extension uses the ratio of
base-to-tip distance to measured finger length from the 3D hand landmarks.
The thumb additionally needs separation from the palm. Head roll uses the
eye or ear line in the image, so keep your face toward the camera.

The version-1 UDP protocol keeps all existing fields and adds optional
`handProtocol` and per-performer `headRoll`, `trunkHeights`, `noseHolds` and `hands`. An older bridge or
unavailable model falls back to the existing pose-only behavior. Rebuild the
local bridge by following the README patch and model download steps. The
downloaded `DigiPhantStarter/Tracking/hand_landmarker.task` has SHA-256
`fbc2a30080c3c557093b5ddfc334698132eb341044ccee322ccf8bcf3607cde1`.

### Phase 3 verification on 2026-12-02

- All 14 Python unit tests passed, including anatomical roll direction,
  continuous extension, either hand, and ambiguous cross-performer assignment.
- The real Pose and Hand models processed generated frames in the managed
  bridge. The version-1 UDP packet included the hand extension, and an
  asymmetric test frame verified left/right reversal in the decoded JPEG both
  before and after reconnection.
- Unity 6000.6.10f1 passed camera, locomotion, Sojuphant and Savannah validation.
  Synthetic packets tested neutral-relative roll in both directions, partial
  and full travel, stable hand selection, ambiguous-finger stop,
  hand-loss stop with stationary steering, safe reacquisition, reverse,
  Hybrid trunk activation and easing, and one same-hand drink event. The
  full Savannah route and post-finish runout still passed in Manual.
- Live-camera comfort and thresholds, landmark alignment on real hands,
  three-person performance, the appearance of reverse gait, and a new
  mirrored Game view recording remain interactive checks.

### Simplified Navigator and trunk controls

Finger travel required a confidently associated hand, enough extension in
exactly one direction, and a closed-hand rearm after tracking loss. Uncertain
association or both fingers passing their thresholds shut off travel. Those
are failure paths visible in the code. The earlier live session did not
record which occurred. Default travel now uses the existing body-normalized
Pose wrist height, a captured neutral and independent up/down ranges.
Head-roll steering is unchanged.

The trunk now uses vertical displacement. Python measures the mouth
midpoint, eye midpoint, nose and both wrists independently. It projects each
point onto the upward axis of the shoulder line and divides by shoulder
width. Whole-body image translation cancels, and the shoulder axis reduces
the effects of side lean. Unity stores a separate neutral for every usable
feature, including the wrist holding the nose during calibration.

The mouth has the highest default weight because it sits farther from the
head’s pivot than the eyes. The eyes and nose contribute when visible. The
nose-holding wrist follows the head and can carry the signal by itself when
the face is occluded. Uncalibrated or low-confidence features are skipped,
and an independently moving wrist is ignored when it disagrees sharply with
the face. This prioritization is based on geometry and synthetic tests.
Which signal is most consistent on the live webcam may vary by performer
and camera angle. If you switch nose hands, recalibrate to capture that
wrist’s fallback baseline.

Nose activation continues to use forgiving shoulder-width-normalized
proximity, optional Hand Landmarker pinch evidence, and an estimated nose
position from eyes and mouth when the nose is hidden. The entry radius is
.55 shoulder widths, with .20 extra release margin and .40 seconds of
tracking-loss tolerance. Crossed arms remain optional.

Under **DigiPhant Controls → DigiPhant Controller → Gestures**, adjust
**Trunk Up Gain**, **Trunk Down Gain**, **Trunk Displacement Dead Zone**,
**Trunk Up Range**, **Trunk Down Range**, and **Trunk Smoothing** without
editing code. Defaults are 1.35× up, 1.0× down, a .008 dead zone, .065/.085
full-scale ranges and smoothing 17 per second. The dead zone and ranges
apply after gain. At the default up gain, about .048 shoulder widths of
measured upward motion reaches full output. **Live pose debug** marks which
signals contributed and shows raw image-height change, body-relative
change, baseline, confidence and target. Restart Play to restart the
Python bridge after an update.

### Displacement verification

All 16 Python tests and the Unity camera, Sojuphant, locomotion and Savannah
validators passed. Python checked that whole-body image translation cancels
and that missing landmarks leave other channels usable. Unity checked
a .005 shoulder-width movement in the dead zone, .036 upward and .050
downward movements, wrist-only fallback during face occlusion, both nose
hands, release and the neutral return. Live sensitivity, signal quality
and latency still need a webcam check.


### Three-player role zones

Choose **Three Player → Continue → Enable Camera**. In **Stand in your role
zone**, use the large mirrored preview. Stand **left to right** as
**P3 Drinker, P2 Trunk, P1 Navigator**. A green header means one detected
performer occupies that zone. The bridge assigns roles once it detects one
person in each zone. The position marker is between the shoulders in
**Upper body** and between the hips in **Full body**.

The large preview stays open for calibration. The Navigator holds the
chosen wrist at a comfortable middle height, and the Trunk Controller holds
their nose and looks straight ahead. When the Navigator and Trunk pose are
seen within the same short window, the five-second countdown can start
automatically even if they appear in different frames. Use **Start neutral
calibration** to start it manually. Temporary losses do not interrupt the
countdown. Unity averages valid observations collected during the countdown
and reports which required input still needs samples if it cannot save
neutral. **Pause auto-calibration** stops it manually.
After calibration, the preview returns to the side panel. **Reassign people** clears the
previous roles and lets players stand in the labeled zones again.

Three Player roles follow the current zone continuously. Leaving a zone
stops its input, and two people in the same zone suspend that role. When a
player crosses into a different zone or someone returns after a prolonged
gap, Unity requests a fresh group calibration so stale neutral references
are not reused. Zone rules use native camera coordinates and the labels
account for mirroring. The small play preview keeps the zone lines.
Solo and Hybrid keep their one-person tracking.

If three players appear intermittently, check **Detected**, **Clear enough to
assign**, and **Roles live**. A low detection count indicates missing pose
estimates. A lower usable count indicates insufficient confidence in the
body landmarks used for assignment. The role setup locks after the first frame with one usable pose in every
zone. After that, a short missing pose leaves the role assigned. Two people in the same zone suspend that role while the other zones continue.

When the full-frame pass has fewer than three usable poses, the bridge now
tries up to two additional pose passes in missing role zones. The crop alternates between a tighter view and a wider view with room for
arms. The local detector can return two candidates so a neighbor does not
hide the desired performer. Only a result centered in that zone and separated
from already detected performers is accepted. The preview reports
**Zone recovery +1** when this supplies a pose. If multiple zones are missing,
the bridge rotates between them. Solo and Hybrid keep the existing full-frame
path. Recovery adds inference work only when a three-player pose is missing.

Role indicators can tolerate a dropout of about a quarter second. Neutral
calibration uses at least three valid observations for each required
signal. The wrist and face signals can be collected on different frames.
Trunk wrist samples contribute only while that hand is holding the nose.
The Drinker uses live observations and requires no neutral reference.
The default **Recalibration sensitivity** is 18%. During play, a lost
Navigator wrist or head-roll input holds the last valid command for up
to 0.10 seconds, then blends toward zero by 0.40 seconds. The Trunk's
occlusion tolerance is 0.40 seconds with the same short hold. Contested
role zones stop movement, and longer wrist losses require the same
wrist back at neutral. Drinking events require real observations.

### Camera presentation and tracking settings

In Three Player, open **Tracking settings** to adjust **Recalibration
sensitivity**. The default is 35%. Lower values tolerate longer gaps and
larger changes in the detected center. Brief overlaps no longer force a
new neutral pose. To keep neutral settings until you explicitly reset them,
clear **Recalibrate when players change** and use **Set neutral again**
after a player change. First-time group calibration stays automatic.

The large setup preview overlays original pose silhouettes, color-coded
roles and a countdown. **MATCH THE POSE** means a person is present but
their calibration input is unavailable. **PLAYER MISSING** means the camera
does not have a visible performer for that zone. The compact play preview
retains the role labels and flags missing players.

The preview now requests up to 640×480, subject to source dimensions,
aspect ratio and JPEG size. It keeps the existing mirrored video and
annotations. Higher-quality frames are reassembled from bounded loopback
UDP datagrams. A missing chunk drops only that preview frame, and older
bridges can still send single-datagram previews. The webcam device capture
settings and recording format are unchanged.

A recognized Drinker gesture plays a short additive head dip and fills the
**DRINK!!!** lettering upward in scenes that use the standalone controller.
In the Savannah gameplay scene, the game plays the same animation with
**CHEERS!** after an accepted station sip. The effect uses the existing head
bone and appears in the Game view for recording.

## Sojuphant Phases 4–6 gameplay

The reference DigiPhant scene now includes a **Sojuphant Gameplay** root
outside the Savannah generator root. It contains four instances of
reusable station prefabs under `Assets/DigiPhant/Gameplay/` and a separate
finish plane aligned with the existing arch. Soju, makgeolli and maekju
use unbranded primitive bottles, illustrated English placards, visible liquid, and
non-blocking basins. The navigation test still uses the original route.
The original pre-Savannah scene backup is unchanged.

### Play a run

1. Open `Assets/DigiPhant/Scenes/DigiPhant.unity` and choose **Manual** for a
   camera-free run. Use the Navigator's travel and steering controls to reach
   a station. Stop when the gameplay card names the beverage.
2. Select **Activate trunk** and move the trunk slider toward **Lower** until
   the card says **Trunk ready**. Click **Simulate drink gesture**. The
   liquid drains, the sign reads **SERVED**, the cup counter advances, and
   **CHEERS!** plays with a synthesized chime. Try an early attempt to see
   the relevant feedback. Completed stations stay completed until restart.
3. In **Hybrid**, choose a single camera role and use the same manual
   controls for the others. A camera Trunk uses the existing nose hold
   and downward head displacement. A camera Drinker uses the existing
   hand-to-mouth gesture. **Three Player** uses the same station logic
   after group calibration. Solo Camera isolates a camera role and is
   primarily for input testing.
4. Follow the remaining path through the finish arch. You can skip every
   station. A tipsy run settles into a grounded side collapse. A sober
   run gives a head salute. The results card shows drinks, elapsed time
   and **Play again**. Restart restores the rig, camera, start position,
   station state and new-session data. Camera modes use the existing
   neutral calibration after resetting position.

To practice without traversing the route, enable **Show Gameplay Debug**
on **Sojuphant Gameplay** in the Inspector during Play. **Practice next
station** puts the elephant on the approach side of an unserved basin.
**Test drink attempt** uses the same drinking conditions as a real gesture.
Use the tipsiness override to inspect visual effects and **Test finish
sequence** to preview the ending. Debug actions mark the exported run.

### Implementation and recording

- `SojuphantStation.cs` controls station range, placards, beacon and draining.
  The station radius is configurable on each instance. The sign lettering
  uses the bundled display font. The gameplay sounds and geometry are
  procedural.
- `SojuphantGame.cs` owns the run state and subscribes to the existing
  `DrinkRequested` event. Range is measured horizontally from the travel
  parent. Trunk threshold, grace and sip speed are Inspector settings.
  Game timing starts at first movement or an accepted sip. The gameplay
  HUD is separate from the live vision debug view.
- `SojuphantPerformance.cs` attaches cheek blush and floating stars near
  the head, and grounds the collapse against the course height using the
  baked visible mesh. Locomotion is locked only after finishing. The camera
  keeps its position, gently aims toward the finish pose, and returns on
  restart. Tipsiness does not change control sensitivity or speed.
- `SojuphantGameHud.cs` draws the gameplay and results cards. The only
  changes in `DigiPhantController.cs` and `SojuphantRoles.cs` are the
  feedback handoff, finish pose lock, HUD visibility and run reset.
  `SojuphantGameplaySetup.cs` authors the prefab assets and saved scene.
- The game saves readable JSON in `Recordings/SojuphantSessions/` on
  completion, restart or Play exit. Logs include UTC session/finish times,
  elapsed time, approaches, rejected attempts and reasons, station
  completion duration, completed IDs, test-use flag and input mode. The
  existing Game view MP4 recorder and mirrored preview remain in place.

### Verification

- The tracking Python suite passed all 23 tests.
- Unity 6000.6.10f1 batch validators passed camera state, rig, movement,
  role routing, Savannah package checks and the full 10-leg course with
  finish runout. The route check includes camera follow, wall stopping,
  retreat and reset. The gameplay validator also passed station approach
  clearance, collaborative sip conditions, duplicate rejection, localized
  tipsiness, mesh grounding, finish with zero drinks, reset and JSON.
- A camera-free automated Play-mode test used the Manual role event to serve
  the first station, crossed the finish plane, checked the travel lock and
  exported JSON, then restarted and confirmed movement and station reset.
  Unity's Search indexer logged an exception in the isolated test project
  during startup. The gameplay smoke test completed successfully.
- Live gesture timing, three-person calibration, the visual appearance of
  the effects, chime playback and a new MP4 recording still need an
  interactive check on the deployment Mac.

## Bottle village art and fonts

The reference scene contains three reusable bottle-house prefabs with 13
placements outside the road. Soju and maekju use tinted URP Lit glass with
a baked, box-projected Reflection Probe. Makgeolli uses an opaque glazed
ceramic. Doors, illuminated window panes, ribbed caps, canopies and labeled
signs make the silhouettes read as buildings. The main camera uses the
scene's skybox background and retains its existing follow and framing.
The existing visual fade includes bottle-house renderers that obscure the
elephant.

The road uses terracotta pavers, the surrounding ground uses sandy steppe,
and the stations and buildings use sandstone and cedar. Color textures
were generated with the built-in ImageGen tool from the prompt below and
processed into repeatable 512 px base-color tiles and normal maps.
All art assets, including the reusable house prefabs and baked reflection,
are under `Assets/DigiPhant/Art/BottleVillage/`. The course generator's
original package assets and the route and colliders are preserved.

> Create a PBR base-color texture atlas for a stylized premium cozy 3D Unity
> bottle village racing course. Square canvas with exactly four equal
> quadrants, no gutter, no separators, 2x2 grid. Each quadrant is strictly
> overhead flat orthographic material texture, evenly diffuse, no AO baked
> shadows, no directional light, no lettering. TOP LEFT sun-baked reddish
> terracotta stone paving with small softly beveled irregular brick and clay
> tones, unmistakable surface details. TOP RIGHT ochre sandy steppe with fine
> clay grit and softly scattered muted moss/dry grass flecks, low contrast.
> BOTTOM LEFT warm handmade dark cedar wooden planks. BOTTOM RIGHT rugged
> muted cream sandstone dry laid in small irregular bricks. Palette
> sophisticated warm clay, honey, pale stone, wood. Fill every quadrant fully
> all the way to the straight exact quadrant boundaries. No props, no
> perspective. Texture detail modest and realistic, game art albedo.

`Resources/SojuphantFonts` includes static Unity-imported OFL fonts and
their licenses. `Village Sans` derives from Noto Sans KR and supplies UI
body text. `Village Display` derives from Bricolage Grotesque and supplies
English titles, buttons, calibration headings and the drink cue.
No OS font installation is needed.
[Noto Sans KR source](https://github.com/google/fonts/tree/main/ofl/notosanskr),
[Bricolage Grotesque source](https://github.com/google/fonts/tree/main/ofl/bricolagegrotesque).

To recreate the generated art, use **DigiPhant → Apply Bottle Village Art
to Open Scene** from a saved Savannah scene. The menu re-creates the
generated village hierarchy and rebakes the reflection when graphics are
available. Use a scene copy for art experiments or before customizing the
generated placements.

Unity rendered the reference camera, the market and a course overview.
The art inspection confirmed the baked cubemap, Korean and debug glyphs,
base-color and normal maps, and collider-free decorations. The automated
course and gameplay checks plus the Manual Play-mode smoke test also
passed. Live camera input and performance capture were outside the art
verification.

The houses and drinking stations share three illustrated plaques. Soju
uses pine and jade glass, makgeolli uses rice and a ceramic jug, and
maekju uses hops and an amber bottle. The artwork is in
`Assets/DigiPhant/Art/BottleVillage/Textures/* painted sign.png`.
The built-in ImageGen prompt requested three front-facing, unbranded
Korean market plaques with open centers for lettering and ornate frames
on emerald, indigo and copper backgrounds. Each finished plaque includes
English lettering composited with the bundled Bricolage Grotesque font.
The `* lettered sign.png` textures show the base labels. After a sip,
the station switches to the matching `* served sign.png` texture until
restart. This keeps the lettering independent of Unity's live font atlas.
Use **DigiPhant → Apply Bottle Village Signs to Open Scene** to reapply
the sign artwork.

## Festival preview scene

Open `Assets/DigiPhant/Scenes/Sojuphant_Festival.unity` for the optional
festival scene. `DigiPhant.unity` remains the bottle village from the
`obstacle-course` checkpoint at `c0372bc`. The festival scene shares the
same route, travel root, camera follow offset, playable floor colliders,
stations, role controls and input pipeline. Its rounded purple road and
illuminated curbs are presentation meshes over the flat course. The
usual camera framing and the four station interaction rings still apply.

The handmade meshes and Unity prefabs are in
`Assets/DigiPhant/Art/Festival/`. The scene includes articulated
bottle gondolas, layered floating rocks, sakura trees, curved tile roofs,
lanterns, pennants, pavilion courtyards, lantern bridges, fountain bottles and waterfall
meshes. The existing illustrated station plates keep their **SERVED**
state and have a back and sidewall mesh traced from the texture's alpha
silhouette. A separate extruded marquee sits above the finish. The
drinking liquid and pour share the same stop and reset behavior.

The scene enables a festival skin for setup, play and results, and uses
URP bloom, a scene color grade and a baked reflection probe. The overcast
twilight panorama was generated with the built-in ImageGen tool with
this prompt. All foreground structures are real Unity meshes.

> Create a 2:1 horizontal equirectangular 360 environment skybox panorama
> texture for a high-end stylized cozy 3D Korean fantasy festival racing
> game. Sky only, no signs, no silhouettes, no rooftops, no ground, no
> stars, no text. Soft layered lavender and sapphire twilight in the
> zenith, pink peach sunset washing the equatorial horizon. Clusters of
> softly sculpted rose-pink volumetric cumulus, balanced negative space,
> little delicate warm cloud edge lighting and streaks. A small pale
> glowing sun just above the horizon around x=75%, subtle halo. Soft lilac
> fog and dreamy cotton clouds in the lower hemisphere to suit a floating
> islands game. Natural clouds with high detail but balanced saturation to
> support colorful neon props in front. Both horizontal ends connect
> seamlessly with soft lavender haze, especially at horizon. Flat full
> canvas environment map (equator centered vertically); cinematic game art.

Use **DigiPhant → Build Festival Preview Scene** to regenerate the preview
copy from the bottle village. Duplicate the variant before making manual
art edits that you want to retain through a rebuild. Use **DigiPhant →
Validate Festival Preview Scene** to check the art bindings, the full
course, drinking interactions and reset on the festival variant itself.

Unity 6000.6.10f1 rendered the game camera, the market and the finish arch
in an isolated copy. The festival validator passed all ten route legs and
the finish runout, camera following, collision stop and retreat, station
clearance and served-state reset. A separate Manual Play-mode check
confirmed that a sip reaches the game, crossing the finish exports JSON,
and restart restores the starting state. The batch editor did not
produce an interactive HUD screenshot. Live camera, recording, and
frame-rate checks on the target machine remain separate.

## Final performance scene

Open `Assets/DigiPhant/Scenes/Sojuphant_Festival.unity` in Unity
6000.6.10f1. This is also the enabled scene in Build Settings. The main
camera plays `Assets/bgm.mp3` on scene start at 30% volume and loops it.
`SojuphantGame` plays `Assets/Cheer-sound-effect.mp3` once after an
accepted sip, when **CHEERS!** appears.

In the saved Festival scene, the ordinary Drinker distance threshold is
0.50 shoulder widths and the direct threshold is 0.40. The direct path
accepts a hand that appears near the mouth, including when it enters
from outside the frame. The Game view debug card reads the same values
as the detector. To inspect them select **DigiPhant Controls → Gestures**.

Submission verification on December 6, 2026 used a separate Unity copy.
The Festival scene and audio references loaded, and the course, station and
finish validator passed. The Python bridge suite passed all 23 tests. These
checks cover the saved settings and automated gameplay.

## Current team controls and well gameplay

Open `Assets/DigiPhant/Scenes/Sojuphant_Festival.unity` for the festival
presentation or `Assets/DigiPhant/Scenes/DigiPhant.unity` for the bottle
village. Both scenes use the revised controls. Older control and gameplay
sections describe earlier iterations.

1. In Three Player, use the mirrored preview to stand in the labeled zones
   from left to right: **Drinker**, **Steerer**, **Navigator**. Steerer looks
   straight ahead with the head upright and arms relaxed for neutral.
   Navigator and Drinker have no neutral gesture to perform.
2. Navigator raises either wrist above the shoulder line and holds it
   there to walk. Lower it to stop. Steerer tilts their head left or right
   to turn, including while stationary.
3. Try the usual Drinker hand-to-mouth gesture away from a station. Look
   for **Go to a drinking well to sip**. Approach a well and repeat. The
   well wall stops the elephant outside the basin, and the trunk reaches
   in on its own. Watch for the ripple, falling liquid surface and brief
   cheek color. Move the hand away to rearm.
4. Sip at three different wells. After the third sip, wait for the
   elephant to fall and get back up. Cross the finish in the course
   direction to see the tipsy finish and orbiting stars. Select **Play
   again** to refill the wells and reset the run.

Use **Solo Camera** to isolate each role or **Manual** to test the course
with the **Forward**, **Left / right** and **Simulate drink gesture** controls. Enable
`Show Gameplay Debug` on `SojuphantGame` to jump to the next unserved
station. The **DEBUG ON** vision panel during setup and play shows both
wrist offsets, the forward command and movement block reason for
Navigator, head-roll angle and turn command for Steerer, and mouth
distance and gesture state for Drinker.

The scene flags and team role routing are in `DigiPhantController`,
`SojuphantRoles`, `SojuphantTeamControls` and `DigiPhantCameraPreview`.
The station prefabs contain the rim colliders shared by both scenes.
`SojuphantGame`, `SojuphantGameHud`, `SojuphantStation`,
`SojuphantPerformance` and `FestivalLiquid.shader` implement the sip and
finish presentation. The camera bridge, vision models and recording
pipeline use their existing entry points.

Unity 6000.6.10f1 passed camera, locomotion, role, Savannah and gameplay
validation. The locomotion capsule stopped outside all four well rims in
both scenes while remaining in sip range. The camera-free Festival Play
test checked the outside-well prompt, three simulated drink gestures,
lowering and emptying the liquid, third-drink recovery, finish collapse
and stars, JSON export, and restart. The bridge's 23 Python tests passed.
Live three-person camera gestures, the rendered effects and a fresh
performance recording still need a live session.

## In-game vision debugging

Vision debugging starts enabled each time you enter Play mode. Use the
**DEBUG ON · Turn off** button in the upper-right corner of the Game view
to hide the cards. The button stays visible and turns the cards back on
when clicked again. The optional **Details** button opens the full metric
list and wrist tuning. **F8** also toggles the cards while the Game view
has focus. In camera-based modes, the cards show the motion readout in
large type and the readiness check with its **MIN** or **MAX** threshold
below it. Each card identifies the source or reference, the resulting
command, and the current stop or trigger state. In Three Player, read the
cards in the same order as the mirrored zones. The amber **LAST DROP**
retains the failing check and its value for 2.5 seconds after recovery
while the motion readout stays live. During calibration the large camera
preview is fitted below the cards.
Turn debugging off before performance recording to keep the numeric
cards out of the capture. The toggle itself stays visible.

Navigator uses wrist confidence, Steerer uses head-roll confidence, and
the Drinker in group mode needs a fresh assigned pose
and has no neutral gesture requirement. If the bridge rejects a detected
body before assignment, its card can show the actual bridge confidence
against 0.50. That bridge value is the lowest confidence among both
shoulders in Upper body mode, or among shoulders and hips in Full body
mode. Older bridge packets still show the assignment status. Stop and
reconnect the camera in Unity to use the updated local bridge.

The Navigator's large number is the selected wrist's height change
relative to neutral. The lower rows show the gained input, dead zone,
travel and turn commands, speed, and the stop reason when available.
The Trunk Controller's number is signed vertical displacement from
neutral, estimated from the face and nose-holding wrist, with target
and applied trunk position separately. Both roles show raw height
before neutral is saved. The Drinker card shows hand-to-mouth distance
in shoulder widths, the near and direct thresholds, and the hold state.
A pose-only distance is identified explicitly if a hand is visible but
unmatched. A dash means there is no current measurement for that card.

The Navigator's wrist moves the elephant relative to its saved neutral
height. A wrist above the shoulder line can still be inside its calibrated
dead zone. The overlay shows the two anatomical wrists, normalized screen
Y (zero at the top), signal heights and confidence, the selected signal
and its neutral, gained displacement, and final travel, steering and
speed. The motion status indicates a calibration gate, tracking loss, an
active stop, or a physical movement block as appropriate. The preview
also draws detections that did not qualify for a role, so visible dots
alone do not establish that the Navigator is supplying input. Full-body
tracking may reject a pose with missing hips. Select **Use upper-body
tracking** if your framing cuts them off, then recalibrate.

For a Navigator-only correction, hold either wrist at a comfortable
resting level and click **Set left wrist neutral** or **Set right wrist
neutral**. This reassigns the control wrist and its height without
recalibrating head roll or the other roles. Raise and hold that same wrist
to check for sustained positive input. Lower it below neutral to check
reverse. If the gained delta barely crosses the dead zone, raise
**Navigator sensitivity** in the overlay. The change lasts for the
current Play session.

Unity normally reads the Pose wrist feature. If that feature becomes
unavailable, Unity can use the same wrist's shoulder-relative feature
when it was also visible at calibration, subtracting the matching
neutral before mapping speed. **Bridging a brief wrist gap** means the
last trusted input is momentarily being held or blended toward zero.
A longer gap or a contested role stops travel and requires the assigned
wrist at neutral before resuming. The same short dropout treatment
applies in Solo, Hybrid and Three Player. The existing head-roll angles,
gesture thresholds and drink events still use their role-specific rules.
