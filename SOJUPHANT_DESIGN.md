# Sojuphant design

**Milestone status — Success, approved by the project owner on December 2, 2026.**
The approved checkpoint includes the split team controls, automatic well
interaction and tipsy finish in the Festival scene. See the setup guide for
the verification record and play instructions.
[Current controls and well gameplay](DIGIPHANT_SETUP.md#current-team-controls-and-well-gameplay)

Three performers guide one elephant around the Savannah Course. All drinks
and effects are simulated. The camera preview and vision cards use the same
mirrored role positions.

## Current team controls

| Role | Camera input | Gameplay signal |
| --- | --- | --- |
| Navigator | Raise either tracked wrist above the shoulder line. Hold it there to keep walking forward. | `Forward` |
| Steerer | Set neutral looking straight ahead, then tilt the head left or right. | `Steering` |
| Drinker | Bring either hand close to the mouth, then move it away to rearm. | `DrinkRequested` |

The scenes use a shoulder-relative zero for walking and the existing
neutral-relative head-roll mapping for turning. A brief wrist dropout eases
the walking command. A tracked wrist coming down stops it. In Three Player,
the mirrored preview shows Drinker, Steerer and Navigator from left to
right. Neutral calibration samples only Steerer, using the arms-relaxed
silhouette. Solo Camera can test each role, and Hybrid provides the other
roles as manual inputs. The existing `Trunk` enum slot is used for Steerer
to preserve serialized role selection.

## Earlier Phase 3 controls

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

`SojuphantGame` subscribes to `DrinkRequested`. In the current scenes, a sip
is available when the travel root is in an unserved station's approach
zone, usually within 5.2 units of its center. The nearest unserved basin
takes precedence when zones overlap. Outside a zone the HUD directs the
player to a well, and each station can be served once per run. A solid ring
around the rim stops the locomotion capsule outside the well. The elephant
briefly stops walking and uses its trunk joints to reach the liquid.

The liquid shader adds moving highlights and a ripple at the trunk tip.
The surface pales, shrinks and lowers into the well. An accepted sip marks
the placard **SERVED**, plays a synthesized chime and displays **CHEERS!**.
The HUD keeps the drink count, visual tipsiness and timer separate from
pose debugging.

A sip briefly colors both cheeks. On the third sip, the elephant stumbles,
falls and gets back up before returning control. Crossing the finish plane
from the route side ends the run regardless of drinks served. A tipsy
finish adds a wobble, settled fall, muted blush and orbiting stars. A sober
finish gives a small head salute. **Play again** restores the starting
pose, camera, empty session log and all four stations.

Each run has its own JSON file with UTC timestamps, mode, station IDs,
approaches, accepted and rejected attempts with reasons, station durations
and completion time. Debug actions mark the run as such in the export.
Manual, Solo, Hybrid and Three Player use the same gameplay subscriber.

See the setup guide for verification and the manual test sequence.
[Current controls and well gameplay](DIGIPHANT_SETUP.md#current-team-controls-and-well-gameplay)
