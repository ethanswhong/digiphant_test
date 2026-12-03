# Sojuphant design

Three performers steer one elephant around the Savannah Course. The Navigator
controls travel and turning, the Trunk Controller shapes the trunk, and the
Drinker signals a virtual sip. All drinks and effects are simulated. The three
inputs should feel distinct and the performers should be able to coordinate
while watching the same steady camera.

## Phase 3 controls

| Role | Camera input | Gameplay-facing signal |
| --- | --- | --- |
| Navigator | P1 neutral-relative head roll for steering and calibrated wrist height for forward/reverse | `SojuphantRoles.NavigationPosition`, `Forward`, `Steering` |
| Trunk Controller | P2 Korean elephant-trunk pose (코끼리 코). Hold the nose with either hand and lift or lower the head slightly | `TrunkActive`, smoothed `TrunkPosition`, `TrunkLowered` |
| Drinker | P3 move a loosely cupped hand from away to close to the mouth, then release away | `DrinkRequested`, a discrete event from either input source |

`TrunkPosition` ranges from −1 (lowered) to +1 (raised) with the resting
pose at 0. `TrunkLowered` requires a live or manual activation and a smoothed
position of −0.5 or lower. This is a normalized intent signal. The seven
existing trunk joints each bend around one local axis by up to 12 degrees in
the existing mapping. There is one controlled degree of freedom across the
chain. Gait and rest pose can change the actual tip position.

Pose wrists associate detected hands with existing performer IDs. Ambiguous
assignments produce no gesture input. The selfie preview flips the video and
landmark positions only. In Three Player, labeled zones in the mirrored preview guide the starting
positions. From left to right the roles are P3 Drinker, P2 Trunk and
P1 Navigator. Each zone assigns its role to its current occupant. A contested zone stops producing input. A detected occupant change requires a fresh neutral calibration. The large preview remains visible through calibration.

Either hand can control a role. Navigator travel locks to the higher visible
wrist at neutral calibration. If that wrist is lost, travel stops and only
the same wrist at neutral can resume it. Use a new calibration to switch
hands. Steering remains independent. Finger travel is experimental.

The Trunk Controller holds the nose with either hand and can thread the
opposite arm through the bend as part of the performance. The detector uses
nose proximity, calibrated shoulder-relative vertical landmark displacement,
hysteresis and a short occlusion grace period. Small upward motion raises the
trunk, small downward motion lowers it, and
releasing the nose eases the trunk back to neutral. The opposite arm has no
control requirement. Face landmarks drive the control when available, with
the calibrated nose-holding wrist as a fallback. Separate up/down gain and
range make a small gesture sufficient while the performer watches the screen.
The Drinker uses the same hand from
arming to completion, emits one attempt and rearms after that hand moves away.
Manual and Hybrid route inputs through the same role signals.

Future gameplay should subscribe to `DrinkRequested` and read the current
travel and trunk state in the callback. The event represents an attempt,
which a station may accept or reject.

## Phase 4 stations

- Place large, well-like basins on both sides of the route. Keep the travel
  lane and pivot areas clear and leave a comfortable approach from either
  direction. Use an interaction zone that extends into the adjacent lane.
- Give each basin a legible drink sign and a distinctive stylized container.
  Candidate stations include Korean soju, makgeolli, and beer. Use clear shapes
  and labels so performers can recognize them from the fixed camera.
- Use a horizontal zone around each station and measure distance from the
  elephant's travel root. Start prototyping with a 3–4 unit zone radius,
  then tune from each approach. Light the station or show an indicator as
  soon as the elephant is in range.
- Count a successful virtual drink when a new `DrinkRequested` event arrives
  while the elephant is in the zone and `TrunkLowered` is true. Allow the
  Navigator to stop anywhere in the zone. The trigger should work without
  aiming the trunk tip, gripping a glass, or touching a collider.
- Give separate feedback for being in range, reaching the trunk position,
  and a successful virtual sip. If zones overlap, select the nearest
  available station deterministically and make that selection visible.
- Later phases can add virtual consumption, tipsiness, and a theatrical
  finish-line collapse. The Phase 2 scene exposes inputs and events only.
