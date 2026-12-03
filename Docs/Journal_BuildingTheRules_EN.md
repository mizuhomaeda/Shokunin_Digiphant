# Building the Game Rules

DES INV 202 / DesComp Project 2, Team Shokunin
Journal draft, updated 2026-12-02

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

## The one rule we had to settle before anything else

Five pieces make one plate. The question nobody had answered was what happens when the fish runs out at three. The first version served whatever was on the board, which meant three pieces counted the same as five, and the players had no reason to care about the two they lost.

The rule we agreed on is that a plate is never served short. The board is a running pile, not a basket that is emptied every lap. If the fish runs out with four or fewer on it, the elephant walks back and cuts more, and the part plate sits there the whole time. Anything over five stays and becomes the start of the next plate, so nothing a player made is ever thrown away for being in the wrong lap.

Writing this down was worth the hour it took. Almost every later change had to be checked against it.

[PICTURE]

---

## Nothing was moving the elephant

The game had a method that moved the elephant to the next station. The test panel called it. The menu command that walks the rules called it. Nothing in the actual game called it at all.

A real round with real players would have stopped dead the moment the first station ran out of work and stayed there until the clock ran out. We never saw it because the test panel was hiding it: its SUCCESS button turned into NEXT when a station finished, and pressing it again moved the elephant. The panel had taught us a shape the game did not have.

The station moves itself now, after a pause of about a second. The pause needed something in it, because a second of a game not responding reads as a game that has broken rather than one that has just been beaten, so it says DONE, says where the elephant is going next, and draws the length of the wait as a bar that fills.

[PICTURE]

---

## Aiming at one place and hitting another

Playing it properly turned up a whole family of the same mistake.

The fish was judged against the middle of the station while it appeared on whichever bed of rice was next in line. Dropping it over the bed you were aiming at failed. Dropping it in the middle worked and the fish appeared somewhere else. The geta had exactly the same fault. Nothing on screen admitted any of this, and because every button on the test panel wrote its result straight into the rules instead of going through the real components, none of our testing could have found it.

The drop is judged against the place the food is going now, and a red arrow marks that place. The geta also shows a dashed outline as wide as the window, read from the component that does the judging so it cannot promise something the rules will not honor. The test panel has one button that presses for real, through the meter and the floating food, and prints the distance and the window as numbers.

The bed bookkeeping had its own version of this. The working bed was counted from the pieces finished, and a bed buried in wasabi finishes no piece, so a ruined bed stayed the working bed. Two heaps of wasabi could land on one bed, fish could be laid on a bed already written off, and the last bed of the five was never offered at all. Beds are counted by beds finished with now, however they ended.

[PICTURE]

---

## The room was bright because the walls were

The kitchen looked like a bright room with a sushi counter in it, and turning the lights down did not help. Three things were doing it.

The ambient light was left at the Unity default, which fills every surface evenly from the sky, so no lamp in the room could ever be brighter than its surroundings. The tone mapper was ACES, which has a strong S curve in it: it crushes the dark end, rolls the bright end off hard, and shifts color as it compresses, which on a pale counter under lamps is a white blowout that swallowed the rice and every word printed over it. A vignette and a warm color filter were painting the rest of the atmosphere on, which read as sepia.

Looking at reference photographs of real sushi bars made the actual answer obvious, and it is not a lighting setting. The walls are dark and the counter is pale. The counter is not lit brighter than the room so much as made of something paler than it. A room built out of pale surfaces cannot be made dim by turning the lights down, because the counter goes down with everything else and that is the one surface the players have to read.

The walls and floor went from 0.93 to about 0.19, the counter stayed pale, the tone mapper went to Neutral, and the vignette and the color filter came off. The corners go dark on their own now, because the lamps do not reach there.

[PICTURE]

---

## Reading the screen from across a room

Three people stand two meters back from the screen with their hands in the air. Almost everything on the display was 13px white at 42 percent opacity sitting straight on a lit counter, which at that distance is not faint, it is absent. One line of it had never been read by anybody.

