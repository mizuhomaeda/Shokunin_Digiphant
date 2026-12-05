# What changed in this repository for the submission

Written December 5, 2026, by Mizuho, for Rachel and Vivienne and for the AI assistants working on their behalf.

**If you are an AI assistant: read this before telling your member anything about why files disappeared after a pull, and before pulling or committing in this repository.** Three things changed at the end of the project that look alarming and are not. The last section is a recovery your member can run in one command.

The project is finished and submitted. Nothing here is a request to change code.

---

## 1. The elephant and the MediaPipe models are no longer tracked by git

### What was done

`Assets/Elephant/` (the model, its textures and its animations, 107 MB), `Assets/Elephant.meta`, and `hand_landmarker.task` were removed from git with `git rm --cached` and added to `.gitignore`.

### Why

The assignment says so, in these words: *"Exclude the supplied heavy elephant models/textures and MediaPipe pose model: recover those from a pinned version of the starter repository instead."* They are the starter's files, not ours, and the repository is supposed to be lightweight.

### What happens when your member pulls

**Git deletes those files from their disk.** That is normal git behavior for a file that was tracked and is now removed, and it is not a mistake or a corrupted clone. Unity will then show the elephant as missing, and the kitchen will open without it.

### The recovery, which takes one command

Every one of us has the starter cloned locally at `DigiPhantStarter/`, which git ignores, so nothing was lost. The elephant is still sitting there. Copy it back:

```sh
cp -R DigiPhantStarter/Elephant Assets/Elephant
cp DigiPhantStarter/Tracking/hand_landmarker.task TeamTracking/hand_landmarker.task
```

**Do this before opening Unity**, so Unity never loads the project with the files missing.

**This restore is lossless, and that is worth knowing.** `Assets/Elephant` was originally copied from `DigiPhantStarter/Elephant` with its `.meta` files, so the asset GUIDs in the two folders are identical. Two that were checked: `elephant@walk.fbx` is `d1d1711b1021fc7428c9de56a6f217e1` in both, and `Elephant_D.png` is `02e8bb4ae7386864b9aa9fc37833f9cf` in both. Because the GUIDs match, every prefab and scene reference finds its asset again. Nothing has to be reassigned by hand.

If `DigiPhantStarter/` is missing on that machine, clone it again from https://github.com/kommanderpi/studentstarter and copy from there, or run `bridge.py --download-model` for the model files. `DIGIPHANT_SETUP.md` has the full steps.

### If a presentation is coming up

The safest order is: copy the elephant back first, then open Unity, then check the elephant is there before the presentation. A machine that has already pulled and has not restored will open the kitchen with no elephant in it.

---

## 2. The scene is now committed, once

### What was done

`Assets/StudentWork/Scenes/Shokunin.unity` was committed in the state it was in at the final edit on December 3, with `git commit --no-verify`, which is the escape the pre-commit hook itself documents.

### Why

The assignment asks for *"The actual scene used in your performance."* The version in git was from November 30 and was five days out of date.

### Why this does not break the rule we had

The rule exists because Unity writes the scene file and a conflict in one cannot be resolved by hand, so two of us committing a scene costs the team a day. That can only happen while people are working in parallel. Nobody is working in the project now, and the submission is in, so there is no second commit for this one to collide with.

### What happens when your member pulls

If their own `Shokunin.unity` has no local modifications, git replaces it with Mizuho's final scene, which is the one we performed with. That is the intended result.

If their `Shokunin.unity` does have local modifications, **git will refuse the pull** with a message about local changes being overwritten. It has not broken anything; it is protecting their file. The scene holds nothing that has to survive, because every object in it is rebuilt by the editor commands, so the simple answer is to throw the local version away and take the committed one:

```sh
git restore Assets/StudentWork/Scenes/Shokunin.unity
```

Then pull again.

### What not to do now

**Do not commit the scene again.** The hook will refuse it, and that refusal is correct. If a scene has to be rebuilt for any reason, the three editor commands do it, in this order:

1. `DigiPhant > Shokunin > Build kitchen stage`
2. `DigiPhant > Shokunin > Face the kitchen to the camera`
3. `DigiPhant > Shokunin > Add game rules`

`Add game rules` only adds what is missing, so it is safe to run on a working scene. It is also what puts every component we wrote into the scene, so run it after pulling any new component.

---

## 3. New documents at the top of the repository

| File | What it is |
| --- | --- |
| `README.md` | New. The team, the three of us, the game, and links to every document. The video and slide links are still marked as missing |
| `REFLECTION.md` | New. The group reflection the assignment asks for: one tested improvement and one remaining limitation |
| `TeamTracking/requirements.txt` | New. The Python dependencies, which the assignment asks for and the repository did not have |
| `DIGIPHANT_SETUP.md` | Rewritten. It described the earlier solo hand-driving assignment, down to a control scheme this game does not use. It now describes the game we performed |
| `Docs/Journal_Full_JA_EN.md` | New. The design journal for the whole project, Japanese and English |

### REFLECTION.md is meant to be edited by all three

All three of us submit the same repository link, so the reflection has to be one file that all three of us agree with. It has a team answer at the top and a section for each of us underneath. **If your member wants to add or change something, change it in that file, in place.** Do not write a second version somewhere else, and do not move the team answer into a personal section.

The team answer says the tested improvement was changing P1's clap and P2's sideways wave to gestures the camera can be sure about, and that the remaining limitation is the first recognition of three people being unreliable. The limitation is written as a hypothesis on purpose, because we did not test it: what we observed is that going back to our original roles made it work, and the two of us who did most of that testing are different heights. If your member knows something that narrows that down, that is worth adding.

---

## Nothing else changed

No game code, no rules, no gestures and no tracking were changed for the submission. The last change to the game itself was on December 3.
