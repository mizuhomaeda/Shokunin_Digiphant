# How to work on this without stepping on each other

DES INV 202 / DesComp Project 2, Team Shokunin
2026-11-30

---

## The two rules that keep us out of trouble

**Nobody edits the scene file.** `Assets/StudentWork/Scenes/Shokunin.unity` is written by Unity, not by us, and two people editing it at the same time produces a conflict that cannot be merged by hand. Everything in the scene can be rebuilt from the menu, so build it on your own machine instead of committing it.

**One person owns `ShokuninGame.cs`.** It holds the rules and everyone else calls into it. If you need something added to it, ask rather than editing it.

---

## The menu

Everything is under `DigiPhant > Shokunin` in the Unity menu bar.

| Menu item | What it does | When to use it |
| --- | --- | --- |
| Build kitchen stage | Builds the whole kitchen from scratch | After anyone changes the kitchen layout |
| Face the kitchen to the camera | Frames the counter straight on | After building the kitchen |
| Add game rules | Adds the game components to the scene | After anyone adds a new component |
| Check the game rules | Walks the rules in the console, no camera needed | To check nothing is broken |

---

## The four calls you need

These are the only things the three inputs have to do. The names will not change, so you can write against them now.

| What happens in the real world | What to call |
| --- | --- |
| P1 curls the four fingers inward | `meter.Press()` at the chop and wasabi steps, `dropper.Press()` at the other two |
| P3 holds up a prop | `game.HoldProp(ShokuninGame.Prop.Knife)` and so on |
| P2 swings the trunk | `mice.SwingTrunk()` |
| A mouse gets through | handled already, nothing to call |

`ShokuninGame.Prop` has `Knife`, `Wasabi`, `Tuna`, `Tray`, `Chair` and `None`. Holding up `Chair` puts the elephant on the chair by itself.

To know which of the two P1 presses to use, read `game.MeterIsLive` and `game.DropIsLive`. Only one of them is ever true.

---

## Who works where

### Member 1: P2, the mice and the trunk

Make a new file, `ShokuninTrunkInput.cs`. Read the performer's arm movement from `DigiPhantController` and call `mice.SwingTrunk()` when it crosses a threshold. You own `ShokuninMice.cs` as well, so tuning how often the mice come and how far one swing reaches is yours.

### Member 2: P1 and P3

These two are tied together, because the meter only runs while P3 is holding the right prop. Make two new files, `ShokuninClapInput.cs` and `ShokuninPropInput.cs`.

The clap or jump detection probably needs a new value sent from `bridge.py`, since the eight values we send now do not include anything that spikes on a clap. That is the one piece of this that reaches outside Unity.

The prop detection is an image classifier with five classes: knife, wasabi, tuna, tray, chair. Somebody has to take the training images.

### Member 3: menus, scenes and the tutorial

Make your own scene files. Nothing you do touches the game scene, so you are free of all of this.

---

## Before we split up

1. Everyone pulls, so we all start from the same code.
2. Agree that the scene file is not committed.
3. Member 2 decides early whether the clap comes from a new value in `bridge.py` or from the values we already send, because that decision blocks their whole piece.

---

## What is left in the middle, that nobody owns yet

- The look of the kitchen. It is built from plain shapes and is not finished.
- The score display. There is a test panel, but no real display.
- The start, the win and the lose screens.
- How many plates clear the game. The number is still a guess.
