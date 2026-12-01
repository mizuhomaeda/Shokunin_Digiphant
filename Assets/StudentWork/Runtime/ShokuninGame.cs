using System;
using UnityEngine;

/// <summary>
/// Team Shokunin: the rules of the round, and nothing else.
///
/// The elephant works its way along three stations, chop, roll and plate.
/// At the chop station it builds a stock of five pieces of tuna. It carries
/// that stock to the next station and works through it piece by piece. Every
/// hit on the meter moves one piece forward, every miss throws one away.
/// When the stock runs out, whatever survived is carried to the next station,
/// and if nothing survived the elephant walks all the way back to the chop
/// station and starts the plate again.
///
/// Missing never costs a star. It only costs time, and time is what ends the
/// round. Mice are the only thing that takes a star, and a mouse that gets to
/// the food wipes out the whole plate in progress.
///
/// This component holds the state and the rules. It reads no input and draws
/// nothing. The meter, the mice, the props and the display are separate
/// components that call the methods below and listen to the events.
/// </summary>
[DisallowMultipleComponent]
public class ShokuninGame : MonoBehaviour
{
    public enum Step { Chop = 0, Roll = 1, Plate = 2 }
    public enum Phase { Cooking, Cleared, Closed }

    /// <summary>
    /// What the station is waiting to do next. Moving the elephant is its own
    /// visible change, so it waits here instead of happening inside the hit
    /// that finished the work.
    /// </summary>
    public enum Pending { None, CarryOn, Serve, Back }

    /// <summary>What P3 is holding up. The picture P3 shows decides this.</summary>
    public enum Prop { None, Knife, Wasabi, Tuna, Tray, Chair }

    public const int StepCount = 3;

    [Header("Plate")]
    [Tooltip("How many pieces the chop station makes before the elephant moves on.")]
    [Range(1, 10)] public int piecesPerPlate = 5;

    [Header("Round")]
    [Tooltip("How many plates have to be served to clear the game.")]
    [Min(1)] public int platesToClear = 3;

    [Tooltip("How long the whole round lasts, in seconds.")]
    [Min(10f)] public float roundSeconds = 180f;

    [Header("Testing")]
    [Tooltip("While this is on the round never ends, so the whole flow can be "
           + "walked through. Turn it off before the real build.")]
    public bool neverEnd = true;

    [Header("Stars")]
    [Range(1, 5)] public int startingStars = 5;

    [Header("Chair")]
    [Tooltip("How long the elephant stays up on the chair, in seconds.")]
    [Min(0.5f)] public float chairSeconds = 4f;

    // ---- state -------------------------------------------------------

    public Phase CurrentPhase { get; private set; } = Phase.Cooking;
    public Step CurrentStep { get; private set; } = Step.Chop;
    public int Stars { get; private set; }
    public int PlatesServed { get; private set; }
    public float TimeLeft { get; private set; }
    public bool OnChair { get; private set; }

    /// <summary>What P3 is holding up right now.</summary>
    public Prop Held { get; private set; } = Prop.None;

    /// <summary>Set when the work at this station is done and the elephant is about to move.</summary>
    public Pending Waiting { get; private set; } = Pending.None;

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
    /// Putting the tuna on the rice and the sushi on the tray is done by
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

    public int WastedFish { get; private set; }
    public int ContaminatedSushi { get; private set; }
    public int PlatesLostToMice { get; private set; }

    // ---- events ------------------------------------------------------

    public event Action<Step> StepChanged;
    public event Action SentBackToStart;
    public event Action<Step, bool> PieceFinished;   // step, was it perfect
    public event Action<Step> PieceLost;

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

    float chairLeft;

    // ---- the round ---------------------------------------------------

    void OnEnable() => StartRound();

