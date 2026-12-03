using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Team Shokunin: a throwaway panel for trying the rules by hand.
///
/// This is not the real display. It stands in for all three players so that
/// one person can walk through a whole round and see whether the rules behave
/// the way the team wrote them down. It holds up whatever prop the station is
/// waiting for by itself, and it offers the three things a press can be:
/// right, nearly right, and wrong. Delete this component once the real input
/// and the real display are in.
///
/// It is hidden to begin with and D shows it, because the day this is
/// demonstrated in a room full of people is a day it must not be on screen.
/// Everything it does is on the keyboard as well, so it can stay hidden.
///
/// Keys: 1 right, 2 a real finger curl, 3 wrong, 4 nearly. Then Return start,
/// T trunk swing, C chair, R back to the title, D this panel.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninTestPanel : MonoBehaviour
{
    // Off until somebody asks for it. The four buttons are on the number
    // keys, so hiding it costs nothing.
    bool show;

    // The list of every key in the game. Whoever is running this on the day
    // has four keys to remember and will not remember them, and a list they
    // have to find in a file is a list they do not have.
    bool showKeys;

    static readonly string[,] Keys =
    {
        { "1", "right, one step" },
        { "2", "a real finger curl, through the meter" },
        { "3", "wrong, ruins the piece" },
        { "4", "nearly, nothing lost" },
        { "T", "swing the trunk at the mice" },
        { "C", "the chair" },
        { "Return", "start the round" },
        { "R", "back to the title" },
        { "D", "the developer test panel" },
        { "P", "the tracking panel" },
        { "V", "the camera preview" },
        { "H", "this list" },
    };

    ShokuninGame game;
    ShokuninMice mice;
    ShokuninDropper dropper;
    ShokuninMeter meter;
    readonly List<string> lines = new List<string>();

    void Awake()
    {
        // Subscribed once, here, so that turning the panel off and on again
        // cannot leave the same handler attached twice.
        game = GetComponent<ShokuninGame>();
        mice = GetComponent<ShokuninMice>();
        dropper = GetComponent<ShokuninDropper>();
        meter = GetComponent<ShokuninMeter>();

        game.Shout += Say;
        game.StepChanged += step => Say("-> station: " + step);
        game.SentBackToStart += () => Say("<- back to Chop for more fish");
        game.PieceFinished += (step, perfect) => Say((perfect ? "perfect" : "good") + " at " + step);
        game.PieceLost += step => Say("lost a piece at " + step);
        game.PieceNearly += step => Say("near miss at " + step + ", nothing lost");
        game.BedSpoiled += bed => Say("bed " + bed + " is buried in wasabi");
        game.DropFell += (step, slot) => Say("dropped at " + step + ", slot " + slot);
        game.PlateServed += pieces => Say("served " + pieces + " pieces");
        game.StarLost += left => Say("star lost, " + left + " left");
        game.ChairChanged += on => Say(on ? "chair up" : "chair down");
        game.RoundEnded += phase => Say("stage ended: " + phase);
    }

    void Say(string line)
    {
        lines.Add(line);
        if (lines.Count > 200) lines.RemoveAt(0);
    }

    void Update()
    {
        // P3 is not a real player yet, so the panel holds up whatever the
        // station is waiting for. Without this the grinding and the floating
        // food never start, because they only run once the prop is up.
        // Stands aside while props.py is sending, or it would overwrite P3's
        // real prop with the right answer every frame.
        if (game.Waiting == ShokuninGame.Pending.None && !CameraHasProps())
            game.HoldProp(game.NeededProp);

// The four things a press can be, in the order the panel lists them, on
        // four keys next to each other. They were on S, Space, A and F, which
        // nobody could remember under any pressure at all.
        //
        // They were also inside an #if for the legacy input manager, which
        // this project does not use, so the compiler threw every key in this
        // panel away and none of them had ever done anything.
        if (ShokuninKey.Hit(ShokuninKey.Key.One)) Success();
        if (ShokuninKey.Hit(ShokuninKey.Key.Two)) Clap();
        if (ShokuninKey.Hit(ShokuninKey.Key.Three)) Failure();
        if (ShokuninKey.Hit(ShokuninKey.Key.Four)) NearMiss();
        if (ShokuninKey.Hit(ShokuninKey.Key.D)) show = !show;
        if (ShokuninKey.Hit(ShokuninKey.Key.H)) showKeys = !showKeys;
        if (ShokuninKey.Hit(ShokuninKey.Key.C)) game.RaiseChair();
        if (ShokuninKey.Hit(ShokuninKey.Key.R)) game.StartRound();
        if (ShokuninKey.Hit(ShokuninKey.Key.Enter)) game.Begin();

        // ShokuninTrunkInput reads T for itself wherever it can, and two
        // readers of one key is two swings from one press.
        if (ShokuninKey.TrunkKeyIsOurs && ShokuninKey.Hit(ShokuninKey.Key.T)) Swing();
    }

    /// <summary>
    /// Every key in the game, on one card in the middle of the screen. H
    /// shows it and H takes it away again, so it can be checked in the
    /// middle of a round without anything being pressed by accident.
    /// </summary>
    void DrawKeys()
    {
        if (!showKeys) return;

        const float width = 440f;
        float height = 78f + Keys.GetLength(0) * 26f;
        var area = new Rect((Screen.width - width) * 0.5f,
                            (Screen.height - height) * 0.5f, width, height);

        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.92f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUI.backgroundColor = Color.white;

        GUILayout.Label("<b><color=#E8B64C>KEYS</color></b>   "
                      + "<color=#AAAAAA>H puts this away</color>",
                        new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 });
        GUILayout.Space(6f);

        var key = new GUIStyle(GUI.skin.label)
        {
            richText = true, fontSize = 12, alignment = TextAnchor.MiddleRight
        };
        var what = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 12 };

        for (int i = 0; i < Keys.GetLength(0); i++)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>" + Keys[i, 0] + "</b>", key, GUILayout.Width(58f));
            GUILayout.Space(14f);
            GUILayout.Label("<color=#CCCCCC>" + Keys[i, 1] + "</color>", what);
            GUILayout.EndHorizontal();
        }

        GUILayout.EndArea();
    }

    bool CameraHasProps()
    {
        var props = GetComponent<ShokuninPropInput>();
        return props != null && props.ControlsProps;
    }

    /// <summary>
    /// One press is one change on screen, and never more than one. Cutting a
    /// slice is a step, putting the wasabi on is a step, and landing the tuna
    /// on the rice is a step. The elephant sliding to the next station is not:
    /// it does that by itself once the station has nothing left to do.
    /// </summary>
    void Success()
    {
        if (game.Waiting != ShokuninGame.Pending.None) return;
        game.HoldProp(game.NeededProp);
        game.Hit(true);
    }

    /// <summary>
    /// The press that landed on the yellow band. Nothing is made and nothing
    /// is lost, so pressing this over and over should only ever burn clock.
    /// </summary>
    void NearMiss()
    {
        if (game.Waiting != ShokuninGame.Pending.None) return;
        game.HoldProp(game.NeededProp);
        game.Nearly();
    }

    /// <summary>
    /// The press that cost something. At a station that uses the meter this is
    /// the red track, and at a station that drops the food it is a drop that
    /// landed on bare counter.
    /// </summary>
    void Failure()
    {
        if (game.Waiting != ShokuninGame.Pending.None) return;
        game.HoldProp(game.NeededProp);

        if (game.UsesMeter) game.Miss();
        else game.DropMissed();
    }

    /// <summary>
    /// P1's clap, for real. Everything else on this panel writes the result
    /// straight into the rules, which is how the whole game was tested without
    /// anybody noticing that the aim and the landing did not agree. This is
    /// the only button that goes through the meter and the floating food the
    /// way a player's clap does, so it is the only one that tests where the
    /// food actually has to be let go.
    /// </summary>
    void Clap()
    {
        if (game.MeterIsLive && meter != null) { meter.PressClap(); return; }
        if (game.DropIsLive && dropper != null) dropper.PressClap();
    }

    /// <summary>
    /// The numbers behind the drop, so the window can be seen rather than
    /// guessed at from whether a press worked.
    /// </summary>
    string DropReadout()
    {
        if (dropper == null || !game.DropIsLive) return "";

        float at = dropper.OffsetFromCentre();
        float target = dropper.TargetOffset();
        float off = Mathf.Abs(at - target);

        return string.Format("piece {0:0.00}  target {1:0.00}  off {2:0.00}  window {3:0.00} ({4})",
                             at, target, off, dropper.bedTolerance,
                             off <= dropper.bedPerfect ? "PERFECT"
                           : off <= dropper.bedTolerance ? "hit" : "miss");
    }

    void Swing()
    {
        if (mice == null) return;
        Say("trunk swing cleared " + mice.SwingTrunk() + " mice");
    }

    string WhatIsHappening()
    {
        if (game.CurrentPhase == ShokuninGame.Phase.Title)
            return "Title screen. Press START to begin";

        if (game.CurrentPhase != ShokuninGame.Phase.Cooking)
            return "Stage " + game.Stage + ": " + game.CurrentPhase;

        string plate = "S" + game.Stage + "  geta " + game.PlatedPieces + "/"
                     + game.piecesPerPlate + "  served " + game.PlatesServed + "/"
                     + game.ServesToClear + "   ";

        if (game.OnChair) return plate + "Up on the chair";
        if (game.Waiting != ShokuninGame.Pending.None)
            return plate + "The elephant is about to move";

        switch (game.CurrentStep)
        {
            case ShokuninGame.Step.Chop:
                return plate + "Cutting tuna " + game.MadeHere + "/" + game.piecesPerPlate;
            case ShokuninGame.Step.Roll:
                return plate + (game.WasabiIsOn ? "Tuna onto the rice" : "Grinding the wasabi")
                     + " in hand " + game.Stock;
            default:
                return plate + "Sushi onto the geta, in hand " + game.Stock;
        }
    }

    void OnGUI()
    {
        DrawKeys();
        if (!show) return;

        // Measured as a fraction of the screen, never in pixels. The Game view
        // can be scaled up, which makes the drawing area wider than the part
        // of it the window actually shows, and a panel in pixels then hangs
        // off the side where it cannot be clicked.
        // Wide enough that neither of the two readings wraps, and never
        // shorter than the panel's own contents. It used to be a fraction of
        // the screen height with a ceiling and no floor, so on a small Game
        // view the area came out shorter than what was in it and the four
        // buttons were cut off the bottom of it, which looked like the panel
        // losing its buttons part way through a round.
        float width = Mathf.Max(Screen.width * 0.42f, 420f);
        float height = Mathf.Max(176f, Mathf.Min(Screen.height * 0.26f, 220f));
        var area = new Rect((Screen.width - width) * 0.5f,
                            Screen.height - height - Screen.height * 0.05f,
                            width, height);

        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.85f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUI.backgroundColor = Color.white;

        // Says what it is. Somebody looking at a screenshot of this should not
        // have to wonder whether these buttons are part of the game.
        GUILayout.Label("<b><color=#E8B64C>DEVELOPER TEST PANEL</color></b>   "
                      + "<color=#AAAAAA>not part of the game</color>",
                        new GUIStyle(GUI.skin.label) { richText = true, fontSize = 11 });

        var readout = DropReadout();
        if (readout != "")
            GUILayout.Label("<color=#9BC4D6>" + readout + "</color>",
                            new GUIStyle(GUI.skin.label) { richText = true, fontSize = 11 });

        GUILayout.Label("<b>" + WhatIsHappening() + "</b>",
                        new GUIStyle(GUI.skin.label) { richText = true, fontSize = 11 });

        GUILayout.Label("<color=#AAAAAA>1 2 3 4 do these four · D hides this "
                      + "· P the tracking panel</color>",
                        new GUIStyle(GUI.skin.label) { richText = true, fontSize = 11 });

        bool moving = game.Waiting != ShokuninGame.Pending.None;
        bool cooking = game.CurrentPhase == ShokuninGame.Phase.Cooking;

        // Whatever the readings above come to, the buttons are the part of
        // this panel that has to be there, so they are pushed to the bottom
        // of the area rather than laid out after the text and hoping.
        GUILayout.FlexibleSpace();

        GUILayout.BeginHorizontal();

        // Every button is disabled once the stage is over, because from there
        // the only thing that moves the game on is a click on the end of
        // stage screen, and leaving them live made it look as though the
        // panel had stopped working.
        var was = GUI.enabled;
        GUI.enabled = cooking;

        // There is no button for moving the elephant any more. Nothing in the
        // finished game asks a player to move it: the station decides it is
        // done and the elephant goes by itself a beat later. All three buttons
        // go dead for that beat, which is what the pause looks like from here.
        GUI.enabled = cooking && !moving;

        if (GUILayout.Button("1\nSUCCESS", GUILayout.Height(44f))) Success();
        if (GUILayout.Button("2\nCURL", GUILayout.Height(44f))) Clap();
        if (GUILayout.Button("3\nMISS", GUILayout.Height(44f))) Failure();
        if (GUILayout.Button("4\nNEARLY", GUILayout.Height(44f))) NearMiss();

        GUI.enabled = was;

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
