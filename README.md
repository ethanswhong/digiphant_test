# Sojuphant

Sojuphant is a three-person motion-controlled Unity game. Navigator raises
either wrist to walk, Steerer tilts their head to turn, and Drinker brings a
hand to their mouth to trigger a virtual sip at a well.

## Performance and submission

**Team — West Koreans**

**Team members** — Ethan (Seung-Wook) Hong, Heeje Lee, Yunjin Tak

- [Shared team Git repository](https://github.com/ethanswhong/digiphant_test)
- [Festival performance scene](Assets/DigiPhant/Scenes/Sojuphant_Festival.unity)
- [Final Festival performance video (Google Drive folder)](https://drive.google.com/drive/folders/15WdJanq4G_-7URra9gwYsXzGnIZzb8Js?usp=sharing)
- [Earlier DigiPhant performance recording](https://drive.google.com/file/d/1okuIqFErf4iw3BogBS_06MYVXssV7z83/view?usp=sharing)
- [DigiPhant setup, testing and recording](DIGIPHANT_SETUP.md)
- [Sojuphant design](SOJUPHANT_DESIGN.md) and [vision integration](VISION.md)

Each student submits individually with their own name, the team name,
and the names of all three team members. Use the shared Git repository link
in all three submissions.

## Group Reflection

### Tested improvements

- **Calibration experience.** Neutral-pose silhouettes and marked standing
  positions in the mirrored preview helped players get ready during rehearsal.
- **Calibration reliability.** We tuned tolerance for brief tracking gaps.
  Once started, the countdown continued through those gaps and averaged the
  valid samples, making setup smoother during the live demonstration.
- **Camera visibility.** Scenery faded when it passed between the camera and
  the elephant, keeping the elephant visible during playtesting.

### Remaining limitations and next steps

- **Visual polish.** Station feedback and transitions from setup to gameplay
  could be more cohesive within the project's time and asset budget.
- **Tracking recovery.** Overlapping performers can briefly lose role input.
  We want to measure these dropouts and make control resume more smoothly
  when a player becomes visible again.
- **Elephant-trunk gesture.** The traditional Korean pose was expressive but
  hard to recognize consistently and added a task to drinking. We would
  revisit it as an optional visual response while keeping the hand-to-mouth
  control for drinking.

[Read the full group reflection](GROUP_REFLECTION.md)

## Run the performance scene

After restoring the dependencies below, open
`Assets/DigiPhant/Scenes/Sojuphant_Festival.unity` in Unity **6000.6.10f1**
and enter Play mode. Choose **Three Player** for the performance or **Manual**
for a camera-free check. In the mirrored camera preview, stand left to right
as **Drinker**, **Steerer** and **Navigator**. Steerer sets neutral with the
head upright. The Festival scene loops the background music and plays a
separate cheer each time a well accepts a drink.

## Restore a fresh checkout

From the student project root on macOS, with Python 3.14 installed:

```sh
git clone https://github.com/kommanderpi/studentstarter.git DigiPhantStarter
git -C DigiPhantStarter checkout --detach 4e6dab5271c618d1c0bfb2022c41c0d37cd8d69f
git -C DigiPhantStarter apply ../Patches/sojuphant-pose-mouth.patch
git -C DigiPhantStarter apply ../Patches/digiphant-camera-connection.patch
git -C DigiPhantStarter apply ../Patches/sojuphant-hand-controls.patch
curl --fail --location https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task -o DigiPhantStarter/Tracking/hand_landmarker.task
cp -R DigiPhantStarter/Elephant Assets/Elephant
cp DigiPhantStarter/Elephant.meta Assets/Elephant.meta
python3.14 -m venv DigiPhantStarter/Tracking/.venv
DigiPhantStarter/Tracking/.venv/bin/python -m pip install -r DigiPhantStarter/Tracking/requirements.txt
DigiPhantStarter/Tracking/.venv/bin/python -m pip check
```

Run the copy commands on a clean checkout before opening Unity. Preserve the
tracked `Assets/DigiPhant` folder. The pose model and Python scripts come from
the pinned clone under `DigiPhantStarter/Tracking`. The patches add the optional
Sojuphant gestures and managed camera startup. On macOS, the
first **Enable Camera** builds the local camera helper using Xcode Command Line
Tools.

The repository includes the Unity scene, custom scripts and mappings,
their metadata, Packages and ProjectSettings, and the Python patches.
Restore the supplied elephant assets and MediaPipe pose model from the
pinned starter above. Unity caches, build output, local Python environments,
recordings and intermediate recording frames stay outside Git.
