using System;
using UnityEngine;

/// <summary>
/// Team Shokunin: the rules of the round, and nothing else.
///
/// The elephant works its way along three stations, chop, roll and plate.
/// At the chop station it cuts a stock of five pieces of tuna. It carries that
/// stock to the roll station and works through it piece by piece, then carries
/// what survived to the plate station and puts it on the geta.
///
/// How a plate goes out.
///
/// The geta is a running pile, not a basket that is emptied every lap. Every
/// finished piece adds one to it. The moment it reaches five, one plate goes
/// out and those five leave the geta. Anything over five stays where it is and
/// becomes the start of the next plate, so nothing a player made is ever
/// thrown away for being in the wrong lap.
///
/// A plate is never served short. If the stock runs out with four or fewer on
/// the geta, the elephant walks back to the chop station and cuts more, and
/// the part plate sits on the geta the whole time. An earlier version served
/// whatever was there, which meant three pieces counted the same as five.
///
/// What a mistake costs.
///
/// The timing meter has three bands. Green finishes the piece. Yellow is a
/// near miss: nothing is made and nothing is lost, so the players simply try
/// again, and the only cost is time. Red ruins the piece in hand.
///
/// A drop is judged by where it lands instead. Landing on any free bed of rice
/// is fine, including a neighbour's. Landing on bare counter, or on a piece
/// that is already finished, ruins it and leaves it lying there until the
/// elephant comes back round to the chop station.
///
/// Missing never costs a star. It only costs time, and time is what ends the
/// round. Mice are the only thing that takes a star.
///
/// This component holds the state and the rules. It reads no input and draws
/// nothing. The meter, the mice, the props and the display are separate
/// components that call the methods below and listen to the events.
/// </summary>
[DisallowMultipleComponent]
public class ShokuninGame : MonoBehaviour
{
    public enum Step { Chop = 0, Roll = 1, Plate = 2 }
    /// <summary>
    /// Title is where a round starts and where it comes back to. Nothing runs
    /// in it: no clock, no mice, no station work. It is there because three
    /// people need time to stand where the camera can see them, and the round
    /// used to be running and half over by the time they had.
    /// </summary>
    public enum Phase { Title, Cooking, Cleared, Closed }

    /// <summary>
    /// What the station is waiting to do next. Moving the elephant is its own
    /// visible change, so it waits here instead of happening inside the hit
    /// that finished the work.
    /// </summary>
    public enum Pending { None, CarryOn, Back }

    /// <summary>What P3 is holding up. The picture P3 shows decides this.</summary>
    public enum Prop { None, Knife, Wasabi, Tuna, Tray, Chair }

    /// <summary>
    /// Which version of the written rules this file carries out.
    ///
    /// It matches the version printed at the top of Docs/GameRules_EN.md and
    /// Docs/GameRules_JA.md, and it is written into the console every time a
    /// stage opens. Anybody can then tell, from a screenshot or from the log,
    /// which set of rules the build in front of them is actually running,
    /// without opening a single file.
    ///
    /// The history, shortest first.
    ///
    /// 1  The three stations. Five pieces made a plate, and the plate went out
    ///    when somebody pressed for it.
    /// 2  A full geta went out by itself, and the meter's yellow band counted
    ///    as a slower success.
    /// 3  The geta became a running pile that carries over between laps, a
    ///    plate is never served short, stages ask for one more plate each up
    ///    to five, and yellow became a near miss that costs nothing but time.
    /// 4  A round opens on a start screen and waits there. Nothing runs until
    ///    the players press start, and both end of stage screens come back to
    ///    it rather than dropping straight into the next stage.
    /// 5  The elephant moves itself. A station that has nothing left to do
    ///    waits a beat and then slides on, or walks back, by itself. Until now
    ///    something had to call Advance, and nothing in the finished game ever
    ///    did, so a real round stopped dead at the end of the first station.
    /// 6  One bed of rice gets one attempt, in order, left to right. A bed
    ///    that was buried in wasabi is finished with and the next slice goes
    ///    to the next bed along. The working bed used to be counted from the
    ///    successes alone, so a ruined bed was handed the next slice as well:
    ///    two heaps of wasabi could pile onto one bed, fish could be laid on
    ///    top of a ruined one, and the last bed of the five was never offered
    ///    at all.
    /// 7  The fish is let go over the bed of rice that is in play, not over
    ///    the middle of the station, and that bed is marked with an arrow and
    ///    a lamp. The rules used to say any free bed would do, which was never
    ///    built and could not be: the wasabi goes on one named bed, so fish
    ///    landing anywhere else would finish a piece with no wasabi on it.
    /// 8  The geta is aimed at the same way. The free space on it is marked
    ///    and the sushi has to be let go over that space, instead of over the
    ///    middle of the station while the piece appeared wherever the next
    ///    free slot happened to be.
    /// 9  A ruined piece never lands on the geta. It used to sit in the slot
    ///    it was aimed at, which left something in the way of the place the
    ///    players were next being told to aim at. It scatters on the bare
    ///    counter instead.
    /// 10 Food ruined on a retry is counted. The meter and the dropper give
    ///    the same piece back instead of taking one of the five away, which
    ///    is what makes a station worth trying again, but nothing told the
    ///    rules it had happened, so the results screen reported no wasted
    ///    fish and no germs however badly a round went.
    ///
    /// Raise this number whenever the rules change in a way a player would
    /// notice, and write the same number into both rules documents in the
    /// same commit.
    /// </summary>
    public const string RulesVersion = "10";

