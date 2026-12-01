# Sushi Chef Elephant: Game Rules

DES INV 202 / DesComp Project 2, Team Shokunin
Last updated 2026-11-30

---

## 1. Overview

Three people control one elephant together and make sushi. The elephant stands behind the kitchen counter, and the players watch it from the front of the screen. There is only one dish, tuna sushi. You clear the game when you serve a set number of plates before the time runs out.

---

## 2. Roles

The roles stay the same for the whole game. They do not switch when the step changes.

| Player | Role | What they do |
| --- | --- | --- |
| P1 | Meter | Hit the moving meter at the right moment |
| P2 | Trunk | Push the mice away with the elephant's trunk |
| P3 | Props | Hold up the tool for the current step, or hold up the chair when there are too many mice |

Only P2 moves the elephant's body. P1 and P3 send inputs that move the game forward, not the elephant.

---

## 3. How one round goes

This chapter only describes what happens when everything goes right. Failures are in the next chapter.

### The chop station, at the left end

The elephant starts at the chop station. P3 holds up the picture of the knife, and the moving meter appears. When the meter reaches the perfect spot, P1 claps or jumps, and one slice of tuna is cut. While this is going on, P2 keeps pushing away the mice that come in. Once there are five slices, the elephant slides to the next station by itself.

### The roll station, in the middle

The rice is already laid out on the screen. It never runs out, so the players do not have to think about it.

First P3 holds up the picture of the wasabi. The meter appears, and the wasabi is shown being ground while the meter moves. When the meter reaches the perfect spot, P1 claps or jumps, and the right amount of wasabi goes on one piece of rice.

Then P3 holds up the picture of the sliced tuna. The slice moves left and right above the rice. When it is right over the rice, P1 claps or jumps, and the slice lands on it. This is not meant to be a hard target.

This repeats until the five slices brought from the chop station are used up. P2 keeps pushing the mice away the whole time. Once the slices are used up, the elephant moves on as long as at least one piece came out right, and at the next station it gets as many tries as it has pieces.

### The plate station, at the right end

P3 holds up the picture of the wooden tray. The sushi moves left and right above the tray. When it is right over the tray, P1 claps or jumps, and the sushi lands on it. This is not meant to be a hard target either, and P2 is still dealing with the mice.

Every piece that lands on the tray is a point, counted as a finished piece of sushi. The elephant then goes back to the first station and keeps going.

---

## 4. When it goes wrong

A miss at the chop station only costs time. There is always more fish, so you keep cutting until you have five.

A miss at the roll or the plate station loses that piece. If nothing at all survives by the time your hands are empty, the elephant walks back to the chop station and the plate starts again.

Lost food stays on the floor where it fell. There is no bin.

---

## 5. Time

The whole round lasts three minutes. Failing at a station never costs a star. It only costs time. Nothing burns in this game.

---

## 6. Mice

A mouse appears about every three seconds. The gap is not exact, so the mice do not come on a beat. They climb onto the counter at the front edge and at the two ends, and crawl along the wood towards the station the elephant is working at. They are on the counter rather than on the floor, because a mouse on the floor is almost invisible from where the players are standing.

The mice stay away while a plate is being celebrated. From the moment a plate is served until the elephant has finished jumping and walked back to the chop station, no mice come and any already on the counter leave. Without this a player could lose a star in the one stretch of the round where there is nothing they can do: the elephant is not at that station yet, so the trunk cannot reach.

When P2 swings the trunk, every mouse inside a radius is pushed away at once. You do not deal with them one at a time, so it pays to wait until a few of them are close together.

When there are too many mice, P3 holds up the chair. The elephant climbs on it, the mice leave and the food is safe.

If the chair is not up in time and a mouse reaches the food, the plate you were making is lost no matter which station you were at, and the elephant goes back to the chop station. You also lose one star.

---

## 7. Stars and game over

You are rated with five Michelin stars. Mice are the only thing that takes a star away.

The game is over when the three minutes run out, or when you have no stars left.

---

## 8. How to win

Serve the set number of plates before time runs out. The number is not decided yet.

---

## 9. What we track

At the end of the game we show these numbers.

- How much fish was wasted (happens in chop and roll)
- How many times the sushi was contaminated (happens in plate)
- How many plates the mice destroyed
- How many stars are left
- How many plates were served

---

## 10. Inputs and technology

| Input | Technology | Status |
| --- | --- | --- |
| P2's trunk | MediaPipe Pose Landmarker | Already working in the current build |
| P1's timing | A clap or a jump | Nobody is on it yet. The space bar stands in for now |
| P3's props | Image classification, probably Teachable Machine | Nobody is on it yet |

P3 has five classes: knife, wasabi, sliced tuna, wooden tray, and chair. The prop changes with the step, and at the roll station P3 swaps from the wasabi to the tuna partway through.

---

## 11. Still open

- How many plates are needed to clear the game
- How far one swing of the trunk reaches
- How many mice make the chair necessary
- Whether P1's input is a clap or a jump
- Who takes the training images for P3, and when
