# Demo video captions — Shokunin Digiphant

Team Shokunin: Mizuho Maeda, Rachel Li, Vivienne Lu. DES INV 202 / DesComp, Digital Twins.

The video is one continuous take, from setting the neutral pose to the end of one round, with the chair clip added at the end as a separate shot.

**How to read this file.** Each caption has a cue (when to show it) and the text to put on screen. Keep every caption on screen for at least 2.5 seconds. Put them in the same place every time, low on the frame, except the ones marked "top" which name a player while they are moving.

**Fill in before you start.** Replace `[P1 name]`, `[P2 name]` and `[P3 name]` with whoever actually played each role in this recording.

---

## 0. Title card, before the footage

```
Shokunin Digiphant
A sushi game for three players and one elephant
```

```
Mizuho Maeda, Rachel Li, Vivienne Lu
Team Shokunin
```

```
Three people stand in front of one webcam.
Each person moves a different part of the same elephant.
```

```
No one can finish a plate alone.
```

---

## 1. Setting the neutral pose

**Cue: the camera view appears with the three zones.**

```
One camera. The view is split into three zones.
Left is P1, middle is P2, right is P3.
```

**Cue: the players line up in their zones.**

```
[P1 name] is P1. [P2 name] is P2. [P3 name] is P3.
```

**Cue: SET NEUTRAL POSE is pressed.**

```
First the game learns our resting pose.
```

**Cue: the ten second countdown is running.**

```
Ten seconds of holding still.
Every gesture is measured against this pose.
```

**Cue: the three player panels turn ready.**

```
Each panel turns on when the camera can see that player.
```

**Cue: START is pressed.**

```
The round starts only when all three of us are ready.
```

---

## 2. Who drives what

Put these on while that player is actually moving, the first time each one acts. Keep them at the top of the frame so the game screen stays visible.

**Cue: P1 curls their fingers for the first time.**

```
P1: curl four fingers
Stops the timing bar. Cuts, wasabi, fish, and plating.
```

**Cue: the timing bar stops on green.**

```
Green means the move landed. Yellow is close. Red ruins the piece.
```

**Cue: P2 swings an open hand for the first time.**

```
P2: make a fist, then open that hand
Swings the trunk at the mice.
```

**Cue: a mouse is knocked away.**

```
A mouse that reaches the food takes one Michelin star.
```

**Cue: P3 holds a prop up to the camera for the first time.**

```
P3: hold a prop up to the camera
Hands the next tool to the station.
```

**Cue: the prop is recognized and the station changes.**

```
A trained image model reads the prop, then tells Unity which one it saw.
```

---

## 3. The round

**Cue: the first piece of fish is cut.**

```
Step 1. Cut the fish.
```

**Cue: the wasabi step.**

```
Step 2. Wasabi on the rice, fish on top.
```

**Cue: the plating step on the geta.**

```
Step 3. Plate it. One arrow shows where to let it go.
```

**Cue: a red or yellow result scatters the food.**

```
A bad press ruins the piece. We get the piece back, but it is counted.
```

**Cue: DONE appears before the elephant moves.**

```
The game says DONE, then the elephant moves itself.
```

**Cue: the elephant walks to the next station.**

```
The elephant walks the kitchen. Each station is one step of the sushi.
```

**Cue: a plate is finished and carried away.**

```
One plate done. The next stage asks for one more.
```

**Cue: the results screen.**

```
The results screen counts what we actually did.
Plates served, moves made, food wasted.
```

---

## 4. The chair, added at the end

**Cue: a card before the clip.**

```
Recorded separately
```

```
P3 can also show a chair to the camera.
```

**Cue: the chair prop is held up.**

```
P3: hold the chair up to the camera
```

**Cue: the elephant climbs onto the chair.**

```
The elephant climbs up, out of reach of the mice.
```

**Cue: the clip ends.**

```
Everything above runs on one webcam and no other hardware.
```

---

## 5. End card

```
Built in Unity. Body tracking in Python with MediaPipe.
Pose landmarks, hand landmarks, and an image classifier we trained.
```

```
Team Shokunin
Mizuho Maeda, Rachel Li, Vivienne Lu
```

---

## Notes on cutting

Put the chair clip at the end, after the results screen, with the "Recorded separately" card in front of it. The neutral pose and the round are one take, so cutting the chair into the middle would break the only thing the video proves by being continuous, which is that three people really drove the elephant at the same time.

The assignment asks for a brief demonstration of each student's individual control. Section 2 covers this with the captions in the flow of the round. If a viewer still cannot tell who is who, the cheapest fix is to hold on each player for two or three seconds right after the neutral pose, before START, with their caption up.