    public const int StepCount = 3;

    /// <summary>The hardest stage. The target stops climbing here.</summary>
    public const int LastStage = 5;

    [Header("Plate")]
    [Tooltip("How many pieces the chop station cuts before the elephant moves on.")]
    [Range(1, 10)] public int piecesPerPlate = 5;

    [Header("Round")]
    [Tooltip("Which stage the round starts on. Stage one asks for one plate.")]
    [Range(1, 5)] public int startingStage = 1;

    [Tooltip("How long the whole round lasts, in seconds.")]
    [Min(10f)] public float roundSeconds = 180f;

    [Header("Stars")]
    [Range(1, 5)] public int startingStars = 5;

    [Header("Chair")]
    [Tooltip("How long the elephant stays up on the chair, in seconds.")]
    [Min(0.5f)] public float chairSeconds = 4f;

    // ---- state -------------------------------------------------------

    public Phase CurrentPhase { get; private set; } = Phase.Title;
    public Step CurrentStep { get; private set; } = Step.Chop;
    public int Stars { get; private set; }
    public int PlatesServed { get; private set; }
    public float TimeLeft { get; private set; }
    public bool OnChair { get; private set; }

    /// <summary>Which stage this is, counting from one.</summary>
    public int Stage { get; private set; } = 1;

    /// <summary>How many plates this stage asks for.</summary>
    public int ServesToClear => Mathf.Clamp(Stage, 1, LastStage);

    /// <summary>
    /// Finished pieces sitting on the geta. It survives the walk back to the
    /// chop station, which is what lets a part plate be finished off later.
    /// </summary>
    public int PlatedPieces { get; private set; }

    /// <summary>What P3 is holding up right now.</summary>
    public Prop Held { get; private set; } = Prop.None;

    /// <summary>Set when the work at this station is done and the elephant is about to move.</summary>
    public Pending Waiting { get; private set; } = Pending.None;

    [Tooltip("Seconds the elephant stands at a finished station before it "
           + "moves itself to the next one.")]
    [Min(0f)] public float pauseBeforeMoving = 1.1f;

    /// <summary>Counts down to the move the station is waiting for.</summary>
    float moveLeft;

    /// <summary>At the roll station the wasabi goes on before the tuna does.</summary>
    public bool WasabiIsOn { get; private set; }

    /// <summary>The prop the station is waiting for before anything can happen.</summary>
    public Prop NeededProp
    {
        get
        {
            switch (CurrentStep)
            {
                case Step.Chop: return Prop.Knife;
                case Step.Roll: return WasabiIsOn ? Prop.Tuna : Prop.Wasabi;
                default: return Prop.Tray;
            }
        }
    }

    /// <summary>True once P3 is holding what this station is waiting for.</summary>
    public bool ReadyToWork => CanWork && Held == NeededProp;

    /// <summary>
    /// The sliding meter is used for cutting and for grinding the wasabi.
    /// Putting the tuna on the rice and the sushi on the geta is done by
    /// dropping the food from above instead.
    /// </summary>
    public bool UsesMeter => CurrentStep == Step.Chop
                          || (CurrentStep == Step.Roll && !WasabiIsOn);

    public bool MeterIsLive => ReadyToWork && UsesMeter;
    public bool DropIsLive => ReadyToWork && !UsesMeter;

    /// <summary>Pieces carried into this station and not worked on yet.</summary>
    public int Stock { get; private set; }

