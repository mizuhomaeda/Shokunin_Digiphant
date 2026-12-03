using System.Collections.Generic;
using DigiPhant;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Team Shokunin: what the players read while they cook.
///
/// The display itself is a UI Toolkit document, so the layout lives in
/// ShokuninHud.uxml and the look lives in ShokuninHud.uss. This file only
/// listens to the rules and switches style classes on and off. Nothing here
/// decides a colour, a size or a position; if the display needs to look
/// different, the stylesheet is the file to open.
///
/// It was drawn with OnGUI before, which is Unity's old debug interface. That
/// system has one built in font, no letter spacing and no real layout, so the
/// display could only ever look like a developer's overlay. Moving it here is
/// what makes a designed display possible at all.
///
/// Three pictures are still generated in code rather than imported: the star,
/// the dark wash under the top row, and the red glow that comes in from the
/// edges when a star is lost. Generating them means the display cannot break
/// because an image file was not committed, and all three are shapes a
/// gradient can describe exactly.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
[RequireComponent(typeof(UIDocument))]
public class ShokuninHud : MonoBehaviour
{
    [Tooltip("Draw the display. Turn it off while working on the kitchen.")]
    public bool show = true;

    [Tooltip("How long a message stays on screen, in seconds.")]
    [Min(0.4f)] public float messageSeconds = 2.2f;

    [Tooltip("Seconds left on the clock before the time turns red.")]
    [Min(1f)] public float lateSeconds = 30f;

    [Tooltip("How long the end of stage screen waits for a click before it "
           + "starts the whole thing over.")]
    [Min(5f)] public float walkAwaySeconds = 30f;

    [Tooltip("How long a move stays lit on the motion check after it happens.")]
    [Min(0.3f)] public float checkHoldSeconds = 1.6f;

    ShokuninGame game;
    ShokuninMeter meter;
    ShokuninDropper dropper;
    UIDocument document;

    /// <summary>
    /// The camera. Read only, and only on the title screen, so the motion
    /// check can say what the camera is actually seeing. It is found rather
    /// than wired up because the tracking lives on its own object and this
    /// component has no business holding a reference to it during a round.
    /// </summary>
    DigiPhantController tracking;

    VisualElement root, scrim, alarm, toast;
    VisualElement meterRoot, meterBar, meterGood, meterWarn, meterGloss, meterFlare, meterMarker;
    VisualElement meterSuccess;
    Label meterSuccessText;
    VisualElement hint, bubble;
    VisualElement handoff, handoffSweep;
    Label handoffWord, handoffWhere;
    VisualElement screen, screenStars;
    VisualElement title, topBlock, titleCheckRows;
    Label titleCheckStatus;
    Button screenNext, screenHome, titleStart, titleNeutral;
    Label titleCount;

    // When the neutral pose count is due to finish. The controller keeps its
    // own deadline private and has no reading for the time left, so the
    // button cannot say how much longer to hold still unless this screen
    // remembers the moment it asked for the count. Negative means no count is
    // running. The length matches BeginCalibrationCountdown.
    const float NeutralHold = 10f;
    float neutralDeadline = -1f;
    DigiPhantCameraPreview preview;
    Label toastLine, servedLabel, getaLabel, timeLabel, meterCaption, hintLine, bubbleLine;
    Label screenKicker, screenTitle, screenNote, screenCountdown;
    Label screenPlates, screenFish, screenGerms, screenMice, screenClaps;
    int clapsAtStageStart;
    readonly List<VisualElement> stars = new List<VisualElement>();
    readonly List<VisualElement> screenStarList = new List<VisualElement>();
    readonly List<VisualElement> stations = new List<VisualElement>();

    string shownServed = "", shownGeta = "", shownTime = "";
    bool shownLate;
    bool built;

    /// <summary>Seconds left before the end of stage screen gives up waiting.</summary>
    float walkAwayLeft;
    int shownWalkAway = -1;
    bool screenIsUp;
    bool titleIsUp;

    /// <summary>What the hand off is currently announcing, so it is only set up once.</summary>
    ShokuninGame.Pending shownWaiting = ShokuninGame.Pending.None;
    float handoffStarted;

    /// <summary>
    /// One line on the motion check. A move that has happened recently stays
    /// lit until <c>litUntil</c>, because a sweep of a hand is over in a fifth
    /// of a second and a light that brief is a light nobody sees.
    /// </summary>
    sealed class CheckLine
    {
        public VisualElement row;
        public Label label;
        public float litUntil;
        public bool todo;

        // A line in the camera's own list and the strip along the bottom of a
        // player's panel are the same reading shown two ways, so they are one
        // type with the class and the wording left open.
        public string onClass = "check--on";
        public string onText;
        public string offText;
    }

    readonly List<CheckLine> checks = new List<CheckLine>();

    // One per player, by player number less one, and null where the layout
    // file has no panel for that player.
    readonly CheckLine[] moves = new CheckLine[3];

    // The swat is a fist opened, and the count of those is kept by the thing
    // that drives the trunk, so this panel and the trunk cannot disagree.
    ShokuninTrunkInput trunkInput;
    int lastOpenGestureSeen;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        meter = GetComponent<ShokuninMeter>();
        dropper = GetComponent<ShokuninDropper>();
        document = GetComponent<UIDocument>();
        tracking = FindAnyObjectByType<DigiPhantController>();
        trunkInput = GetComponent<ShokuninTrunkInput>();

        // The tracking panel is a black band down the left of the screen and
        // the camera preview puts itself in a corner whenever that band is
        // hidden. Both are off to begin with, so the screen is the game. P
        // brings the panel back and V the preview alone, for the times
        // something has to be changed or looked at.
        //
        // Two of its settings never change for this game and are set here
        // rather than clicked every time: the camera is the input, and
        // nobody's feet are ever going to be in frame. The number of players
        // is left alone, because one person testing alone is the normal case
        // right up until the day it is three.
        if (tracking != null)
        {
            tracking.showControls = false;
            tracking.SetUpperBodyOnly(true);
            tracking.SetInputMode(InputMode.Camera);

            preview = tracking.GetComponent<DigiPhantCameraPreview>();
            if (preview != null) preview.showPreview = false;
        }

