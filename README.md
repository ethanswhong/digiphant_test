# DigiPhant Unity project

Open `Assets/DigiPhant/Scenes/DigiPhant.unity` in Unity **6000.6.10f1**.
See [DIGIPHANT_SETUP.md](DIGIPHANT_SETUP.md) for setup, live testing and recording, and [VISION.md](VISION.md) for merging vision into another game UI.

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

## Project and performance links

- [Student project repository](https://github.com/ethanswhong/digiphant_test)
- Drive performance video: https://drive.google.com/file/d/1okuIqFErf4iw3BogBS_06MYVXssV7z83/view?usp=sharing