    /// <summary>Pieces finished at this station, waiting to be carried on.</summary>
    public int MadeHere { get; private set; }

    // What the clear and fail screens report. Fish is counted at the chop and
    // roll stations, germs only at the plate, because a piece that hits the
    // floor at the last moment is a different kind of mistake from one that
    // was cut badly.
    public int WastedFish { get; private set; }
    public int ContaminatedSushi { get; private set; }
    public int PlatesLostToMice { get; private set; }

    /// <summary>Beds of rice ruined by too much wasabi, as a bit per bed.</summary>
    public int SpoiledBeds { get; private set; }

    /// <summary>
    /// How many beds of rice the roll station has finished with, however they
    /// ended. It counts ruined beds as well as good ones, which is the whole
    /// point of it: five slices of fish meet five beds of rice, one each, and
    /// a bed that was buried in wasabi has had its turn.
    /// </summary>
    public int BedsUsed { get; private set; }

    /// <summary>True if this bed of rice has had too much wasabi put on it.</summary>
    public bool BedIsSpoiled(int bed) => bed >= 1 && bed <= 32
                                      && (SpoiledBeds & (1 << (bed - 1))) != 0;

    // ---- events ------------------------------------------------------

    public event Action<Step> StepChanged;
    public event Action SentBackToStart;

    /// <summary>The elephant is at the chop station again, however it got there.</summary>
    public event Action StationsReset;

    public event Action<Step, bool> PieceFinished;   // step, was it perfect
    public event Action<Step> PieceLost;

    /// <summary>A near miss: nothing made, nothing lost, try again.</summary>
    public event Action<Step> PieceNearly;

    /// <summary>A drop that landed where it should not have. The number is the bed.</summary>
    public event Action<Step, int> DropFell;

    /// <summary>A bed of rice took too much wasabi and can hold no fish.</summary>
    public event Action<int> BedSpoiled;

    // The visible kitchen listens to these. The number is which piece it is,
    // counting from one, so the kitchen knows which rice bed to put it on.
    public event Action<int> SliceCut;
    public event Action<int> WasabiPlaced;
    public event Action<int> TunaPlaced;
    public event Action<int> SushiPlated;

    /// <summary>A fresh round: everything on the counter goes away.</summary>
    public event Action CounterCleared;
    public event Action<int> PlateServed;            // how many pieces were on it
    public event Action<int> StarLost;               // stars left
    public event Action<Prop> HeldPropChanged;
    public event Action<bool> ChairChanged;          // is the elephant up on the chair
    public event Action<Phase> RoundEnded;
    public event Action<string> Shout;               // one short line for the display

    /// <summary>At the chop station there is always more fish to cut.</summary>
    public bool AtFirstStation => CurrentStep == Step.Chop;

    /// <summary>Pieces still to cut before the elephant leaves the chop station.</summary>
    public int RemainingToCut => AtFirstStation ? Mathf.Max(0, piecesPerPlate - MadeHere) : 0;

    /// <summary>True once the last stage has been cleared and there is no next one.</summary>
    public bool NoStageLeft => Stage >= LastStage;

    float chairLeft;

    // ---- the round ---------------------------------------------------

    void OnEnable() => StartRound();

    /// <summary>
    /// Back to the title screen, with everything wiped and the clock stopped.
    /// This is where the game opens and where both end of stage screens send
    /// the players when they are finished.
    /// </summary>
    public void StartRound()
    {
        Open(Mathf.Clamp(startingStage, 1, LastStage), Phase.Title);
        Shout?.Invoke("Waiting at the title");
    }

    /// <summary>The players pressed start. The first stage begins now.</summary>
    public void Begin()
    {
        if (CurrentPhase != Phase.Title) return;
        StartStage(Stage);
    }

    /// <summary>The next stage up, which asks for one more plate than this one.</summary>
    public void NextStage()
    {
        StartStage(Mathf.Clamp(Stage + 1, 1, LastStage));
    }

    void StartStage(int stage)
    {
        Open(stage, Phase.Cooking);

        Shout?.Invoke("Stage " + Stage + ": " + ServesToClear + " to serve");

        // Printed every time a stage opens, so a screenshot of the console
        // says which rules this build is running.
        Debug.Log("Shokunin: rules version " + RulesVersion + ". Stage " + Stage
                + " asks for " + ServesToClear + " plates of " + piecesPerPlate + ".");
    }

