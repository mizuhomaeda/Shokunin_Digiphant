# Shokunin Digiphant

**Team Shokunin** — Mizuho Maeda, Rachel Li, Vivienne Lu

DES INV 202 / DesComp, Digital Twins, Project 2. Final edit December 3, 2026.

A co-op sushi game for three players who drive one elephant. The three of us stand side by side in front of one webcam, and each person's body moves a different part of the same elephant. If one of the three does nothing, the elephant cannot make sushi.

| Player | Move | What it does |
| --- | --- | --- |
| P1 | Curl the four fingers inward | Stops the timing bar: cutting, wasabi, the fish, and serving |
| P2 | Open hand, swing sideways | Swings the trunk at the mice |
| P3 | Hold a prop up to the camera | Hands the next prop to the station, and the chair |

Five stages, one more plate to serve on each. Five Michelin stars, and one star comes off every time a mouse reaches the food. When the stars run out, the shop closes.

## Video

<!-- TODO: paste the performance video link here before submitting. -->

**Performance video:** (link to be added)

## Documents

| Document | What is in it |
| --- | --- |
| [DIGIPHANT_SETUP.md](DIGIPHANT_SETUP.md) | How to set this project up and run it, and what we changed in the starter |
| [Docs/GameRules_EN.md](Docs/GameRules_EN.md) | The rules of the game, in English |
| [Docs/GameRules_JA.md](Docs/GameRules_JA.md) | The rules of the game, in Japanese |
| [Docs/Journal_Full_JA_EN.md](Docs/Journal_Full_JA_EN.md) | The design journal for the whole project, in Japanese and English |
| [Docs/Journal_BuildingTheRules_EN.md](Docs/Journal_BuildingTheRules_EN.md) | The journal kept while the rules were being built |
| [REFLECTION.md](REFLECTION.md) | The group reflection: one tested improvement and one remaining limitation |
| [Docs/MediaPipe_Setup_And_P3.md](Docs/MediaPipe_Setup_And_P3.md) | The tracking setup and P3's prop camera |
| [Docs/TrunkGesture_Findings.md](Docs/TrunkGesture_Findings.md) | Why the first trunk gesture never fired, written down when we changed it |
| [Docs/Git_Rules.md](Docs/Git_Rules.md) | How the three of us work in this repository |
| [Docs/Submission_Changes_ForTeammates.md](Docs/Submission_Changes_ForTeammates.md) | What changed at submission time, and how to restore the elephant after pulling |
| [Docs/HandOff_EN.md](Docs/HandOff_EN.md) | What each member needs from the others |
| [JOURNAL_2026-11-21.md](JOURNAL_2026-11-21.md) | The work log from the hand drive, before the team's game started |

**Presentation slides:** https://canva.link/7bp24944pgoitwe

**Process documentation:** https://app.notion.com/p/Shokunin-Documentation-42e935246039801c8966ea72111ec071

## What is in this repository

- `Assets/StudentWork/` — everything we wrote: the rules, the kitchen, the display, the editor commands that build the scene, with their `.meta` files
- `Assets/StudentWork/Scenes/Shokunin.unity` — the scene used in the performance
- `Assets/DigiPhant/` — the starter's runtime, with our changes to the controller and the camera preview
- `TeamTracking/` — our Python: `bridge.py` for the bodies, `PropTraining/props.py` for P3's props, and the model we trained
- `TeamTracking/requirements.txt` — what to install to run the Python
- `Packages/`, `ProjectSettings/` — the project configuration

## What is not in this repository, and how to get it back

The supplied heavy files are left out on purpose, as the assignment asks. Get them from a pinned version of the starter repository, https://github.com/kommanderpi/studentstarter, and copy them in:

| What is missing | Where it goes |
| --- | --- |
| The elephant model, its textures and its animations | `Assets/Elephant/` (with `Assets/Elephant.meta`) |
| The MediaPipe hand model, `hand_landmarker.task` | `TeamTracking/` and `DigiPhantStarter/Tracking/` |
| The MediaPipe pose model, `pose_landmarker_full.task` | `DigiPhantStarter/Tracking/` |

`DIGIPHANT_SETUP.md` has the steps. `bridge.py --download-model` fetches the MediaPipe models on its own if they are missing.

Also left out: Unity's `Library`, `Temp` and `Logs`, build outputs, the local Python `.venv`, and recordings.

One thing to be honest about: those heavy files were committed early in the project and we removed them at the end, so they are gone from the current version but still sit in the repository's history. We did not rewrite the history, because all three of us have clones of it.

## Running it

The short version is below. `DIGIPHANT_SETUP.md` has the full steps and what to do when something does not work.

1. Open `Assets/StudentWork/Scenes/Shokunin.unity` in Unity 6000.6.10f1.
2. Press **Play**. Unity starts the body tracking and P3's prop camera on its own.
3. Choose **3 people**, then **Camera**.
4. Stand side by side, one person per third of the camera view.
5. Press **SET NEUTRAL POSE** and hold still for the ten second count.
6. Press **START**.

Every move can also be tested from the keyboard with nobody in front of the camera. Press **H** in the game for the list.
