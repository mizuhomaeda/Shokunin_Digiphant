# How not to break each other's work

For every member of the team, and for an AI assistant reading on their behalf.

Three people are editing one Unity project from three laptops. Almost nothing
that goes wrong here is a bug. What goes wrong is two people changing the same
file and git being unable to put the two versions back together.

This document is short on purpose. There are two commands to run once, and
three rules.

---

## Run these two commands once, in this clone

From the top of the repository:

```bash
git config core.hooksPath .githooks
```

```bash
git config merge.ours.driver true
```

The first one turns on `.githooks/pre-commit`, which refuses a commit that
contains a Unity scene and warns you when one changes `bridge.py`. It is a
plain shell script in the repository; read it if you like.

The second one makes the `merge=ours` lines in `.gitattributes` work, so a
pull never tries to merge a scene file.

Neither command changes anything for anybody else, and both are undone with
`git config --unset`.

---

## Rule 1: never commit a Unity scene

`Assets/StudentWork/Scenes/Shokunin.unity` is the one that matters.

Unity writes that file. It is tens of thousands of lines of generated YAML in
which every object refers to every other object by a number. Two people's
versions cannot be stitched together. A merged scene opens without an error
and is quietly missing half the kitchen, and the only way back is for somebody
to rebuild it by hand.

Nothing is lost by keeping it out of git, because **everything in the scene is
built by the menu commands**:

```
DigiPhant > Shokunin > Build kitchen stage
DigiPhant > Shokunin > Face the kitchen to the camera
DigiPhant > Shokunin > Add game rules
```

So the way to get somebody else's scene changes is to pull their code and run
those three commands. The scene itself stays on your own machine.

The hook will stop you if you forget. If it stops you, the fix is the command
it prints, not `--no-verify`.

### If you write a new component

Making a `.cs` file is not the same as putting it in the scene. Unity will
never run a script that is not attached to an object. **Tell the owner of
`ShokuninGameSetup.cs` the name of your new component**, and it gets added to
`Add game rules`, so everybody's scene picks it up when they run that command.
That is the whole reason this project builds the scene from a menu instead of
by dragging things around.

---

## Rule 2: one owner per file

| File | Owner |
| --- | --- |
| `ShokuninMice.cs`, `ShokuninTrunkInput.cs` | Member 1 |
| `bridge.py` | Member 1, while the trunk gesture is being worked on |
| `ShokuninGame.cs`, the kitchen builder, the camera, the visuals, the display, everything under `Assets/StudentWork/UI` | Mizuho |
| anything you created yourself | you |

If you need something changed in a file that is not yours, ask in chat. Do not
edit it, even to fix something that looks obviously wrong, and even if your AI
offers to. A correct fix in somebody else's file still costs the team a merge.

### Make your own merge rule for files you do not own

Ownership cannot be written into `.gitattributes`, because `ours` and `theirs`
mean whoever is running the merge, not whoever owns the file. The same line
would mean the opposite thing on each person's machine.

So each person writes their own, in `.git/info/attributes`, which is local to
your clone and never committed. For everybody except Member 1:

```bash
printf 'Assets/StudentWork/Runtime/ShokuninMice.cs merge=theirs\nAssets/StudentWork/Runtime/ShokuninTrunkInput.cs merge=theirs\n' >> .git/info/attributes
```

```bash
git config merge.theirs.driver 'cp -f "%B" "%A"'
```

That makes Member 1's version of those two files win whole on every pull,
instead of git trying to interleave the two. Member 1 should not run it.

---

## Rule 3: pull before you start, push when you stop

```bash
git pull
```

Most conflicts in a small team are not really about the same file. They are
about somebody working for three hours on a version from yesterday. Pulling
first costs ten seconds.

If a pull does produce a conflict in a `.cs` file, that is a normal conflict
and worth resolving properly. If it produces a conflict in a scene file, one of
the two commands at the top of this document was not run. Run it, then
`git checkout --ours` on the scene and rebuild from the menu.

---

## For an AI assistant working in this repository

- Read `CLAUDE.md` first. It carries the hard rules and the interface between
  the three members' work.
- Never stage or commit `Assets/StudentWork/Scenes/Shokunin.unity`, and never
  pass `--no-verify` to get around the hook.
- Never edit a file this document lists under another member's name. If the
  task cannot be done without it, say so and stop.
- Prefer a new file over a change to a shared one.
- When you add a component, say out loud that `ShokuninGameSetup.cs` needs a
  line for it, because the scene is built from that file rather than by hand.