    /// <summary>
    /// Puts everything back to the start of a stage. The phase decides whether
    /// the players are looking at the title screen or already cooking, and
    /// nothing else about it changes between the two.
    /// </summary>
    void Open(int stage, Phase phase)
    {
        // Forced, because a component already saved in the scene keeps the
        // number it was given when it was added, so changing the default
        // above would do nothing to the one in the scene. Five pieces is one
        // plate, and the whole carry over rule is written around that number.
        piecesPerPlate = 5;

        Stage = Mathf.Clamp(stage, 1, LastStage);

        Stars = startingStars;
        PlatesServed = 0;
        PlatedPieces = 0;
        WastedFish = 0;
        ContaminatedSushi = 0;
        PlatesLostToMice = 0;
        SpoiledBeds = 0;
        TimeLeft = roundSeconds;
        CurrentPhase = phase;
        OnChair = false;
        chairLeft = 0f;
        Stock = 0;
        MadeHere = 0;
        BedsUsed = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        Waiting = Pending.None;
        CurrentStep = Step.Chop;
        CounterCleared?.Invoke();
        StepChanged?.Invoke(CurrentStep);
        StationsReset?.Invoke();
    }

    void Update()
    {
        if (CurrentPhase != Phase.Cooking) return;

        if (OnChair)
        {
            chairLeft -= Time.deltaTime;
            if (chairLeft <= 0f)
            {
                OnChair = false;
                ChairChanged?.Invoke(false);
            }
        }

        // The elephant moves itself. Nobody is holding a controller: three
        // people are standing in front of a camera with their hands full, and
        // there is no gesture in the game that means "now walk". A station with
        // nothing left to do stands still for a beat, so the last piece is seen
        // landing, and then goes.
        if (Waiting != Pending.None)
        {
            moveLeft -= Time.deltaTime;
            if (moveLeft <= 0f) Advance();
        }

        TimeLeft -= Time.deltaTime;
        if (TimeLeft > 0f) return;

        TimeLeft = 0f;
        EndRound(Phase.Closed);
    }

    // ---- what the players do -----------------------------------------

    /// <summary>
    /// P3 held something up. Holding the chair puts the elephant up on it,
    /// and anything else is the prop the station may be waiting for.
    /// </summary>
    public void HoldProp(Prop prop)
    {
        if (CurrentPhase != Phase.Cooking) return;

        if (prop == Prop.Chair) { RaiseChair(); return; }
        if (Held == prop) return;

        Held = prop;
        HeldPropChanged?.Invoke(prop);
    }

    /// <summary>The meter was hit inside the green band, or a drop landed well.</summary>
    public void Hit(bool perfect = false)
    {
        if (!ReadyToWork) return;

        if (CurrentStep == Step.Roll && !WasabiIsOn)
        {
            // The wasabi goes on first, and no slice is used up for it.
            WasabiIsOn = true;
            PieceFinished?.Invoke(CurrentStep, perfect);
            WasabiPlaced?.Invoke(BedInUse);
            Shout?.Invoke("Wasabi on");
            return;
        }

        if (!AtFirstStation)
        {
            if (Stock <= 0) return;
            Stock--;
        }

        WasabiIsOn = false;

        if (CurrentStep == Step.Plate)
        {
            // Onto the running pile, not into a basket that is emptied every
            // lap. This is what carries a part plate over.
            PlatedPieces++;
            MadeHere++;
            PieceFinished?.Invoke(CurrentStep, perfect);
            SushiPlated?.Invoke(PlatedPieces);
            CheckStation();
            return;
        }

        MadeHere++;
        PieceFinished?.Invoke(CurrentStep, perfect);

        if (CurrentStep == Step.Chop) SliceCut?.Invoke(MadeHere);
        else
        {
            // The bed the wasabi went on, named the same way both times, so
            // the fish cannot land on a different bed from its own wasabi.
            TunaPlaced?.Invoke(BedInUse);
            BedDone();
        }

        CheckStation();
    }

    /// <summary>
    /// The meter was pressed on the yellow band, just outside the green one.
    /// Nothing is finished and nothing is lost: the players try the same piece
    /// again, and the only thing it cost them is the time it took.
    /// </summary>
    public void Nearly()
    {
        if (!ReadyToWork) return;

        PieceNearly?.Invoke(CurrentStep);
        Shout?.Invoke("Try again");
    }

