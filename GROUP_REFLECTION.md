# Group reflection

## Calibration experience

**Tested improvement.** We added neutral-pose silhouettes and marked each
role's standing position in the mirrored preview. During rehearsal, these
cues made it easier to find our spots and get ready before the countdown.

**Remaining limitation.** We focused our time on getting the shared
controls ready for the performance. A further visual pass could make
station feedback and the transitions between setup and gameplay feel
more cohesive within the project's asset budget.

## Calibration reliability and tracking recovery

**Tested improvement.** We tested and tuned how much tracking loss
calibration could tolerate. Once the countdown started, intermittent pose
loss no longer restarted it. The system averaged the valid samples it
collected during the countdown. That made setup smoother during the live
demonstration.

**Remaining limitation.** If performers overlap, the camera can briefly
lose one role's input. The game eases the last valid movement command
during a short gap. We want to measure how often each role drops out and
improve how control resumes when the performer becomes visible again.

## Camera visibility and gesture design

**Tested improvement.** We made intervening scenery fade as it crossed
the camera's view of the elephant. During playtesting, the elephant
remained visible through parts of the course where scenery had blocked it.

**Remaining limitation.** The traditional Korean elephant-trunk pose was
expressive but difficult for the camera to recognize consistently. It
also added a second task to drinking. We would like to try it again as an
optional gesture that adds a playful visual response while keeping the
current hand-to-mouth control for drinking.
