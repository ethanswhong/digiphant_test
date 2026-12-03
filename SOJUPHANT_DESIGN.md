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

## Phases 4–6 gameplay

The Savannah scene includes four stations with original procedural basins,
visible liquid, bilingual placards, and unbranded bottles.

| Station ID | Beverage | Approach |
| --- | --- | --- |
| `soju-entry` | Soju · 소주 | Beside the first westbound straight |
| `makgeolli-west` | Makgeolli · 막걸리 | Outside the western straight |
| `maekju-south` | Maekju · 맥주 | Outside the southern straight |
| `soju-east` | Soju · 소주 | Outside the eastern straight |

`SojuphantGame` subscribes to `DrinkRequested`. It accepts a virtual sip
only in range of an unserved station, with a lowered active trunk (or its
brief grace window), and at low travel speed. The travel root is the range
reference. The default station radius is 5.2 units, the applied trunk
position threshold is −0.42, grace is 0.40 seconds, and maximum
sip speed is 0.9 units per second. The nearest unserved basin takes
precedence when zones overlap. A served station stays served for the run.

An accepted sip drains the animated liquid, marks the placard **SERVED**,
plays an original synthesized chime and displays **CHEERS!** with the existing
head dip and fill effect. Rejected gestures show the reason. The HUD keeps the
drink count, visual tipsiness, and timer separate from pose debugging.

Tipsiness changes the size of two locally attached cheek patches and
introduces floating stars at higher progress. It leaves travel speed,
steering and gestures intact. Crossing the decorated finish plane from the
route side ends the run regardless of drinks served. A tipsy finish rolls
the visual rig sideways and keeps its baked mesh above the course floor.
A sober finish gives a small head salute. **Play again** restores the
starting pose, camera, empty session log and all four stations.

Each run has its own JSON file with UTC timestamps, mode, station IDs,
approaches, accepted and rejected attempts with reasons, station durations
and completion time. Debug actions mark the run as such in the export.
Manual, Solo, Hybrid and Three Player use the same gameplay subscriber.

The automated checks passed the full route, all four station approaches,
sip gating and duplicate rejection, and both finish outcomes. A separate
camera-free Play-mode smoke test exercised a manual sip, a finish crossing,
JSON export and restart. Live performer timing, the rendered finish and
audio, and a fresh performance recording remain interactive checks. See
[the setup guide](DIGIPHANT_SETUP.md#sojuphant-phases-46-gameplay) for the
test steps and modified files.