    /// <summary>
    /// The meter was pressed on the bare red track. At the chop station the
    /// fish is cut wrong and thrown away. At the roll station the hand slips
    /// on the grater, the bed of rice takes far too much wasabi, and no fish
    /// can go on it: that piece is skipped and the ruined bed sits there until
    /// the elephant comes back round to the chop station.
    /// </summary>
    public void Miss()
    {
        if (!ReadyToWork) return;

        if (AtFirstStation)
        {
            WastedFish++;
            PieceLost?.Invoke(CurrentStep);
            Shout?.Invoke("Cut badly");
            return;
        }

        if (CurrentStep == Step.Roll && !WasabiIsOn)
        {
            if (Stock <= 0) return;

            int bed = BedInUse;
            Stock--;
            MarkBedSpoiled(bed);
            BedDone();
            WastedFish++;
            PieceLost?.Invoke(CurrentStep);
            BedSpoiled?.Invoke(bed);
            Shout?.Invoke("Too much wasabi on bed " + bed);
            CheckStation();
            return;
        }

        if (Stock <= 0) return;
        Stock--;
        WasabiIsOn = false;
        BedDone();

        if (CurrentStep == Step.Plate) ContaminatedSushi++;
        else WastedFish++;

        PieceLost?.Invoke(CurrentStep);
        Shout?.Invoke(CurrentStep == Step.Plate ? "Plate broke" : "Wasted");
        CheckStation();
    }

    /// <summary>
    /// A move landed outside the green band, or a piece was let go over the
    /// wrong place, and the food is thrown away: but the players get the same
    /// piece again instead of losing one of the five. Only the tally of
    /// ruined food moves.
    ///
    /// This is the counting half of Miss and DropMissed, for the retry the
    /// meter and the dropper give in place of taking the piece away. Nothing
    /// here moves the game on, because the piece has not been finished with.
    /// </summary>
    public void WasteOnRetry()
    {
        if (!ReadyToWork) return;

        if (CurrentStep == Step.Plate) ContaminatedSushi++;
        else WastedFish++;
    }

    /// <summary>
    /// A dropped piece landed where it should not have: on bare counter, or on
    /// top of something already finished. It is ruined and it stays lying
    /// where it fell until the elephant returns to the chop station.
    /// </summary>
    public void DropMissed()
    {
        if (!ReadyToWork || UsesMeter) return;
        if (Stock <= 0) return;

        int bed = CurrentStep == Step.Plate ? PlatedPieces + 1 : BedInUse;

        Stock--;
        WasabiIsOn = false;
        BedDone();

        if (CurrentStep == Step.Plate) ContaminatedSushi++;
        else WastedFish++;

        PieceLost?.Invoke(CurrentStep);
        DropFell?.Invoke(CurrentStep, bed);
        Shout?.Invoke("Dropped it");
        CheckStation();
    }

    /// <summary>
    /// Which bed of rice the roll station is working on, counting from one.
    ///
    /// Counted from the beds finished with, not from the pieces made. Counting
    /// the successes meant a ruined bed stayed the working bed, so the next
    /// slice went to the bed that had just been written off.
    /// </summary>
    int BedInUse => Mathf.Clamp(BedsUsed + 1, 1, Mathf.Max(1, piecesPerPlate));

    /// <summary>
    /// This bed is finished with, whatever happened to it. Only the roll
    /// station lays food on beds of rice, so only the roll station counts.
    /// </summary>
    void BedDone()
    {
        if (CurrentStep == Step.Roll) BedsUsed++;
    }

    void MarkBedSpoiled(int bed)
    {
        if (bed < 1 || bed > 32) return;
        SpoiledBeds |= 1 << (bed - 1);
    }

    /// <summary>
    /// A mouse got through to the food. A star comes off, and that is all: it
    /// used to wipe out the plate in progress as well, which made a round
    /// almost impossible to walk through from end to end.
    /// </summary>
    public void MouseReachedFood()
    {
        if (!CanWork) return;

        PlatesLostToMice++;
        Shout?.Invoke("A mouse got the food");
        TakeStar();
    }

    /// <summary>
    /// P3 held up the chair. The elephant climbs on it, the food is safe and
    /// the mice clear out. The mice component listens to ChairChanged.
    /// </summary>
    public void RaiseChair()
    {
        if (CurrentPhase != Phase.Cooking || OnChair) return;
        chairLeft = chairSeconds;
        OnChair = true;
        ChairChanged?.Invoke(true);
        Shout?.Invoke("Up on the chair");
    }

    bool CanWork => CurrentPhase == Phase.Cooking && !OnChair && Waiting == Pending.None;

    // ---- the machinery behind it --------------------------------------

