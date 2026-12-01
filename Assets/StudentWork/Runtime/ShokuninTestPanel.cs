using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Team Shokunin: a throwaway panel for trying the rules by hand.
///
/// This is not the real display. It stands in for all three players so that
/// one person can walk through a whole round and see whether the rules
/// behave the way the team wrote them down. There are only two choices,
/// success and failure, and the panel holds up whatever prop the station is
/// waiting for by itself. Delete this component once the real input and the
/// real display are in.
///
/// Keys: S success, F failure, T trunk swing, C chair, R restart.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninTestPanel : MonoBehaviour
{
    ShokuninGame game;
    ShokuninMice mice;
    ShokuninDropper dropper;
    readonly List<string> lines = new List<string>();
    Vector2 scroll;

    void Awake()
    {
        // Subscribed once, here, so that turning the panel off and on again
        // cannot leave the same handler attached twice.
        game = GetComponent<ShokuninGame>();
        mice = GetComponent<ShokuninMice>();
        dropper = GetComponent<ShokuninDropper>();

        game.Shout += Say;
        game.StepChanged += step => Say("-> station: " + step);
        game.SentBackToStart += () => Say("<- all the way back to Chop");
        game.PieceFinished += (step, perfect) => Say((perfect ? "perfect" : "good") + " at " + step);
        game.PieceLost += step => Say("lost a piece at " + step);
        game.PlateServed += pieces => Say("served " + pieces + " pieces");
        game.StarLost += left => Say("star lost, " + left + " left");
        game.ChairChanged += on => Say(on ? "chair up" : "chair down");
        game.RoundEnded += phase => Say("round ended: " + phase);
    }

    void Say(string line)
    {
        lines.Add(line);
        if (lines.Count > 200) lines.RemoveAt(0);
        scroll.y = float.MaxValue;
    }

    void Update()
    {
        // P3 is not a real player yet, so the panel holds up whatever the
        // station is waiting for. Without this the grinding and the floating
        // food never start, because they only run once the prop is up.
        if (game.Waiting == ShokuninGame.Pending.None) game.HoldProp(game.NeededProp);

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.S)) Success();
        if (Input.GetKeyDown(KeyCode.F)) Failure();
        if (Input.GetKeyDown(KeyCode.T)) Swing();
        if (Input.GetKeyDown(KeyCode.C)) game.RaiseChair();
        if (Input.GetKeyDown(KeyCode.R)) game.StartRound();
#endif
    }

    /// <summary>
    /// One press is one change on screen, and never more than one. Cutting a
    /// slice is a step, putting the wasabi on is a step, landing the tuna on
    /// the rice is a step, and the elephant sliding to the next station is a
    /// step of its own.
    /// </summary>
    void Success()
    {
        if (game.Waiting != ShokuninGame.Pending.None) { game.Advance(); return; }
        game.HoldProp(game.NeededProp);
        game.Hit(true);
    }

    /// <summary>The same one step, with the timing wrong.</summary>
    void Failure()
    {
        if (game.Waiting != ShokuninGame.Pending.None) { game.Advance(); return; }
        game.HoldProp(game.NeededProp);
        game.Miss();
    }

    void Swing()
    {
        if (mice == null) return;
        Say("trunk swing cleared " + mice.SwingTrunk() + " mice");
    }

    string WhatIsHappening()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return game.CurrentPhase.ToString();
        if (game.OnChair) return "Up on the chair";
        if (game.Waiting != ShokuninGame.Pending.None) return "The elephant is about to move";

        switch (game.CurrentStep)
        {
            case ShokuninGame.Step.Chop:
                return "Cutting tuna  " + game.MadeHere + "/" + game.piecesPerPlate;
            case ShokuninGame.Step.Roll:
                return (game.WasabiIsOn ? "Tuna onto the rice" : "Grinding the wasabi")
                     + "   in hand " + game.Stock + "   done " + game.MadeHere;
            default:
                return "Sushi onto the tray   in hand " + game.Stock + "   done " + game.MadeHere;
        }
    }

    void OnGUI()
    {
        // The panel sits at the bottom of the screen, in the middle, and is
        // measured from the screen size every frame. Resizing the Game view
        // moves it with the window instead of pushing it out of sight.
        // Everything here is a fraction of the screen, never a fixed number
        // of pixels. The Game view can be scaled up, which makes the drawing
        // area wider than the part of it the window actually shows, and a
        // panel measured in pixels then hangs off the side where it cannot be
        // clicked. Half the width, parked just above the bottom edge, stays
        // inside the visible part whatever the scale is.
        float width = Screen.width * 0.5f;
        float height = Mathf.Min(Screen.height * 0.3f, 230f);
        var area = new Rect((Screen.width - width) * 0.5f,
                            Screen.height - height - Screen.height * 0.05f,
                            width, height);

        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUI.backgroundColor = Color.white;

        GUILayout.BeginHorizontal();

        // Left half: what is going on, and the two choices.
        GUILayout.BeginVertical(GUILayout.Width(width * 0.5f));
        GUILayout.Label("<b>" + WhatIsHappening() + "</b>",
                        new GUIStyle(GUI.skin.label) { richText = true });
        GUILayout.Label("Stars " + new string('*', game.Stars)
                      + new string('.', Mathf.Max(0, game.startingStars - game.Stars))
                      + "   sushi " + game.PlatesServed + "/" + game.platesToClear
                      + "   " + Mathf.CeilToInt(game.TimeLeft) + "s");

        GUILayout.Space(4f);
        GUILayout.BeginHorizontal();
        bool moving = game.Waiting != ShokuninGame.Pending.None;
        if (GUILayout.Button(moving ? "NEXT (S)\nmove the elephant" : "SUCCESS (S)\none step",
                             GUILayout.Height(44f))) Success();
        GUI.enabled = !moving;
        if (GUILayout.Button("FAIL (F)\none step", GUILayout.Height(44f))) Failure();
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Mice away (T)", GUILayout.Height(24f))) Swing();
        if (mice != null && GUILayout.Button(mice.letThemIn ? "Mice off" : "Mice on",
                                             GUILayout.Height(24f)))
        {
            mice.letThemIn = !mice.letThemIn;
            Say(mice.letThemIn ? "mice are coming again" : "mice are off for testing");
        }
        if (GUILayout.Button("Chair (C)", GUILayout.Height(24f))) game.RaiseChair();
        if (GUILayout.Button("Restart (R)", GUILayout.Height(24f))) game.StartRound();
        GUILayout.EndHorizontal();
        if (game.neverEnd) GUILayout.Label("Test mode: the round never ends");
        GUILayout.Label(dropper == null
                      ? "No dropper on this object"
                      : "Food in the air: " + (game.DropIsLive ? "yes" : "no")
                        + (game.DropIsLive ? "   offset " + dropper.OffsetFromCentre().ToString("0.00") : ""));
        GUILayout.Label("Mice on the floor: " + (mice != null ? mice.MouseCount : 0));
        GUILayout.EndVertical();

        // Right half: what just happened.
        GUILayout.BeginVertical();
        scroll = GUILayout.BeginScrollView(scroll);
        for (int i = 0; i < lines.Count; i++) GUILayout.Label(lines[i]);
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