    public void StartRound()
    {
        Stars = startingStars;
        PlatesServed = 0;
        WastedFish = 0;
        ContaminatedSushi = 0;
        PlatesLostToMice = 0;
        TimeLeft = roundSeconds;
        CurrentPhase = Phase.Cooking;
        OnChair = false;
        chairLeft = 0f;
        Stock = 0;
        MadeHere = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        Waiting = Pending.None;
        CurrentStep = Step.Chop;
        CounterCleared?.Invoke();
        StepChanged?.Invoke(CurrentStep);
        Shout?.Invoke("Start");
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

        TimeLeft -= Time.deltaTime;
        if (TimeLeft <= 0f)
        {
            TimeLeft = neverEnd ? roundSeconds : 0f;
            if (!neverEnd) EndRound(Phase.Closed);
        }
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

    /// <summary>The meter was hit inside the target zone.</summary>
    public void Hit(bool perfect = false)
    {
        if (!ReadyToWork) return;

        if (CurrentStep == Step.Roll && !WasabiIsOn)
        {
            // The wasabi goes on first, and no slice is used up for it.
            WasabiIsOn = true;
            PieceFinished?.Invoke(CurrentStep, perfect);
            WasabiPlaced?.Invoke(MadeHere + 1);
            Shout?.Invoke("Wasabi on");
            return;
        }

        if (!AtFirstStation)
        {
            if (Stock <= 0) return;
            Stock--;
        }

        WasabiIsOn = false;
        MadeHere++;
        PieceFinished?.Invoke(CurrentStep, perfect);

        switch (CurrentStep)
        {
            case Step.Chop: SliceCut?.Invoke(MadeHere); break;
            case Step.Roll: TunaPlaced?.Invoke(MadeHere); break;
            default: SushiPlated?.Invoke(MadeHere); break;
        }

        CheckStation();
    }

    /// <summary>
    /// The meter was hit outside the target zone. At the chop station the fish
    /// is simply wasted and the elephant cuts another one, which costs time.
    /// Further down the line the piece in hand is gone for good.
    /// </summary>
    public void Miss()
    {
        if (!ReadyToWork) return;

        if (AtFirstStation)
        {
            WastedFish++;
            PieceLost?.Invoke(CurrentStep);
            Shout?.Invoke("Wasted");
            return;
        }

        if (Stock <= 0) return;
        Stock--;
        WasabiIsOn = false;

        if (CurrentStep == Step.Plate) ContaminatedSushi++;
        else WastedFish++;

        PieceLost?.Invoke(CurrentStep);
        Shout?.Invoke(CurrentStep == Step.Plate ? "Plate broke" : "Wasted");
        CheckStation();
    }

    /// <summary>
    /// A mouse got through to the food. The whole plate in progress is gone,
    /// the elephant goes back to the chop station, and a star comes off.
    /// </summary>
    public void MouseReachedFood()
    {
        if (!CanWork) return;

        // For now a mouse only costs a star. It used to wipe out the plate in
        // progress as well, which made a round almost impossible to walk
        // through from end to end.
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
    /// chop station it leaves once the stock is full. Everywhere else it
    /// works until the stock in hand runs out.
    /// </summary>
    void CheckStation()
    {
        if (AtFirstStation)
        {
            if (MadeHere < piecesPerPlate) return;
            Waiting = Pending.CarryOn;
            Shout?.Invoke("Five ready, moving on");
            return;
        }

        if (Stock > 0) return;

        if (MadeHere <= 0)
        {
            Waiting = Pending.Back;
            Shout?.Invoke("Nothing left, going back");
            return;
        }

        Waiting = CurrentStep == Step.Plate ? Pending.Serve : Pending.CarryOn;
        Shout?.Invoke(CurrentStep == Step.Plate ? "Ready to serve" : "Moving on");
    }

    /// <summary>
    /// Does the move the station is waiting for. It is a step of its own,
    /// because the elephant sliding along the counter is its own change on
    /// screen.
    /// </summary>
    public void Advance()
    {
        var waiting = Waiting;
        Waiting = Pending.None;

        switch (waiting)
        {
            case Pending.CarryOn: CarryOn(); break;
            case Pending.Serve: ServePlate(); break;
            case Pending.Back: BackToStart(); break;
        }
    }

    void CarryOn()
    {
        Stock = MadeHere;
        MadeHere = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        HeldPropChanged?.Invoke(Held);
        CurrentStep += 1;
        StepChanged?.Invoke(CurrentStep);
        Shout?.Invoke("On to " + CurrentStep + " with " + Stock);
    }

    void BackToStart()
    {
        Stock = 0;
        MadeHere = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        HeldPropChanged?.Invoke(Held);
        CurrentStep = Step.Chop;
        StepChanged?.Invoke(CurrentStep);
        SentBackToStart?.Invoke();
    }

    void ServePlate()
    {
        int pieces = MadeHere;
        PlatesServed++;
        Stock = 0;
        MadeHere = 0;
        WasabiIsOn = false;
        Held = Prop.None;
        HeldPropChanged?.Invoke(Held);
        PlateServed?.Invoke(pieces);
        Shout?.Invoke("Served a plate of " + pieces);

        if (PlatesServed >= platesToClear && !neverEnd) { EndRound(Phase.Cleared); return; }

        CurrentStep = Step.Chop;
        StepChanged?.Invoke(CurrentStep);
    }

    void TakeStar()
    {
        Stars = Mathf.Max(0, Stars - 1);
        StarLost?.Invoke(Stars);
        if (Stars == 0 && !neverEnd) EndRound(Phase.Closed);
    }

    void EndRound(Phase phase)
    {
        CurrentPhase = phase;
        Shout?.Invoke(phase == Phase.Cleared ? "Cleared" : "Closed");
        RoundEnded?.Invoke(phase);
    }
}