    /// <summary>
    /// Decides whether the elephant stays, moves on, or walks back. At the
    /// chop station it leaves once it has cut five. Everywhere else it works
    /// until the stock in hand runs out.
    /// </summary>
    void CheckStation()
    {
        // A full geta goes out by itself. Five pieces is one plate and one
        // point, and asking for a separate press to send it out only put a
        // pause between finishing the plate and being told so.
        if (CurrentStep == Step.Plate && PlatedPieces >= piecesPerPlate)
        {
            ServePlate();
            return;
        }

        if (AtFirstStation)
        {
            if (MadeHere < piecesPerPlate) return;
            WaitToMove(Pending.CarryOn);
            Shout?.Invoke("Five ready, moving on");
            return;
        }

        if (Stock > 0) return;

        if (CurrentStep == Step.Plate)
        {
            // The geta is short of a plate, so there is nothing to serve and
            // nothing more to put on it. Back for more fish, and what is on
            // the geta stays there.
            WaitToMove(Pending.Back);
            Shout?.Invoke(PlatedPieces + " on the geta, going back for " +
                          (piecesPerPlate - PlatedPieces) + " more");
            return;
        }

        if (MadeHere <= 0)
        {
            WaitToMove(Pending.Back);
            Shout?.Invoke("Nothing left, going back");
            return;
        }

        WaitToMove(Pending.CarryOn);
        Shout?.Invoke("Moving on");
    }

    /// <summary>
    /// Holds the station for a beat, then moves. Every place that decides the
    /// elephant is finished somewhere goes through here, so there is one
    /// answer to how long it waits and no way to set the move without setting
    /// the clock that performs it.
    /// </summary>
    void WaitToMove(Pending move)
    {
        Waiting = move;
        moveLeft = pauseBeforeMoving;
    }

    /// <summary>
    /// Does the move the station is waiting for. It is a step of its own,
    /// because the elephant sliding along the counter is its own change on
    /// screen.
    ///
    /// Update calls this by itself once the pause is over. It stays public for
    /// the rules check, which walks a whole round with no clock running.
    /// </summary>
    public void Advance()
    {
        var waiting = Waiting;
        Waiting = Pending.None;

        switch (waiting)
        {
            case Pending.CarryOn: CarryOn(); break;
            case Pending.Back: BackToStart(); break;
        }
    }

    void CarryOn()
    {
        Stock = MadeHere;
        MadeHere = 0;
        BedsUsed = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        HeldPropChanged?.Invoke(Held);
        CurrentStep += 1;
        StepChanged?.Invoke(CurrentStep);
        Shout?.Invoke("On to " + CurrentStep + " with " + Stock);
    }

    void BackToStart()
    {
        SentBackToStart?.Invoke();
        ReturnToChop();
    }

    /// <summary>
    /// The elephant is at the chop station again. The ruined beds of rice and
    /// everything dropped on the counter go with it, which is the one chance
    /// the players get to wipe the mess they made this lap. What is on the
    /// geta is deliberately left alone.
    /// </summary>
    void ReturnToChop()
    {
        Stock = 0;
        MadeHere = 0;
        BedsUsed = 0;
        SpoiledBeds = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        HeldPropChanged?.Invoke(Held);
        CurrentStep = Step.Chop;
        StepChanged?.Invoke(CurrentStep);
        StationsReset?.Invoke();
    }

    void ServePlate()
    {
        int pieces = Mathf.Min(PlatedPieces, piecesPerPlate);

        PlatesServed++;
        PlatedPieces -= pieces;
        MadeHere = 0;
        BedsUsed = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        HeldPropChanged?.Invoke(Held);
        PlateServed?.Invoke(pieces);
        Shout?.Invoke("Served a plate of " + pieces);

        if (PlatesServed >= ServesToClear) { EndRound(Phase.Cleared); return; }

        // Whatever is still in hand is carried back and cut again, because the
        // chop station always starts a fresh five.
        Stock = 0;
        ReturnToChop();
    }

    void TakeStar()
    {
        Stars = Mathf.Max(0, Stars - 1);
        StarLost?.Invoke(Stars);
        if (Stars == 0) EndRound(Phase.Closed);
    }

    void EndRound(Phase phase)
    {
        if (CurrentPhase != Phase.Cooking) return;

        CurrentPhase = phase;
        Waiting = Pending.None;
        Held = Prop.None;
        Shout?.Invoke(phase == Phase.Cleared ? "Cleared" : "Closed");
        RoundEnded?.Invoke(phase);
    }
}
