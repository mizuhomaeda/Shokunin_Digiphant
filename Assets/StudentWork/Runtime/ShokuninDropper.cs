using DigiPhant;
using UnityEngine;

/// <summary>
/// Team Shokunin: the food that floats above the counter and drops.
///
/// At the drop stations, a piece of food hangs in the air and slides left
/// and right, and P1 drops it by clapping.
///
/// Landing it means letting it go over the place it is going to: the bed of
/// rice at the roll station, the free slot on the geta at the plate station.
/// Both of those move along as the row fills up.
///
/// Both used to be judged against the middle of the station while the food
/// appeared wherever the next free place happened to be, so the players were
/// aiming at one thing and hitting another, with nothing on screen admitting
/// it. The red arrow in ShokuninKitchenVisuals marks the place.
///
/// The piece is built from primitives here so that nothing has to be set up
/// by hand. Replacing it with real artwork later means changing BuildPiece
/// and nothing else.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninDropper : MonoBehaviour
{
    /// <summary>
    /// How many pieces fit along the geta. A layout number, not a rule, so it
    /// lives here and in ShokuninKitchenVisuals.GetaSlot rather than in the
    /// rules file. The two have to agree.
    /// </summary>
    const int GetaSlots = 5;

    [Tooltip("How far to each side the piece swings, in metres.")]
    [Min(0.2f)] public float swing = 0.95f;

    [Tooltip("The sweep at the tray, which reaches past both ends of it.")]
    [Min(0.2f)] public float plateSwing = 1.7f;

    [Tooltip("How high the finished sushi floats above the tray.")]
    [Min(0f)] public float plateHeight = 0.6f;

    [Tooltip("How many full swings it makes in a second.")]
    [Min(0.05f)] public float speed = 0.45f;

    [Tooltip("How high above the station the piece floats.")]
    [Min(0f)] public float height = 0.02f;

    [Tooltip("How big the piece is drawn while it floats, so it reads from the wide shot.")]
    [Range(0.5f, 4f)] public float floatingScale = 1.2f;

    [Tooltip("How close to the middle still counts as a hit, in metres.")]
    [Min(0.05f)] public float tolerance = 0.5f;

    [Tooltip("How close to the bed of rice the fish has to be let go, at the "
           + "roll station. Wider than a bed, so it is forgiving.")]
    [Min(0.05f)] public float bedTolerance = 0.22f;

    [Tooltip("Dead centre over the bed, at the roll station.")]
    [Min(0.02f)] public float bedPerfect = 0.1f;

    [Tooltip("How close to the middle counts as perfect, in metres.")]
    [Min(0.02f)] public float perfectTolerance = 0.2f;

    [Tooltip("How long the piece takes to fall, in seconds.")]
    [Min(0.05f)] public float fallSeconds = 0.25f;

    ShokuninGame game;
    DigiPhantController tracking;
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];
    Transform piece;
    Material tunaMaterial, riceMaterial;
    float phase;
    float falling;       // seconds left of the fall, 0 when not falling
    float fallFrom;
    bool fallWasGood;
    float clapRetryUntil;
    float clapSuccessUntil;
    bool clapWasNear;

    public float ActiveSwing
    {
        get
        {
            float baseSwing = game.CurrentStep == ShokuninGame.Step.Plate ? plateSwing : swing;
            float target = Mathf.Abs(TargetOffset());
            // Leave space for the entire green zone, including the outermost beds.
            return Mathf.Max(baseSwing, Mathf.Max(target + bedTolerance, target / (1f - ShokuninMeter.MinimumGreenWidth)));
        }
    }
    public float ClapHitTolerance => Mathf.Max(bedTolerance, ActiveSwing * ShokuninMeter.MinimumGreenWidth);
    public float ClapNearTolerance => ClapHitTolerance + 0.14f;
    public bool ClapRetryPaused => Time.time < clapRetryUntil;
    public bool ClapNearMiss => ClapRetryPaused && clapWasNear;
    public bool ClapSucceeded => Time.time < clapSuccessUntil;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        tracking = FindAnyObjectByType<DigiPhantController>();

        var counter = GameObject.Find("Counter");
        if (counter != null)
        {
            stations[0] = counter.transform.Find("Station Chop");
            stations[1] = counter.transform.Find("Station Roll");
            stations[2] = counter.transform.Find("Station Plate");
        }

        if (stations[1] == null)
            Debug.LogWarning("Shokunin: the dropper cannot find the stations, so "
                           + "the floating food has nowhere to hang. Build the "
                           + "kitchen stage first.");

        // The same generated pictures the counter uses, so the piece in the
        // air is the same fish as the piece it was cut from.
        tunaMaterial = ShokuninFood.Make("Tuna", ShokuninFood.Tuna(), 0.52f);
        riceMaterial = ShokuninFood.Make("Rice", ShokuninFood.Rice(), 0.22f);
        // Forced here, not left to the value in the field. A component that is
        // already saved in the scene keeps the number it was given when it was
        // added, so changing the default in this file does nothing to it.
        // Forced because a component already saved in the scene keeps the
        // number it was given when it was added.
        height = 0.4f;
        // Wide enough to carry the fish past the last bed of the five. It was
        // 0.95, and the bed at the far end sits at 1.0, so that bed could not
        // be reached at all once the aim had to be over the bed itself.
        swing = 1.2f;
        floatingScale = 1.2f;
        plateHeight = 0.6f;
        plateSwing = 1.7f;
        tolerance = 0.3f;
        perfectTolerance = 0.12f;
        bedTolerance = 0.22f;
        bedPerfect = 0.1f;

        BuildPiece();
    }

    void OnEnable()
    {
        if (tracking != null) tracking.ClapDetected += PressClap;
    }

    void OnDisable()
    {
        if (tracking != null) tracking.ClapDetected -= PressClap;
        clapRetryUntil = clapSuccessUntil = 0f;
    }

    void Update()
    {
        if (piece == null) return;

        if (falling > 0f) { Fall(); return; }

        bool live = game.DropIsLive;
        piece.gameObject.SetActive(live);
        if (!live)
        {
            clapRetryUntil = clapSuccessUntil = 0f;
            return;
        }

        var station = stations[(int)game.CurrentStep];
        if (station == null) return;

        // Hung under the station itself and placed in the station's own
        // directions. Working in world coordinates meant one wrong axis could
        // park the food somewhere off screen with nothing to show for it.
        if (piece.parent != station) piece.SetParent(station, false);

        piece.GetChild(1).gameObject.SetActive(game.CurrentStep == ShokuninGame.Step.Plate);
        piece.localScale = Vector3.one * floatingScale;

        // A straight sweep at a steady speed. A sine wave slows down at each
        // end and reads as a swing rather than a slide across the rice.
        bool atTray = game.CurrentStep == ShokuninGame.Step.Plate;
        float reach = ActiveSwing;
        float up = atTray ? plateHeight : height;

        if (!ClapRetryPaused) phase += speed * Time.deltaTime * 4f * reach;
        float offset = Mathf.PingPong(phase, reach * 2f) - reach;

        piece.localPosition = new Vector3(offset, up, 0f);
        piece.localRotation = Quaternion.identity;

        if (!announced)
        {
            announced = true;
            Debug.Log("Shokunin: the floating food is live at " + piece.position
                    + " under " + station.name + ".");
        }
    }

    bool announced;

    public void PressClap()
    {
        if (!game.DropIsLive || piece == null || !piece.gameObject.activeSelf || falling > 0f || ClapRetryPaused) return;

        float offset = Mathf.Abs(OffsetFromCentre() - TargetOffset());
        float hitTolerance = ClapHitTolerance;
        if (offset <= hitTolerance)
        {
            Press(hitTolerance);
            clapSuccessUntil = Time.time + 0.75f;
        }
        else
        {
            // Counted the same way as an off-green press on the meter: the
            // food is ruined and scatters, and the players get the piece back.
            game.WasteOnRetry();
            clapSuccessUntil = 0f;
            clapWasNear = offset <= ClapNearTolerance;
            clapRetryUntil = Time.time + 1f;
        }
    }

    /// <summary>P1 clapped, so the piece lets go and falls.</summary>
    public void Press() => Press(bedTolerance);

    void Press(float hitTolerance)
    {
        if (!game.DropIsLive || piece == null || falling > 0f) return;

        // Both drop stations aim at the next piece's landing spot.
        float off = Mathf.Abs(OffsetFromCentre() - TargetOffset());
        fallWasGood = off <= hitTolerance;
        bool perfect = off <= bedPerfect;

        falling = fallSeconds;
        fallFrom = piece.localPosition.y;

        // A drop that landed where it should not have is its own kind of
        // mistake, not a mistimed press: the piece is left lying where it fell
        // until the elephant walks back to the chop station, which is what
        // DropMissed reports and Miss does not.
        if (fallWasGood) game.Hit(perfect);
        else game.DropMissed();
    }

    /// <summary>
    /// Where along the station a good drop has to be let go, in metres from
    /// the station's middle.
    ///
    /// At the roll station this is the bed of rice that is in play, read off
    /// the bed itself rather than worked out from a number here, so it stays
    /// right if the kitchen builder ever moves the beds. Everywhere else it is
    /// the middle.
    /// </summary>
    public float TargetOffset()
    {
        if (game.CurrentStep == ShokuninGame.Step.Roll)
        {
            var station = stations[(int)ShokuninGame.Step.Roll];
            var beds = station != null ? station.Find("Rice Beds") : null;
            if (beds == null || beds.childCount == 0) return 0f;

            int index = Mathf.Clamp(game.BedsUsed, 0, beds.childCount - 1);
            return beds.localPosition.x + beds.GetChild(index).localPosition.x;
        }

        if (game.CurrentStep == ShokuninGame.Step.Plate)
        {
            // The free space on the geta, which moves one slot along with
            // every piece that lands. The geta had the same fault as the beds
            // of rice: the piece appeared in the next free slot wherever it
            // was let go, so the only place it could be let go was the middle
            // and that was never where the slot was.
            var station = stations[(int)ShokuninGame.Step.Plate];
            var tray = station != null ? station.Find("Serving Tray") : null;
            if (tray == null) return 0f;

            int slot = Mathf.Clamp(game.PlatedPieces, 0, GetaSlots - 1);
            return tray.localPosition.x + GetaSlotOffset(slot);
        }

        return 0f;
    }

    /// <summary>
    /// Where one slot of the geta sits along the board, in the tray's own
    /// sideways direction. The same numbers ShokuninKitchenVisuals lays the
    /// finished sushi out with, so what is aimed at is where the piece lands.
    /// </summary>
    public static float GetaSlotOffset(int slot)
    {
        return -0.72f + Mathf.Clamp(slot, 0, GetaSlots - 1) * 0.36f;
    }

    /// <summary>How far the piece is from the middle of the station, in metres.</summary>
    public float OffsetFromCentre()
    {
        if (piece == null) return 0f;
        return piece.localPosition.x;
    }

    void Fall()
    {
        falling -= Time.deltaTime;
        float done = 1f - Mathf.Clamp01(falling / fallSeconds);
        var p = piece.localPosition;
        p.y = Mathf.Lerp(fallFrom, 0.1f, done);
        piece.localPosition = p;

        if (falling > 0f) return;

        falling = 0f;
        phase = 0f;
        piece.localScale = Vector3.one * floatingScale;
    }

    Vector3 StationCentre()
    {
        var station = stations[(int)game.CurrentStep];
        return station != null ? station.position : transform.position;
    }

    /// <summary>Sideways along the counter, taken from the station itself.</summary>
    Vector3 StationRight()
    {
        var station = stations[(int)game.CurrentStep];
        return station != null ? station.right : Vector3.right;
    }

    void BuildPiece()
    {
        piece = new GameObject("Floating Piece").transform;
        piece.SetParent(transform, false);

        // A slice of tuna, and under it the pressed rice it sits on. The rice
        // is only shown at the plate station, where a whole nigiri is dropped.
        // The same curved slice the counter uses. It is curved even at the
        // roll station, where there is no rice under it yet, because it is the
        // same piece of fish either way and two different shapes for one slice
        // read as two different things.
        ShokuninNeta.Build("Tuna", piece, tunaMaterial);
        Part(PrimitiveType.Sphere, "Rice", piece, Vector3.zero,
             ShokuninNeta.RiceSize, riceMaterial);

        piece.gameObject.SetActive(false);
    }

    static void Part(PrimitiveType type, string name, Transform parent,
                     Vector3 localPosition, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Destroy(part.GetComponent<Collider>());
    }

    static Material FlatMaterial(Color colour)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        return new Material(shader) { color = colour };
    }
}
