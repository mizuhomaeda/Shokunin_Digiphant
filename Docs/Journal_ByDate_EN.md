# Design journal by date — Mizuho Maeda

DES INV 202 / DesComp, Digital Twins (Shokunin Digiphant). Team Shokunin: Mizuho Maeda, Rachel Li, Vivienne Lu.

My part of the project: the game rules, the kitchen interior, the on-screen display, and the tutorial. The other two members own the body tracking.

Each entry below is one frame on the board. The dates are the days I actually worked, taken from the commit history of our repository.

---

## November 24, 2026 — Deciding the rules on paper before writing any code

**What I did.** I set up the Unity project and decided the rules of the game before writing any code. I decided how many steps it takes to finish one piece of sushi, and which player does what in each step. I settled on three steps: cut the fish, put wasabi on the rice and lay the fish on top, and plate it on the geta.

**The decision I made in the code.** I put every rule in one file, and every other file asks that file. If a display file keeps its own copy of a rule, the same thing is decided in two places, and fixing one leaves the other one old.

**Why this mattered.** This project has three people driving one character, so a rule that disagrees with itself would look like a tracking bug instead of a rules bug.

**Images for this frame.** Photo of the paper notes / cutting board sketch, screenshot of the first Unity scene.

---

## November 29, 2026 — Handing the tracking bridge to the team

**What I did.** I reworked the Python tracking bridge for our team and shared it, and wrote the first team documents so the three of us were working from the same instructions.

**What I learned.** The same `bridge.py` file lives in two places, inside our repository and inside the starter folder that Unity actually runs. It has to be copied again after every pull, or the old version keeps running and the symptom looks like a broken gesture.

**Images for this frame.** Screenshot of the bridge running with the camera window, screenshot of the team doc.

---

## November 30, 2026 — Building the kitchen from a command instead of by hand

**What I did.** I built the kitchen stage, the chef hat, and the elephant's sideways movement, and turned the rules into working code with a visible counter on screen.

**The iteration.** I did not place the kitchen by hand in the Unity scene. I built it from a menu command instead, because a Unity scene file always breaks when a team merges it. We decided to keep the scene out of git entirely. When I want to change the layout now, I change the command.

**What this cost later.** The kitchen lights are created by that command and are not saved in the scene, so when a member pulled my work, the far half of the room was dark on their machine until they ran the command again.

**Images for this frame.** Screenshot of the built kitchen, screenshot of the menu command, before and after of the dark room.

---

## December 1, 2026 — Rebuilding the display, and the title screen

**What I did.** I rebuilt the whole display in UI Toolkit, gave the food a real look, and added the sound of the shop.

**Iteration 1, the display.** My first version drew text straight onto the screen. It was not readable from a distance and I could not lay anything out. The rebuild in UI Toolkit gave me a layout I could size for people standing up.

**Iteration 2, the food.** The knife was a flat board, so I rebuilt it as an actual blade, and made the tuna a deeper color.

**Iteration 3, the title screen.** The clock was eating the round while the three of us were still finding our places in front of the camera, so I made the game wait on a title screen until somebody presses START. On the same screen I added a motion check, which lets each player see with their own eyes whether the camera really saw their move.

**Two rules I fixed by playing.** The mice now stop while a plate is being celebrated, because if a mouse took a star during the celebration nobody could tell what had just happened. The sushi on the geta now stays there when the elephant comes back around, because if it reset every lap no plate could ever be finished.

**A failure I wrote down instead of fixing.** P2's open-hand trunk sweep never fired. The open hand test fails partway through the sweep, which empties the history the motion test needs, so the sweep was never completed as far as the detector was concerned. The file belongs to another member, so I wrote the cause down and handed it over.

**Images for this frame.** Before and after of the display, screenshot of the title screen with the motion check, screenshot of the knife and tuna.

---

## December 2, 2026 — A full day on the rules, readability, and explaining it to three people

**What I did.** This was the longest day. It split into three things: closing holes in the rules, making the screen readable from across a room, and rewriting how the game explains itself to three players.

**The rules hole.** I had let the players use any free bed of rice, but the wasabi goes on one named bed, so the fish could land on a different bed and produce a piece with no wasabi on it. That makes the wasabi step meaningless. Each bed now takes one attempt, in order.

**Iteration on the marker.** The bed in play was marked with a lamp. A lamp only says "this one is lit," it does not say where to let the fish go, so I changed it to an actual arrow and aimed the geta the same way. I also moved ruined food off the spot the players are next told to aim at, because otherwise the place the arrow points at already has something in the way.

**Iteration on the lighting.** My first attempt at a darker room darkened the rendered image. That sinks everything evenly and leaves nothing to look at first. I changed it to make the room itself dark, moved the camera in toward the back wall, tilted it up, dropped the ceiling frame, and brought the exposure down because the white counter was blowing out to pure white.

**Iteration on the move explanations, three versions.** First I drew the three moves in code, then as pictures from an icon set, and in the end I wrote them in words. At the size they appear, a drawing stops saying what it is.

**The start screen rebuild.** The motion check used to be a column of seven lines down the right side, which meant reading your own name in two places to learn about one of your own moves. I gave each player their own panel and put the answer to "did the camera see that" inside that panel.

**Removing a button and a word.** I let the elephant move itself and took the NEXT button away, because pressing a button to move on does not fit three people standing in front of a camera. I also took the word "geta" out of the display, since in the middle of an English sentence it does not tell anybody anything.

**A process decision.** Committing the Unity scene file by mistake costs another member a whole day. Instead of trying to be careful, I made git itself refuse that kind of commit.

**Images for this frame.** Before and after of the lighting, the three versions of the move explanations side by side, before and after of the start screen, screenshot of the arrow marker.

---

## December 3, 2026 — All three players' inputs land, and two counters that were lying

**What I did.** This was the day all three body inputs came in. I merged them, put each one on its own panel, and fixed what the merges broke.

**What came in.** Member 1 added P1's finger curl and P2's open-hand swat, then split the camera view into zones, supported three zones, and made the camera start on its own. Member 2 added P3's prop camera and the elephant climbing onto a chair, then retrained the prop model and lowered the confidence threshold from 0.7 to 0.6 so a prop is easier to recognize.

**Renaming a move everywhere.** P1's move changed from a clap to a finger curl, so I had to fix the name on the title screen, in the meter caption during play, and on the results screen. The caption during play stayed wrong even after I fixed the layout file, because the caption is written again every frame from code, and the code was overriding the layout.

**Iteration on the neutral pose count.** There was no way to tell how long to hold the pose, so I put the ten second countdown on screen. I first put the number inside the button, but at button size it was too small to read from where the players stand. It sits beside the button now, at the size of a number on the counter.

**The bug I am most glad we caught.** FISH YOU WASTED and GERMS on the results screen had been stuck at zero. When I made the tries unlimited, a press outside the green band stopped telling the rules that anything had gone wrong. The ruined food still scattered on screen, so watching the game was never going to catch it. I added a counting-only path to the rules, so the tally moves while the stock and the number of tries stay exactly as they were, and raised the rules version with the same number written into both rule documents.

**One more thing the merges needed.** Member 2's three new components were not registered in the menu command that builds the scene, so anybody who rebuilt the scene got no P3 input at all. I registered them.

**Images for this frame.** Screenshot of the results screen with the counters working, the three player panels, photo of the three of us in front of the camera.

---

## Still to add

Entries from the weeks before November 24, from the physical project, live in my earlier journal. The dates above cover the Digital Twins project only.
