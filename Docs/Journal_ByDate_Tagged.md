[ENTRY 2026-11-24]

[TITLE]
Deciding the rules on paper before writing any code

[GOAL] Goal
[BODY]
Set up the Unity project and settle the rules of the sushi game before any code exists, so that three people driving one elephant are never working from two different versions of a rule.

[HEADING 1]
What I did

[BODY]
I set up the Unity project and decided the rules of the game before writing any code. I decided how many steps it takes to finish one piece of sushi, and which player does what in each step. I settled on three steps: cut the fish, put wasabi on the rice and lay the fish on top, and plate it on the geta.

[PICTURE]

[HEADING 2]
The decision I made in the code

[BODY]
I put every rule in one file, and every other file asks that file. If a display file keeps its own copy of a rule, the same thing is decided in two places, and fixing one leaves the other one old.

[MINOR HEADING]
Why this mattered for this project

[BODY]
This project has three people driving one character, so a rule that disagrees with itself would look like a tracking bug instead of a rules bug.

[PICTURE]

[ENTRY 2026-11-29]

[TITLE]
Handing the tracking bridge to the team

[GOAL] Goal
[BODY]
Get the three of us running the same tracking code and the same instructions, instead of three slightly different setups.

[HEADING 1]
What I did

[BODY]
I reworked the Python tracking bridge for our team and shared it, and wrote the first team documents so the three of us were working from the same instructions.

[PICTURE]

[HEADING 2]
What I learned

[BODY]
The same bridge.py file lives in two places, inside our repository and inside the starter folder that Unity actually runs. It has to be copied again after every pull, or the old version keeps running, and the symptom looks like a broken gesture instead of a stale file.

[PICTURE]

[ENTRY 2026-11-30]

[TITLE]
Building the kitchen from a command instead of by hand

[GOAL] Goal
[BODY]
Build the kitchen, the chef hat and the elephant's sideways movement in a way that three people can share without destroying each other's work.

[HEADING 1]
What I did

[BODY]
I built the kitchen stage, the chef hat, and the elephant's sideways movement, and turned the rules into working code with a visible counter on screen.

[PICTURE]

[HEADING 2]
The iteration

[BODY]
I did not place the kitchen by hand in the Unity scene. I built it from a menu command instead, because a Unity scene file always breaks when a team merges it. We decided to keep the scene out of git entirely. When I want to change the layout now, I change the command.

[HEADING 3]
What this cost later

[BODY]
The kitchen lights are created by that command and are not saved in the scene, so when a member pulled my work, the far half of the room was dark on their machine until they ran the command again.

[PICTURE]

[ENTRY 2026-12-01]

[TITLE]
Rebuilding the display, and holding the game at a title screen

[GOAL] Goal
[BODY]
Make the screen readable for players who are standing several steps away from it, and stop the clock from running before the three of us are in position.

[HEADING 1]
What I did

[BODY]
I rebuilt the whole display in UI Toolkit, gave the food a real look, and added the sound of the shop.

[PICTURE]

[HEADING 2]
Three iterations

[MINOR HEADING]
Iteration 1, the display

[BODY]
My first version drew text straight onto the screen. It was not readable from a distance and I could not lay anything out. The rebuild in UI Toolkit gave me a layout I could size for people standing up.

[MINOR HEADING]
Iteration 2, the food

[BODY]
The knife was a flat board, so I rebuilt it as an actual blade, and made the tuna a deeper color.

[MINOR HEADING]
Iteration 3, the title screen

[BODY]
The clock was eating the round while the three of us were still finding our places in front of the camera, so I made the game wait on a title screen until somebody presses START. On the same screen I added a motion check, which lets each player see with their own eyes whether the camera really saw their move.

[PICTURE]

[HEADING 3]
Two rules I only found by playing

[LIST]
The mice now stop while a plate is being celebrated, because if a mouse took a star during the celebration nobody could tell what had just happened.
The sushi on the geta now stays there when the elephant comes back around, because if it reset every lap no plate could ever be finished.

[HEADING 4]
A failure I wrote down instead of fixing

[BODY]
P2's open-hand trunk sweep never fired. The open hand test fails partway through the sweep, which empties the history the motion test needs, so the sweep was never completed as far as the detector was concerned. The file belongs to another member, so I wrote the cause down and handed it over.