        game.StarLost += OnStarLost;
        game.PlateServed += pieces => Say(pieces + " SERVED", "good");
        game.SentBackToStart += () => Say("BACK FOR MORE FISH", "warn");

        // The bubble answers a press that did not land on the green. A ruined
        // piece and a near miss are different events on purpose, because the
        // players have to be able to tell a mistake that cost them something
        // from one that only cost them a beat.
        game.PieceLost += OnPieceLost;
        game.PieceNearly += OnPieceNearly;

        // The screen reports the stage. The toast is deliberately not used
        // here any more: it would have come up on top of the screen that says
        // the same thing in much bigger letters.
        game.RoundEnded += ShowScreen;
        game.CounterCleared += HideScreen;
        game.CounterCleared += RememberStageClapCount;
        RememberStageClapCount();
    }

    /// <summary>
    /// Finds the pieces of the document and fills in the parts that depend on
    /// the rules. UIDocument builds its tree in its own OnEnable, which may run
    /// after this component's, so this is called from Update until it works
    /// rather than once at startup.
    /// </summary>
    bool Build()
    {
        if (built) return true;
        if (document == null) return false;

        var tree = document.rootVisualElement;
        if (tree == null) return false;

        root = tree.Q("root");
        if (root == null) return false;

        scrim = root.Q("scrim");
        alarm = root.Q("alarm");
        toast = root.Q("toast");
        toastLine = root.Q<Label>("toast-line");
        servedLabel = root.Q<Label>("served");
        getaLabel = root.Q<Label>("geta");
        timeLabel = root.Q<Label>("time");

        bubble = root.Q("bubble");
        bubbleLine = root.Q<Label>("bubble-line");

        screen = root.Q("screen");
        screenStars = root.Q("screen-stars");
        screenKicker = root.Q<Label>("screen-kicker");
        screenTitle = root.Q<Label>("screen-title");
        screenNote = root.Q<Label>("screen-note");
        screenCountdown = root.Q<Label>("screen-countdown");
        screenPlates = root.Q<Label>("screen-plates");
        screenFish = root.Q<Label>("screen-fish");
        screenGerms = root.Q<Label>("screen-germs");
        screenMice = root.Q<Label>("screen-mice");
        screenClaps = root.Q<Label>("screen-claps");
        screenNext = root.Q<Button>("screen-next");
        screenHome = root.Q<Button>("screen-home");

        title = root.Q("title");
        titleStart = root.Q<Button>("title-start");
        titleCheckRows = root.Q("title-check-rows");
        titleCheckStatus = root.Q<Label>("title-check-status");
        // Looked up here and not with the rest of the start screen further
        // down, because the check below names every element it was given and
        // refuses to build the display if one of them is null. Anything in
        // that list has to be found before the check runs, and this one was
        // being found after it, which stopped the whole display being built.
        titleCount = root.Q<Label>("title-count");
        topBlock = root.Q("top");

        meterRoot = root.Q("meter");
        meterBar = root.Q("meter-bar");
        meterCaption = root.Q<Label>("meter-caption");
        meterWarn = root.Q("meter-warn");
        meterGood = root.Q("meter-good");
        meterGloss = root.Q("meter-gloss");
        meterFlare = root.Q("meter-flare");
        meterMarker = root.Q("meter-marker");
        meterSuccess = root.Q("meter-success");
        meterSuccessText = root.Q<Label>("meter-success-text");
        var meterSuccessGlow = root.Q("meter-success-glow");
        hint = root.Q("hint");
        hintLine = root.Q<Label>("hint-line");

        handoff = root.Q("handoff");
        handoffWord = root.Q<Label>("handoff-word");
        handoffWhere = root.Q<Label>("handoff-where");
        handoffSweep = root.Q("handoff-sweep");

        var row = root.Q("stars");

        // Everything the display needs is checked in one go, and anything
        // missing is named. The first version of this walked straight into the
        // elements it had just looked up, so one element renamed in the layout
        // file threw in Update on every single frame. Nothing was ever drawn
        // and the only clue was eleven thousand identical lines in the console.
        string missing = Missing(("scrim", scrim), ("alarm", alarm), ("toast", toast),
                                 ("toast-line", toastLine), ("served", servedLabel),
                                 ("geta", getaLabel),
                                 ("time", timeLabel), ("meter", meterRoot),
                                 ("meter-bar", meterBar),
                                 ("meter-caption", meterCaption), ("meter-warn", meterWarn),
                                 ("meter-good", meterGood), ("meter-gloss", meterGloss),
                                 ("meter-flare", meterFlare), ("meter-marker", meterMarker),
                                 ("meter-success", meterSuccess), ("meter-success-glow", meterSuccessGlow),
                                 ("meter-success-text", meterSuccessText),
                                 ("hint", hint), ("hint-line", hintLine), ("stars", row),
                                 ("handoff", handoff), ("handoff-word", handoffWord),
                                 ("handoff-where", handoffWhere),
                                 ("handoff-sweep", handoffSweep),
                                 ("bubble", bubble), ("bubble-line", bubbleLine),
                                 ("screen", screen), ("screen-stars", screenStars),
                                 ("screen-kicker", screenKicker),
                                 ("screen-title", screenTitle), ("screen-note", screenNote),
                                 ("screen-countdown", screenCountdown),
                                 ("screen-plates", screenPlates), ("screen-fish", screenFish),
                                 ("screen-germs", screenGerms), ("screen-mice", screenMice),
                                 ("screen-claps", screenClaps),
                                 ("screen-next", screenNext), ("screen-home", screenHome),
                                 ("title", title), ("title-start", titleStart),
                                 ("title-check-rows", titleCheckRows),
                                 ("title-check-status", titleCheckStatus),
                                 ("title-count", titleCount),
                                 ("top", topBlock));
        if (missing != null)
        {
            Debug.LogError("Shokunin: the display cannot be built. ShokuninHud.uxml "
                         + "has no element named " + missing + ". Nothing will be drawn.");
            return false;
        }

        scrim.style.backgroundImage = new StyleBackground(Images.DownwardWash(64));
        alarm.style.backgroundImage = new StyleBackground(Images.EdgeGlow(128));
        meterGloss.style.backgroundImage = new StyleBackground(Images.Gloss(96));
        meterFlare.style.backgroundImage = new StyleBackground(Images.Flare(128));
        meterFlare.style.unityBackgroundImageTintColor = Amber;

        // One star per star in the rules, so changing the number of stars in
        // the Inspector does not need the layout file changed as well.
        row.Clear();
        stars.Clear();
        var starImage = new StyleBackground(Images.Star(128));
        meterSuccessGlow.style.backgroundImage = new StyleBackground(Images.Flare(128));
        meterSuccess.Query<VisualElement>(className: "meter-success__star").ForEach(star => star.style.backgroundImage = starImage);
        for (int i = 0; i < game.startingStars; i++)
        {
            var piece = new VisualElement { name = "star-" + i, pickingMode = PickingMode.Ignore };
            piece.AddToClassList("star");
            piece.AddToClassList("star--held");
            piece.style.backgroundImage = starImage;
            piece.style.unityBackgroundImageTintColor = Amber;
            row.Add(piece);
            stars.Add(piece);
        }

        // The arrow shape behind each step. One picture, tinted per step by the
        // stylesheet, stretched to the size the stylesheet gives the element.
        var arrowTexture = Images.StepArrow(384, 112);
        var arrow = new StyleBackground(arrowTexture);
        stations.Clear();
        for (int i = 0; i < ShokuninGame.StepCount; i++)
        {
            var mark = root.Q("station-" + i);
            if (mark == null) continue;
            mark.style.backgroundImage = arrow;
            stations.Add(mark);
        }

        // The same stars again, at the size the end of stage card wants them.
        // They are built here rather than written into the layout file for the
        // same reason as the row at the top: the number of them is a rule.
        screenStars.Clear();
        screenStarList.Clear();
        for (int i = 0; i < game.startingStars; i++)
        {
            var piece = new VisualElement { name = "screen-star-" + i,
                                            pickingMode = PickingMode.Ignore };
            piece.AddToClassList("star");
            piece.style.backgroundImage = starImage;
            screenStars.Add(piece);
            screenStarList.Add(piece);
        }

        // The end of stage screen is the only part of the display anybody
        // clicks, so it is the only part that is given back the mouse. The
        // root ignores it, which is what stops the display swallowing clicks
        // meant for the Game view while a round is running.
        screen.pickingMode = PickingMode.Position;
        screenNext.clicked += OnNextStage;
        screenHome.clicked += OnStartOver;

        title.pickingMode = PickingMode.Position;
        titleStart.clicked += OnStart;

        // The one piece of setting up that is still a button. Pressed again
        // while the count is running, it stops it, because ten seconds of
        // holding a pose you have already given up on is a long time.
        titleNeutral = root.Q<Button>("title-neutral");
        if (titleNeutral != null)
            titleNeutral.clicked += () =>
            {
                if (tracking == null) return;
                if (tracking.CalibrationPending)
                {
                    tracking.CancelCalibrationCountdown();
                    neutralDeadline = -1f;
                }
                else
                {
                    float pressed = Time.realtimeSinceStartup;
                    tracking.BeginCalibrationCountdown(pressed);
                    neutralDeadline = pressed + NeutralHold;
                }
            };

        // The motion check, in the order a group would work through it: is the
        // camera on, can it see us, has neutral been set, and only then the
        // individual moves. A line out of that order sends somebody looking
        // for a fault in their own move when the camera is not even running.
        titleCheckRows.Clear();
        checks.Clear();
        AddCheck("Camera on");
        AddCheck("Everybody in frame");
        AddCheck("Neutral pose set");

        // Each player's own reading goes on their own panel.
        AddMove(root, 0, false);
        AddMove(root, 1, false);
        AddMove(root, 2, false);

        built = true;

        // Says enough to tell a layout problem from a picture problem without
        // anybody having to guess at it again.
        var starTexture = Images.Star(128);
        Debug.Log("Shokunin: the display is live. "
                + stars.Count + " stars, " + stations.Count + " steps. "
                + "Star picture " + (starTexture == null ? "MISSING"
                    : starTexture.width + "x" + starTexture.height) + ", "
                + "step picture " + (arrowTexture == null ? "MISSING"
                    : arrowTexture.width + "x" + arrowTexture.height) + ". "
                + "Screen " + Screen.width + "x" + Screen.height + ".");
        return true;
    }

    /// <summary>The name of the first thing that was not found, or null.</summary>
    static string Missing(params (string name, VisualElement found)[] wanted)
    {
        for (int i = 0; i < wanted.Length; i++)
            if (wanted[i].found == null) return wanted[i].name;
        return null;
    }

    static readonly Color Amber = new Color(0.91f, 0.71f, 0.30f);
    static readonly Color Vermilion = new Color(0.84f, 0.27f, 0.19f);
    static readonly Color Ash = new Color(0.40f, 0.39f, 0.37f);

    void Update()
    {
        if (!Build() || root == null) return;

if (tracking != null && ShokuninKey.Hit(ShokuninKey.Key.P))
        {
            tracking.showControls = !tracking.showControls;
            if (preview != null) preview.showPreview = tracking.showControls;
        }

        if (preview != null && ShokuninKey.Hit(ShokuninKey.Key.V))
            preview.showPreview = !preview.showPreview;

        root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show) return;

        ShowTitle();
        ShowMotionCheck();
        ShowServed();
        ShowGeta();
        ShowTime();
        ShowStations();
        ShowStars();
        ShowMeter();
        ShowHandoff();
        ShowHint();
        RunWalkAway();
    }

    // -------------------------------------------------------------- the meter

    /// <summary>
    /// Places the two coloured zones and the marker. Everything is set as a
    /// percentage of the bar, so none of this has to know how wide the bar
    /// actually is on screen, and the bar can be resized in the stylesheet
    /// without a line changing here.
    /// </summary>
    void ShowMeter()
    {
        // Taken off screen entirely once the station is finished, rather than
        // left in its waiting state. The waiting state hides the green band,
        // the yellow band and the marker, which left the bare red track lying
        // there saying nothing anybody could read. The station is over; the
        // meter has nothing left to say about it.
        bool cooking = game.CurrentPhase == ShokuninGame.Phase.Cooking;
        bool dropMode = cooking && dropper != null && !game.UsesMeter;
        bool dropLive = dropMode && game.DropIsLive;
        bool success = cooking && ((meter != null && meter.ClapSucceeded) || (dropper != null && dropper.ClapSucceeded));
        bool timingLive = cooking && meter != null && game.MeterIsLive;
        bool near = dropLive ? dropper.ClapNearMiss : timingLive && meter.ClapNearMiss;
        bool retry = dropLive ? dropper.ClapRetryPaused : timingLive && meter.ClapRetryPaused;
        bool miss = retry && !near;
        if (success || near || miss)
        {
            meterSuccess.EnableInClassList("meter-success--near", near);
            meterSuccess.EnableInClassList("meter-success--miss", miss);
            meterSuccessText.text = near ? "SO CLOSE!" : miss ? "TRY AGAIN" : "SUCCESS!!";
        }
        meterSuccess.EnableInClassList("meter-success--up", success || near || miss);

        bool uses = cooking
                 && game.Waiting == ShokuninGame.Pending.None
                 && (dropMode || (meter != null && game.UsesMeter && meter.yellowWidth > 0f));

        meterRoot.EnableInClassList("meter--up", uses);
        meterRoot.EnableInClassList("meter--drop", dropMode);
        if (!uses) return;

        bool live = dropLive || timingLive;
        meterRoot.EnableInClassList("meter--waiting", !live);
        meterRoot.EnableInClassList("meter--missed", retry && !near);

        meterCaption.text = !live ? "WAITING FOR THE PROP"
            : near ? "SO CLOSE — TRY AGAIN"
            : retry ? "MISS — TRY AGAIN"
            : dropMode ? "CURL YOUR FINGERS ON GREEN TO DROP"
            : game.CurrentStep == ShokuninGame.Step.Roll
                ? "STOP ON THE GREEN"
                : "CURL YOUR FINGERS ON THE GREEN";

        if (!live && !dropMode) return;

        float span = dropMode ? dropper.ActiveSwing * 2f : 1f;
        float centre = dropMode ? 0.5f + dropper.TargetOffset() / span : meter.ZoneCentre;
        float good = dropMode ? dropper.ClapHitTolerance / span : meter.GoodHalf;
        float warn = dropMode ? dropper.ClapNearTolerance / span : meter.WarnHalf;
        float marker = dropMode ? 0.5f + dropper.OffsetFromCentre() / span : meter.Marker;

        // The yellow band first, then the green one on top of the middle of it.
        PositionMeterBand(meterWarn, centre, warn);

        PositionMeterBand(meterGood, centre, good);

        // The glow is a fixed width, so it is pulled back by half of itself to
        // sit centred on the perfect zone.
        meterFlare.style.left = Length.Percent(centre * 100f);
        meterFlare.style.marginLeft = -90f;

        meterMarker.style.left = Length.Percent(Mathf.Clamp01(marker) * 100f);
        meterRoot.EnableInClassList("meter--perfect", live && !retry && Mathf.Abs(marker - centre) <= good);
    }

    static void PositionMeterBand(VisualElement band, float centre, float halfWidth)
    {
        float start = Mathf.Clamp01(centre - halfWidth);
        float end = Mathf.Clamp01(centre + halfWidth);
        band.style.left = Length.Percent(start * 100f);
        band.style.width = Length.Percent((end - start) * 100f);
    }

    // --------------------------------------------------------------- the hint

    void ShowHint()
    {
        string line = WhatToDoNow();
        bool any = !string.IsNullOrEmpty(line);

        hint.EnableInClassList("hint--up", any);
        if (any && hintLine.text != line) hintLine.text = line;
    }

    /// <summary>
    /// One line saying what the players have to do. It replaces the two blocks
    /// of text the meter and the floating food used to draw across the top of
    /// the screen, which landed on top of the stars and the clock.
    /// </summary>
    string WhatToDoNow()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return "";
        if (game.OnChair) return "On the chair. The food is safe";
        if (game.Waiting != ShokuninGame.Pending.None) return "";

        if (!game.ReadyToWork)
            return "P3: hold up the " + game.NeededProp.ToString().ToLowerInvariant();

        if (game.DropIsLive && dropper == null)
            return game.CurrentStep == ShokuninGame.Step.Plate
                ? "Drop the sushi when it is over the tray"
                : "Drop the tuna when it is over a bed of rice";

        return "";
    }

    void ShowServed()
    {
        string text = game.PlatesServed + "/" + game.ServesToClear;
        if (text == shownServed) return;
        shownServed = text;
        servedLabel.text = text;
        Beat(servedLabel);
    }

    /// <summary>
    /// How many pieces are on the geta. A plate only goes out at five, and
    /// the pieces left over from the last one stay there, so without this
    /// there is no way to tell how close the next plate is.
    /// </summary>
    void ShowGeta()
    {
        string text = game.PlatedPieces + "/" + game.piecesPerPlate;
        if (text == shownGeta) return;
        shownGeta = text;
        getaLabel.text = text;
        Beat(getaLabel);
    }

    // ------------------------------------------------------------ the bubble

    void OnPieceLost(ShokuninGame.Step step)
    {
        // The chop station throws the fish away, the roll station buries a bed
        // of rice in wasabi, and the plate station drops a finished piece.
        // Three different mistakes, so three different words for them.
        string line = step == ShokuninGame.Step.Chop ? "MISS!"
                    : step == ShokuninGame.Step.Roll ? "TOO MUCH WASABI!"
                    : "DROPPED IT!";
        Pop(line, true);
    }

    void OnPieceNearly(ShokuninGame.Step step)
    {
        Pop("TRY AGAIN!", false);
    }

    /// <summary>
    /// Puts the answer up over the bar and rocks the bar itself. The bubble
    /// says which mistake it was and the rocking says that something went
    /// wrong at all, which is the part a player catches without reading.
    /// </summary>
    void Pop(string line, bool bad)
    {
        if (!built) return;

        bubbleLine.text = line;
        bubble.EnableInClassList("bubble--bad", bad);
        bubble.AddToClassList("bubble--up");
        bubble.schedule.Execute(() => bubble.RemoveFromClassList("bubble--up"))
              .ExecuteLater(900);

        Seesaw(bad ? 3.4f : 2.1f);
    }

    /// <summary>
    /// Tips the bar one way, then the other, then flat: the movement a pair of
    /// scales makes when something is dropped on one end. It is written here
    /// rather than as a stylesheet animation because USS has no keyframes, so
    /// a sequence has to be three timed steps whatever happens.
    /// </summary>
    void Seesaw(float degrees)
    {
        if (meterBar == null) return;

        meterBar.style.rotate = new StyleRotate(new Rotate(new Angle(degrees, AngleUnit.Degree)));
        meterBar.schedule.Execute(() =>
            meterBar.style.rotate = new StyleRotate(new Rotate(new Angle(-degrees * 0.7f, AngleUnit.Degree))))
            .ExecuteLater(110);
        meterBar.schedule.Execute(() =>
            meterBar.style.rotate = new StyleRotate(new Rotate(new Angle(degrees * 0.3f, AngleUnit.Degree))))
            .ExecuteLater(220);
        meterBar.schedule.Execute(() =>
            meterBar.style.rotate = new StyleRotate(new Rotate(new Angle(0f, AngleUnit.Degree))))
            .ExecuteLater(330);
    }

    // ------------------------------------------------- the end of the stage

    void RememberStageClapCount()
    {
        clapsAtStageStart = tracking != null ? tracking.TotalClaps : 0;
    }

    /// <summary>
    /// The one screen both endings use. A cleared stage and a closed shop
    /// report the same numbers, so only the heading, the note and whether
    /// there is a next stage to go to actually change.
    /// </summary>
    void ShowScreen(ShokuninGame.Phase phase)
    {
        if (!Build()) return;

        bool cleared = phase == ShokuninGame.Phase.Cleared;
        bool lastStage = game.NoStageLeft;

        screenKicker.text = "STAGE " + game.Stage;
        screen.EnableInClassList("screen--closed", !cleared);

        screenTitle.text = cleared
            ? (lastStage ? "THE WHOLE SERVICE" : "SERVICE DONE")
            : (game.Stars <= 0 ? "SHOP CLOSED" : "TIME");

        screenNote.text = cleared
            ? (lastStage
                ? "Every plate went out, on the hardest service there is."
                : "All " + game.ServesToClear + " plates went out. The next service asks for one more.")
            : (game.Stars <= 0
                ? "The mice took the last star."
                : "The clock ran out with " + game.PlatesServed + " of "
                  + game.ServesToClear + " plates out.");

        screenPlates.text = game.PlatesServed.ToString();
        screenFish.text = game.WastedFish.ToString();
        screenGerms.text = game.ContaminatedSushi.ToString();
        screenMice.text = game.PlatesLostToMice.ToString();
        screenClaps.text = Mathf.Max(0, (tracking != null ? tracking.TotalClaps : 0) - clapsAtStageStart).ToString();

        for (int i = 0; i < screenStarList.Count; i++)
        {
            bool held = i < game.Stars;
            screenStarList[i].style.unityBackgroundImageTintColor = held ? Amber : Ash;
            screenStarList[i].EnableInClassList("star--lost", !held);
            screenStarList[i].EnableInClassList("star--held", held);
        }

        // A failed stage is played again from the beginning, so there is no
        // next stage to offer. On the last stage the button stays where it is
        // but goes dim, because taking it away would move the other button to
        // the middle of the card and read as a different screen.
        bool offerNext = cleared && !lastStage;
        screenNext.style.display = cleared ? DisplayStyle.Flex : DisplayStyle.None;
        screenNext.SetEnabled(offerNext);
        screenNext.EnableInClassList("button--spent", !offerNext);

        walkAwayLeft = walkAwaySeconds;
        shownWalkAway = -1;
        screenIsUp = true;
        screen.AddToClassList("screen--up");
    }

    /// <summary>
    /// The title is up whenever the rules say the round has not begun. It is
    /// driven from the phase rather than from an event, so a round that goes
    /// back to the title for any reason at all brings the screen with it.
    /// </summary>
    void ShowTitle()
    {
        bool up = game.CurrentPhase == ShokuninGame.Phase.Title;
        if (up == titleIsUp) return;

        titleIsUp = up;
        title.EnableInClassList("title--up", up);
        root.EnableInClassList("root--title", up);

        // The end of stage screen and the title are never up together. Coming
        // back to the title is the end of that screen's job.
        if (up) HideScreen();
    }

    void OnStart()
    {
        game.Begin();
    }

    // ----------------------------------------------------------- the hand off

    /// <summary>
    /// The beat between a station finishing and the elephant setting off.
    ///
    /// Nothing the players do has any effect during it, which is exactly why
    /// it needs saying out loud: a second of a game not responding reads as a
    /// game that has broken, not as a game that has been beaten. This says
    /// that the station is done, says where the elephant is going next, and
    /// draws the length of the wait as a bar so it is watched rather than
    /// endured.
    /// </summary>
    void ShowHandoff()
    {
        var waiting = game.Waiting;

        if (waiting != shownWaiting)
        {
            shownWaiting = waiting;
            bool up = waiting != ShokuninGame.Pending.None;

            handoff.EnableInClassList("handoff--up", up);
            handoff.EnableInClassList("handoff--back",
                                      waiting == ShokuninGame.Pending.Back);

            if (up)
            {
                handoffStarted = Time.time;

                // Going back is not a failure in this game, so neither line
                // says it is. The station really is finished either way; the
                // difference is only which way the elephant walks.
                handoffWord.text = "DONE";
                handoffWhere.text = waiting == ShokuninGame.Pending.Back
                    ? "BACK TO CUT FOR MORE FISH"
                    : "NEXT UP: " + NextStationName();
            }
        }

        if (waiting == ShokuninGame.Pending.None) return;

        float pause = Mathf.Max(0.05f, game.pauseBeforeMoving);
        float through = Mathf.Clamp01((Time.time - handoffStarted) / pause);
        handoffSweep.style.width = Length.Percent(through * 100f);
    }

    /// <summary>
    /// The station the elephant is about to arrive at, named the way the row
    /// of arrows at the top of the screen names it, so the two agree.
    /// </summary>
    string NextStationName()
    {
        switch (game.CurrentStep)
        {
            case ShokuninGame.Step.Chop: return "NIGIRI";
            case ShokuninGame.Step.Roll: return "SERVE";
            default: return "THE NEXT STATION";
        }
    }

    // ------------------------------------------------------ the motion check

    void AddCheck(string text, bool todo = false, bool p1 = false)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        row.AddToClassList("check");
        if (todo) row.AddToClassList("check--todo");
        if (p1) row.AddToClassList("check--p1");

        var dot = new VisualElement { pickingMode = PickingMode.Ignore };
        dot.AddToClassList("check__dot");

        var label = new Label(text) { pickingMode = PickingMode.Ignore };
        label.AddToClassList("check__label");

        row.Add(dot);
        row.Add(label);
        titleCheckRows.Add(row);
        checks.Add(new CheckLine { row = row, label = label, todo = todo });
    }

    /// <summary>
    /// The strip along the bottom of one player's panel. It is the same
    /// reading as a line in the camera's list and is lit by the same code.
    /// </summary>
    void AddMove(VisualElement root, int index, bool todo)
    {
        if (index < 0 || index >= moves.Length) return;

        var row = root.Q("move-check-" + index);
        var label = root.Q<Label>("move-state-" + index);
        if (row == null || label == null) return;

        row.EnableInClassList("move-check--todo", todo);
        if (todo) label.text = "NOT BUILT YET";

        moves[index] = new CheckLine
        {
            row = row,
            label = label,
            todo = todo,
            onText = "SEEN",
            offText = "TRY IT"
        };
    }

    /// <summary>
    /// Asks the camera what it can see and lights the lines that answer yes.
    /// Only runs while the title is up, because during a round the players are
    /// reading the meter and the clock, and because this walks the hands every
    /// frame.
    ///
    /// Read the same opening gesture that drives the swat in the kitchen.
    /// </summary>
    void ShowMotionCheck()
    {
        if (!titleIsUp || checks.Count < 3) return;

        float now = Time.realtimeSinceStartup;

        if (tracking == null)
        {
            for (int i = 0; i < checks.Count; i++) Light(checks[i], false, now);
            for (int i = 0; i < moves.Length; i++) Light(moves[i], false, now);
            titleCheckStatus.text = "There is no DigiPhant Controls object in the scene, "
                                  + "so nothing can be checked. Press T to swat the mice.";
            return;
        }

        bool onCamera = tracking.inputMode == InputMode.Camera;
        bool receiving = onCamera && tracking.ReceivedFrames > 0;

        int people = Mathf.Clamp(tracking.performerCount, 1, 4);
        int inFrame = 0;
        for (int i = 1; i <= people; i++)
            if (tracking.UsesRoleZones ? tracking.ZoneRecentlyVisible(i, now) : tracking.IsTracked(i, now)) inFrame++;
        bool enoughPeople = receiving && inFrame >= (people == 3 ? 2 : people);
        checks[1].label.text = people == 3 ? "Two or more players in frame" : "Everybody in frame";

        // The same performer ShokuninTrunkInput reads, so this panel cannot
        // report a hand that the trunk is not listening to.
        int who = tracking.TrunkPerformer;
        bool fistSeen = receiving && tracking.CountVisibleFists(who, now) > 0;
        int openGestures = trunkInput != null ? trunkInput.OpenGestureCount : 0;
        bool swept = receiving && openGestures > lastOpenGestureSeen;
        lastOpenGestureSeen = openGestures;

        Light(checks[0], onCamera, now);
        Light(checks[1], enoughPeople, now);
        Light(checks[2], receiving && tracking.IsCalibrated, now);

        // Each player's panel says which half of their own move the camera
        // has, because the difference between the two is the difference
        // between a hand it can see and a move that actually landed.
        //
        // P1 can be calibrated by raised wrists before a hand is armed.
        bool p1Calibrated = receiving && tracking.IsCalibrated && tracking.ClapPerformer != 0;
        bool clapSucceeded = tracking.ClapSucceeded;
        if (moves[0] != null)
            moves[0].onText = clapSucceeded ? "CURL SEEN" : tracking.ClapReady ? "HAND READY" : "P1 READY";
        Light(moves[0], p1Calibrated, now);

        // P2: a fist the camera can see, then that fist counted as opening.
        if (moves[1] != null) moves[1].onText = swept ? "HAND OPENED" : "FIST SEEN";
        Light(moves[1], fistSeen || swept, now);

        var p3 = moves[2];
        if (p3 != null)
        {
            bool seen = receiving && people >= 3 &&
                (tracking.UsesRoleZones ? tracking.ZoneRecentlyVisible(3, now) : tracking.IsTracked(3, now));
            bool ready = seen && tracking.IsCalibrated;
            p3.row.EnableInClassList(p3.onClass, ready);
            p3.label.text = ready ? "P3 READY" : seen ? "P3 IN FRAME" : "STEP INTO P3 ZONE";
        }

        // The button says what pressing it will do, which during the count
        // is stop it.
        // Nobody can hold a pose for a count they cannot see. The button
        // carries the seconds left, rounded up, so the last second shown is
        // 1 and not 0. The count can also be started from the tracking panel,
        // which this screen never hears about, so a pending count with no
        // deadline of ours falls back to the plain wording.
        if (!tracking.CalibrationPending) neutralDeadline = -1f;
        int holdLeft = neutralDeadline < 0 ? 0
                     : Mathf.Clamp(Mathf.CeilToInt(neutralDeadline - now), 0, (int)NeutralHold);

        // The number is beside the button rather than inside it, at the size
        // of a number on the counter. Inside the button it had to be button
        // sized, which is too small to read from where the players stand.
        bool counting = tracking.CalibrationPending && holdLeft > 0;
        if (titleCount != null)
        {
            titleCount.text = counting ? holdLeft.ToString() : "";
            titleCount.EnableInClassList("title__count--on", counting);
        }

        if (titleNeutral != null)
            titleNeutral.text = tracking.CalibrationPending
                              ? "HOLD STILL"
                              : tracking.IsCalibrated ? "SET NEUTRAL POSE AGAIN"
                                                      : "SET NEUTRAL POSE";

        string neutralHint = people == 3
            ? "Any two can set neutral. P1: one open palm or both hands up. P2: fist. P3: empty hands."
            : people == 2
            ? "P1: show one open palm or raise both hands in the left zone. P2 can join on the right."
            : "Show one open palm to register P1.";
        titleCheckStatus.text =
            !onCamera ? "Camera mode is off. Choose Camera in the panel on the left."
          : !receiving ? "Waiting for bridge.py. Start it in a terminal, then come back."
          : tracking.CalibrationPending ? $"{neutralHint} {holdLeft} seconds left."
          : !tracking.IsCalibrated ? $"Set neutral pose. {neutralHint}"
          : clapSucceeded ? "P1 curl detected. Open your hand to try again."
          : tracking.ClapReady ? "P1 ready. Curl the four fingers inward, keeping your thumb relaxed."
          : tracking.ClapPerformer != 0 ? "Show an open hand to get ready for P1's curl."
          : "Ready. Press START to begin.";
    }

    /// <summary>
    /// Lights one line. A line that has just come true is held lit for a
    /// moment afterwards, so a move that is over in a fifth of a second still
    /// registers to somebody standing back from the screen.
    /// </summary>
    void Light(CheckLine line, bool yes, float now)
    {
        if (line == null || line.todo) return;
        if (yes) line.litUntil = now + checkHoldSeconds;

        bool lit = now < line.litUntil;
        line.row.EnableInClassList(line.onClass, lit);
        if (line.onText != null) line.label.text = lit ? line.onText : line.offText;
    }

    void HideScreen()
    {
        if (!built) return;
        screenIsUp = false;
        walkAwayLeft = 0f;
        screen.RemoveFromClassList("screen--up");
    }

    /// <summary>
    /// Nobody clicked. The shop opens again from the first stage, which is
    /// what has to happen in a room where the three players have walked away
    /// and the next three are about to walk up to it.
    /// </summary>
    void RunWalkAway()
    {
        if (!screenIsUp) return;

        walkAwayLeft -= Time.deltaTime;

        int whole = Mathf.Max(0, Mathf.CeilToInt(walkAwayLeft));
        if (whole != shownWalkAway)
        {
            shownWalkAway = whole;
            screenCountdown.text = "BACK TO THE START IN " + whole;
        }

        if (walkAwayLeft > 0f) return;
        OnStartOver();
    }

    void OnNextStage()
    {
        HideScreen();
        game.NextStage();
    }

    void OnStartOver()
    {
        HideScreen();
        game.StartRound();
    }

    void ShowTime()
    {
        int whole = Mathf.Max(0, Mathf.CeilToInt(game.TimeLeft));
        string text = (whole / 60) + ":" + (whole % 60).ToString("00");
        if (text != shownTime)
        {
            shownTime = text;
            timeLabel.text = text;
        }

        bool late = game.TimeLeft <= lateSeconds;
        if (late == shownLate) return;
        shownLate = late;
        timeLabel.EnableInClassList("figure--late", late);
    }

    /// <summary>A short swell on a number that has just changed.</summary>
    void Beat(VisualElement element)
    {
        element.AddToClassList("figure--beat");
        element.schedule.Execute(() => element.RemoveFromClassList("figure--beat"))
               .ExecuteLater(170);
    }

    void ShowStations()
    {
        int at = (int)game.CurrentStep;
        for (int i = 0; i < stations.Count; i++)
        {
            stations[i].EnableInClassList("station--here", i == at);
            stations[i].EnableInClassList("station--done", i < at);
        }
    }

    /// <summary>
    /// Puts a star back after a restart. Losing one is animated from the event
    /// instead, because an animation cannot be driven from a comparison that
    /// only says the count is different now.
    /// </summary>
    void ShowStars()
    {
        for (int i = 0; i < stars.Count; i++)
        {
            if (i >= game.Stars) continue;
            if (!stars[i].ClassListContains("star--lost")) continue;

            stars[i].RemoveFromClassList("star--lost");
            stars[i].RemoveFromClassList("star--popping");
            stars[i].AddToClassList("star--held");
            stars[i].style.unityBackgroundImageTintColor = Amber;
        }
    }

    /// <summary>
    /// A star going out, in three beats: it swells and turns white hot, then it
    /// goes the colour of tuna, then it darkens and tips over as it falls. The
    /// loss is something the players should see happen, rather than a star that
    /// is quietly already grey the next time anybody looks.
    /// </summary>
    void OnStarLost(int starsLeft)
    {
        Say("A MOUSE GOT THE FOOD", "warn");

        if (built && alarm != null)
        {
            alarm.AddToClassList("alarm--on");
            alarm.schedule.Execute(() => alarm.RemoveFromClassList("alarm--on"))
                 .ExecuteLater(90);
        }

        // The event reports how many are left, so the one that just went out is
        // the one sitting at that index.
        if (!built || starsLeft < 0 || starsLeft >= stars.Count) return;
        var star = stars[starsLeft];

        star.RemoveFromClassList("star--held");
        star.AddToClassList("star--popping");
        star.style.unityBackgroundImageTintColor = Color.white;

        star.schedule.Execute(() =>
        {
            star.style.unityBackgroundImageTintColor = Vermilion;
        }).ExecuteLater(170);

        star.schedule.Execute(() =>
        {
            star.RemoveFromClassList("star--popping");
            star.AddToClassList("star--lost");
            star.style.unityBackgroundImageTintColor = Ash;
        }).ExecuteLater(330);
    }

    void Say(string line, string tone)
    {
        if (!Build()) return;

        toastLine.text = line;
        toastLine.EnableInClassList("toast__line--warn", tone == "warn");
        toastLine.EnableInClassList("toast__line--good", tone == "good");

        toast.AddToClassList("toast--up");
        toast.schedule.Execute(() => toast.RemoveFromClassList("toast--up"))
             .ExecuteLater((long)(messageSeconds * 1000f));
    }

    // ------------------------------------------------- the generated pictures

    /// <summary>
    /// The three shapes the display needs that a gradient can describe exactly.
    /// They are built once each and shared by every element that uses them.
    /// </summary>
    static class Images
    {
        static Texture2D wash, glow, star, gloss, flare, arrow;

        /// <summary>Black at the top edge, clear further down.</summary>
        public static Texture2D DownwardWash(int height)
        {
            if (wash != null) return wash;
            wash = New(1, height);

            for (int y = 0; y < height; y++)
            {
                float down = 1f - y / (float)(height - 1);   // 0 at the top row
                // Raised to a power so the wash is strong where the text sits
                // and gone well before it reaches the counter.
                float alpha = Mathf.Pow(1f - down, 2.1f) * 0.78f;
                wash.SetPixel(0, y, new Color(0.03f, 0.04f, 0.06f, alpha));
            }

            wash.Apply();
            return wash;
        }

        /// <summary>Red at every edge of the screen, clear in the middle.</summary>
        public static Texture2D EdgeGlow(int size)
        {
            if (glow != null) return glow;
            glow = New(size, size);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // How far this pixel is from the nearest edge, as a share of
                    // half the picture. The nearest edge is what matters, so the
                    // glow hugs all four sides instead of the corners only.
                    float half = size * 0.5f;
                    float fromEdge = Mathf.Min(Mathf.Min(x, size - 1 - x),
                                               Mathf.Min(y, size - 1 - y)) / half;
                    float alpha = Mathf.Pow(1f - Mathf.Clamp01(fromEdge), 3.2f) * 0.62f;
                    glow.SetPixel(x, y, new Color(0.84f, 0.27f, 0.19f, alpha));
                }
            }

            glow.Apply();
            return glow;
        }

        /// <summary>
        /// Light falling across a bar: a highlight along the top edge, nothing
        /// through the middle, a shadow along the bottom. Laid over the whole
        /// timing bar, this is what turns flat coloured rectangles into
        /// something that reads as lit and slightly sunken.
        /// </summary>
        public static Texture2D Gloss(int height)
        {
            if (gloss != null) return gloss;
            gloss = New(1, height);

            for (int y = 0; y < height; y++)
            {
                // The texture's first row is the bottom of the picture, so the
                // highlight is written at the far end.
                float down = 1f - y / (float)(height - 1);
                Color pixel;

                if (down < 0.42f)
                {
                    float strength = Mathf.Pow(1f - down / 0.42f, 1.6f) * 0.30f;
                    pixel = new Color(1f, 1f, 1f, strength);
                }
                else
                {
                    float strength = Mathf.Pow((down - 0.42f) / 0.58f, 1.5f) * 0.34f;
                    pixel = new Color(0f, 0f, 0f, strength);
                }

                gloss.SetPixel(0, y, pixel);
            }

            gloss.Apply();
            return gloss;
        }

        /// <summary>
        /// A five sided box with a point on its right edge and a notch cut out
        /// of its left, so a row of them interlocks and reads as a sequence of
        /// steps. White, and tinted by the stylesheet.
        /// </summary>
        public static Texture2D StepArrow(int width, int height)
        {
            if (arrow != null) return arrow;
            arrow = New(width, height);

            float point = height * 0.5f;          // how far the point sticks out
            float half = height * 0.5f;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // How far along its own slope the pixel is, measured from
                    // the middle row outwards. Both the point and the notch are
                    // the same diagonal, which is what makes them interlock.
                    float fromMiddle = Mathf.Abs(y + 0.5f - half);
                    float rightEdge = width - point * (fromMiddle / half);
                    float leftEdge = point - point * (fromMiddle / half);

                    // Measured against the nearer edge, so the diagonals come
                    // out smooth rather than stepped.
                    float inside = Mathf.Min(rightEdge - (x + 0.5f), (x + 0.5f) - leftEdge);
                    float alpha = Mathf.Clamp01(inside);

                    arrow.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            arrow.Apply();
            return arrow;
        }

        /// <summary>A soft round glow, brightest in the middle.</summary>
        public static Texture2D Flare(int size)
        {
            if (flare != null) return flare;
            flare = New(size, size);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float away = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half;
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - away), 2.6f);
                    flare.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            flare.Apply();
            return flare;
        }

        /// <summary>A five pointed star, white, on nothing.</summary>
        public static Texture2D Star(int size)
        {
            if (star != null) return star;
            star = New(size, size);

            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                float radius = (i % 2 == 0) ? 0.48f : 0.195f;

                // Plus, not minus. SetPixel counts rows from the bottom of the
                // texture, and subtracting here put the first point of the star
                // at the bottom, so every star in the game stood on its point
                // with two points in the air.
                points[i] = new Vector2(0.5f + Mathf.Cos(angle) * radius,
                                        0.5f + Mathf.Sin(angle) * radius) * size;
            }

            var clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Four samples per pixel, so the points of the star do not
                    // come out ragged at the size it is drawn.
                    int hits = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        var p = new Vector2(x + (s % 2 == 0 ? 0.25f : 0.75f),
                                            y + (s < 2 ? 0.25f : 0.75f));
                        if (Inside(points, p)) hits++;
                    }

                    star.SetPixel(x, y, hits == 0 ? clear
                                                  : new Color(1f, 1f, 1f, hits / 4f));
                }
            }

            star.Apply();
            return star;
        }

        static Texture2D New(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        /// <summary>Crossing count test, so the star can be any shape we like.</summary>
        static bool Inside(Vector2[] shape, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
            {
                if ((shape[i].y > point.y) == (shape[j].y > point.y)) continue;
                float cross = (shape[j].x - shape[i].x) * (point.y - shape[i].y)
                            / (shape[j].y - shape[i].y) + shape[i].x;
                if (point.x < cross) inside = !inside;
            }
            return inside;
        }
    }
}
