# Building the Game Rules

DES INV 202 / DesComp Project 2, Team Shokunin
Journal draft, 2026-11-30

[TITLE]

[GOAL]

---

## Starting from the board, not from the code

We had a FigJam board full of sketches, sticky notes and arrows. Three players, an elephant, a kitchen, mice, a chair, a meter. What we did not have was an order of events. I wrote out what I thought the game was, step by step, and asked the team to correct it. That took several rounds. Things that felt obvious on the board turned out to be undecided, like whether a miss costs a star or only costs time, and whether the sauce step was in or out.

The useful part of this was writing the rules down as a document before writing any code. We ended up with two files, one in Japanese and one in English, so the whole team reads the same rules. Every time a rule changed in a conversation, the document changed too.

[PICTURE]

---

## Rules first, graphics later

I built the rules as one component that counts and nothing else. It does not read the camera, it does not draw anything, and it does not know what a sushi looks like. It holds the step, the stock in hand, the pieces made, the stars, the timer. Everything else in the game talks to it.

This turned out to matter more than I expected. We could test the whole round long before any of the three players' inputs existed, and when the graphics were wrong, we knew the rules were not the problem.

[PICTURE]

---

## A test panel instead of three people

To try the rules I made a panel with buttons. The first version had six buttons, one for each thing a player could do. It was useless. Nobody could remember what to press, and walking through one plate took twenty presses of different buttons.

The second version had two buttons, SUCCESS and FAIL, and it finished a whole station in one press. That was too coarse. We could not see the individual steps, which is what we actually needed to check.

The third version is one press, one change on screen. Cutting one slice is a press. Putting the wasabi on is a press. The elephant sliding to the next station is a press of its own, because it is its own change on screen. A perfect plate is twenty three presses. This version is the one that let us agree on what the game does.

[PICTURE]

---

## The counting was invisible

For a while the game worked and showed nothing. The panel said "in hand 5, done 2" and the counter on screen never changed. Watching it, you could not tell it was a sushi game at all.

So the rules now send out a small signal every time something happens: a slice was cut, the wasabi went on, the tuna landed, a piece was plated, a piece was lost. A separate component listens to those and puts the food on the counter. The knife comes down. The slices pile up next to the board. The wasabi is ground on the grater and a dab of it flies onto the rice. Wasted food stays on the counter where it fell, because there is no bin in this kitchen and the mess is part of the score.

[PICTURE]

---

## Things that went wrong

**The floating food that nobody could see.** The tuna floats above the counter and the player drops it when it is over the rice. For about an hour it was invisible. I kept lowering it in the code and nothing changed, which made no sense. The reason was that a component already saved in the scene keeps the number it was given when it was added, so changing the default in the file does nothing to it. I had been editing a number that was never read. Now the component overwrites that number when it starts.

**The camera that turned.** The camera used to swing round to face each station. This game is about lining something up left and right, and a camera at an angle makes left and right lie. The camera now only slides sideways and moves straight in. It never turns.

**The camera that drifted.** Every time we stopped play, the camera stayed where the zoom had left it, and the menu that frames the kitchen worked out the framing from that shifted position. The framing got worse every run. The camera now puts itself back when play stops.

**The colours that would not change.** The kitchen was built in bright Overcooked colours. Changing them in the code did nothing, because the material files already existed on disk and were loaded instead of being rebuilt. The same class of mistake as the floating food: the value in the file was never the value being used.

[PICTURE]

---

## What a Japanese sushi bar actually looks like

The first kitchen was a bright European kitchen with a sushi counter dropped into it. Mint green walls, a chequered floor, primary coloured cupboard doors, a blackboard menu, a wall clock, a fire extinguisher.

Writing down what a sushi bar looks like, before changing anything, helped. Five colours only: pale untreated wood, dark brown structural wood, off white paper, indigo, black. The only saturated colours in the frame are the food itself, tuna red and wasabi green. The counter is the subject and its surface is kept empty. The background is dark, sparse and mostly empty wall. The floor has no pattern at all, because a chequered floor reads as a diner. Light is warm and pools on the counter while the back of the room stays dim.

[PICTURE]

---

## Where it stands

The rules run end to end. The elephant walks itself between the three stations, the food appears and is used up, the mice come and cost stars, the chair saves you, and the round can be walked through from the first cut to a finished plate. None of the three players' real inputs exist yet. The space bar and two buttons stand in for all three of them.

[VIDEO]