[PICTURE]

[ENTRY 2026-12-02]

[TITLE]
A full day on the rules, readability, and explaining the game to three people

[GOAL] Goal
[BODY]
Close the holes in the rules that let a piece of sushi come out wrong, make the screen readable from across a room, and rewrite how the game explains itself to three players at once.

[HEADING 1]
The rules hole

[BODY]
I had let the players use any free bed of rice, but the wasabi goes on one named bed, so the fish could land on a different bed and produce a piece with no wasabi on it. That makes the wasabi step meaningless. Each bed now takes one attempt, in order.

[PICTURE]

[HEADING 2]
Iteration on the marker

[BODY]
The bed in play was marked with a lamp. A lamp only says "this one is lit," it does not say where to let the fish go, so I changed it to an actual arrow and aimed the geta the same way. I also moved ruined food off the spot the players are next told to aim at, because otherwise the place the arrow points at already has something in the way.

[PICTURE]

[HEADING 3]
Iteration on the lighting

[BODY]
My first attempt at a darker room darkened the rendered image. That sinks everything evenly and leaves nothing to look at first. I changed it to make the room itself dark, moved the camera in toward the back wall, tilted it up, dropped the ceiling frame, and brought the exposure down because the white counter was blowing out to pure white.

[PICTURE]

[HEADING 4]
Iteration on the move explanations, three versions

[BODY]
First I drew the three moves in code, then as pictures from an icon set, and in the end I wrote them in words. At the size they appear on screen, a drawing stops saying what it is.

[PICTURE]

[HEADING 5]
The start screen rebuild

[BODY]
The motion check used to be a column of seven lines down the right side, which meant reading your own name in two places to learn about one of your own moves. I gave each player their own panel and put the answer to "did the camera see that" inside that panel.

[PICTURE]

[HEADING 6]
Taking a button and a word away

[LIST]
I let the elephant move itself and took the NEXT button away, because pressing a button to move on does not fit three people standing in front of a camera.
I took the word "geta" out of the display, since in the middle of an English sentence it does not tell anybody anything.

[HEADING 7]
A process decision

[BODY]
Committing the Unity scene file by mistake costs another member a whole day. Instead of trying to be careful about it, I made git itself refuse that kind of commit.

[PICTURE]

[ENTRY 2026-12-03]

[TITLE]
All three players' inputs land, and two counters that were lying

[GOAL] Goal
[BODY]
Merge the other two members' gesture work into the game, put each player's feedback on their own panel, and fix what the merges broke.

[HEADING 1]
What came in from the team

[BODY]
Member 1 added P1's finger curl and P2's open-hand swat, then split the camera view into zones, supported three zones, and made the camera start on its own. Member 2 added P3's prop camera and the elephant climbing onto a chair, then retrained the prop model and lowered the confidence threshold from 0.7 to 0.6 so a prop is easier to recognize.

[PICTURE]

[HEADING 2]
Renaming a move everywhere

[BODY]
P1's move changed from a clap to a finger curl, so I had to fix the name on the title screen, in the meter caption during play, and on the results screen. The caption during play stayed wrong even after I fixed the layout file, because the caption is written again every frame from code, and the code was overriding the layout.

[HEADING 3]
Iteration on the neutral pose count

[BODY]
There was no way to tell how long to hold the pose, so I put the ten second countdown on screen. I first put the number inside the button, but at button size it was too small to read from where the players stand. It sits beside the button now, at the size of a number on the counter.

[PICTURE]

[HEADING 4]
The bug I am most glad we caught

[BODY]
FISH YOU WASTED and GERMS on the results screen had been stuck at zero. When I made the tries unlimited, a press outside the green band stopped telling the rules that anything had gone wrong. The ruined food still scattered on screen, so watching the game was never going to catch it. I added a counting-only path to the rules, so the tally moves while the stock and the number of tries stay exactly as they were, and raised the rules version with the same number written into both rule documents.

[PICTURE]

[HEADING 5]
One more thing the merges needed

[BODY]
Member 2's three new components were not registered in the menu command that builds the scene, so anybody who rebuilt the scene got no P3 input at all. I registered them.

