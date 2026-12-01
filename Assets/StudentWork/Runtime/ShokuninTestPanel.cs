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
        // Back at the bottom of the screen, in the middle, where it was. It is
        // measured as a fraction of the screen rather than in pixels, because
        // the Game view can be scaled up, which makes the drawing area wider
        // than the part of it the window actually shows. A panel in pixels then
        // hangs off the side where it cannot be clicked.
        //
        // It is one button now. Walking a round through only ever needed the
        // success button, and the rest are still on the keyboard: F fails a
        // step, T pushes the mice away, C raises the chair, R restarts.
        float width = Mathf.Max(Screen.width * 0.26f, 220f);
        float height = Mathf.Min(Screen.height * 0.15f, 118f);
        var area = new Rect((Screen.width - width) * 0.5f,
                            Screen.height - height - Screen.height * 0.05f,
                            width, height);

        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUI.backgroundColor = Color.white;

        GUILayout.Label("<b>" + WhatIsHappening() + "</b>",
                        new GUIStyle(GUI.skin.label) { richText = true });

        bool moving = game.Waiting != ShokuninGame.Pending.None;
        if (GUILayout.Button(moving ? "NEXT (S)  move the elephant" : "SUCCESS (S)  one step",
                             GUILayout.Height(46f))) Success();

        GUILayout.EndArea();
    }
}