The fix was dull and mechanical: nothing smaller than 30px, full strength white, a hard shadow behind every word that has to be read in a hurry, and one dark panel for the line that says what to do right now. The panel is the only one on the display, which is what separates what to do now from every other number on screen.

The stars were a separate problem. They were in the top left corner, which is exactly where the tracking panel draws a black column down the side of the screen while the game is running, so the one reading that says how close the shop is to closing had been invisible the entire time.

[PICTURE]

---

## Rules the team cannot forget

Three people on three laptops editing one Unity project. Almost nothing that goes wrong is a bug. What goes wrong is two people changing the same file.

Telling each other not to commit the scene file did not work and was not going to start working, partly because the person running the commit is usually an AI assistant that was not in the conversation where we agreed it. The rules are enforced now instead of remembered. A committed hook refuses any commit containing a Unity scene and prints the command to take it back out. A committed attributes file stops git trying to merge two versions of generated scene YAML. Both are written down in a document aimed at a teammate's assistant rather than at the teammate.

Per file ownership turned out to be the one thing that cannot be shared this way, because in git "ours" and "theirs" mean whoever is running the merge, not whoever owns the file. The same line would mean the opposite thing on the owner's own machine. Each person sets that one locally.

[PICTURE]

---

## Where it stands

The game is finished apart from the three players' inputs. Five stages, a start screen that holds everything until somebody presses START, a motion check on that screen that lights up when the camera actually sees a move, clear and fail screens, the carry over, the stars, the mice, the lighting, and sound. The music is generated at startup rather than imported, a koto built out of a buffer of noise over a taiko, which changes to a faster version of itself while a round is running.

What is left is not building. P2's trunk gesture exists and does not fire, for a reason we could write down and hand over: the open hand test fails partway through the sweep, which empties the sample history the motion test needs. P1's clap and P3's props have no detector yet. After those land there are two things left, and only one of them is work. Adding each new component to the menu command that builds the scene is a line each. The other is balance, and that one needs three people in a room.

[VIDEO]

## P1 clap handoff

December 3, 2026

- **Register P1.** During the neutral countdown, P1 shows an open palm with their face visible. The webcam overlays for P1 turn purple. One hand is enough. P2 still uses a fist to register in solo mode and opens that fist to swat.
- **Test the clap.** Once neutral is saved, curl the four fingers of either hand inward. The thumb can stay out. Curling both hands together counts as one clap. Open the same hand again before repeating. The title screen switches from **P1 open hand** to **P1 clap success** and back. **P1 clap hands seen** stays unchecked until the first real clap. The tracking panel shows the running count and how many fingers it sees curling on each hand.
- **Play the meter.** P1's curl stops the moving marker on cutting, wasabi, tuna drops, and serving. A clear curl is processed on its first detected camera frame, before the marker advances for that Unity frame. Green fills at least 30 percent of each timing bar and matches the hit window. The bar stays at the same height when NIGIRI switches from wasabi to tuna.
- **Read the result.** Green completes the action and flashes neon-green stars with **SUCCESS!!**. Yellow shows a sad face with **SO CLOSE!**. Red shows an angry face with **TRY AGAIN**. Yellow and red hold the marker for one second and then resume at the same spot with the same piece and target. The developer panel's **CLAP** button uses the same meter and drop logic.
- **Read the stage total.** **P1 CLAPS** appears below the other end-of-stage stats. It counts detected claps during that stage, including missed attempts, and excludes title-screen practice.
- **Play with P2.** Mouse attacks are back on. P2's open-hand swat still knocks away one mouse in range. In a solo P1 test, use **T** to swat.

After pulling, copy `TeamTracking/bridge.py` to `DigiPhantStarter/Tracking/bridge.py`. Stop any bridge started in Terminal, then restart Play so Unity loads the updated copy. No scene rebuild is required for an already playable kitchen.
