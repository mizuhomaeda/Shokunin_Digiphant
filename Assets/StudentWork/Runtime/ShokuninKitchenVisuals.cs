using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Team Shokunin: what the counter actually shows.
///
/// The rules only count. This component is what makes the counting visible:
/// slices of tuna pile up as they are cut, the knife comes down on each cut,
/// the wasabi is ground on the grater and a dab of it travels onto a bed of
/// rice, the tuna stays on the rice it landed on, and the finished sushi
/// lines up on the wooden tray. Food that is wasted stays on the counter
/// where it fell, because there is no bin in this kitchen.
///
/// Everything here listens to the rules and never changes them.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninKitchenVisuals : MonoBehaviour
{
    [Tooltip("How long a piece of food takes to fly to where it belongs.")]
    [Min(0.05f)] public float flySeconds = 0.35f;

    [Tooltip("How long one stroke of the knife takes.")]
    [Min(0.05f)] public float knifeSeconds = 0.22f;

    [Tooltip("How far the knife lifts between strokes, in metres.")]
    [Min(0.05f)] public float knifeLift = 0.5f;

    ShokuninGame game;
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];
    readonly List<Transform> riceBeds = new List<Transform>();
    // Kept apart, because they live for different lengths of time. The cut
    // slices survive the walk to the roll station and are used up there, the
    // work on the rice beds is cleared when the elephant leaves them, the
    // finished sushi stays on the tray for the whole round, and the wasted
    // food stays on the counter until the round restarts.
    readonly List<GameObject> chopSlices = new List<GameObject>();
    // One entry per nigiri finished on the rice beds, each holding the parts
    // that make it up. They stay on the beds until the plate station uses
    // them up, one at a time.
    readonly List<List<GameObject>> rollPieces = new List<List<GameObject>>();
    // Which bed of rice each of those pieces was built on, in the same order.
    // Needed because a spoiled bed is skipped, so the pieces are not on beds
    // one to five in order and the bed cannot be worked out from the position
    // in the list.
    readonly List<int> rollBeds = new List<int>();
    List<GameObject> pieceInHand = new List<GameObject>();
    readonly List<GameObject> platedSushi = new List<GameObject>();
    // The mess of one lap: fish cut badly, beds buried in wasabi, pieces that
    // landed where they should not have. It is wiped when the elephant gets
    // back to the chop station, so the players see the whole lap's damage at
    // once and then get a clean counter to try again on.
    readonly List<GameObject> mess = new List<GameObject>();

    Transform knife;
    Vector3 knifeHome;
    Quaternion knifeRest = Quaternion.identity;
    float knifeLeft;

    Transform wasabiRoot;    // the lump being ground on the grater
    Transform bedMarker;     // the arrow over the place the next piece goes
    Transform landingGuide;  // the dashed outline of how far off is still a hit
    ShokuninDropper thrower; // read only, for the size of that window
    ShokuninMeter timing;    // read only, for a press that landed off the green
    bool missShowing;        // the freeze we have already left a mess for
    float guideWidth = -1f;  // the window the guide was last drawn at
    Transform grater;
    Vector3 wasabiHome;

    Transform tray;
    Transform bedsRoot;

    // The surfaces food is laid on, read off the kitchen when it is found.
    // The numbers are only the fallback for a kitchen that has not been built
    // by the stage menu yet.
    float boardTop = 0.12f;
    float getaTop = 0.21f;

    Material tunaMaterial, riceMaterial, wasabiMaterial;

    // A piece of food on its way somewhere.
    struct Flight
    {
        public Transform what;
        public Vector3 from, to;
        public Transform parent;
        public float left, total;
    }
    readonly List<Flight> flights = new List<Flight>();

    void Awake()
    {
        game = GetComponent<ShokuninGame>();

        // The same generated pictures the kitchen builder uses, so a slice cut
        // during a round matches the block sitting on the board.
        tunaMaterial = ShokuninFood.Make("Tuna", ShokuninFood.Tuna(), 0.52f);
        riceMaterial = ShokuninFood.Make("Rice", ShokuninFood.Rice(), 0.22f);
        wasabiMaterial = ShokuninFood.Make("Wasabi", ShokuninFood.Wasabi(), 0.16f);

        FindTheKitchen();

        game.SliceCut += OnSliceCut;
        game.WasabiPlaced += OnWasabiPlaced;
        game.TunaPlaced += OnTunaPlaced;
        game.SushiPlated += OnSushiPlated;

        // Cleared when the elephant sets off back to the first station, not
        // when the plate is served. The paper goes up on the serve, and the
        // finished plate should still be sitting there while it is in the air.
        var mover = GetComponent<ShokuninStationMover>();
        if (mover != null) mover.WalkBackStarted += ClearTheTray;
        else game.PlateServed += _ => ClearTheTray();
        game.PieceLost += OnPieceLost;
        game.BedSpoiled += OnBedSpoiled;
        game.DropFell += OnDropFell;

        // Only the counter is wiped on the way back, never the geta. The
        // finished pieces on the geta are the part plate the players are
        // coming back to finish off.
        game.StationsReset += ClearTheMess;
        game.CounterCleared += ClearEverything;
    }

    void FindTheKitchen()
    {
        var counter = GameObject.Find("Counter");
        if (counter == null) return;

        stations[0] = counter.transform.Find("Station Chop");
        stations[1] = counter.transform.Find("Station Roll");
        stations[2] = counter.transform.Find("Station Plate");

        if (stations[0] != null)
        {
            // Read off the board itself rather than written down here. Food
            // laid on the board has to start at the surface of it, and the
            // first slice used to be set at a height picked by eye, which put
            // its lower half inside the wood.
            var board = stations[0].Find("Cutting Board");
            if (board != null)
                boardTop = board.localPosition.y + board.localScale.y * 0.5f;

            knife = stations[0].Find("Knife");
            if (knife != null)
            {
                knifeHome = knife.localPosition;
                knifeRest = knife.localRotation;
            }
        }

        if (stations[1] != null)
        {
            bedsRoot = stations[1].Find("Rice Beds");
            if (bedsRoot != null) foreach (Transform bed in bedsRoot) riceBeds.Add(bed);
            grater = stations[1].Find("Grater");
            if (grater != null) BuildWasabiRoot();
        }

        if (stations[2] != null)
        {
            tray = stations[2].Find("Serving Tray");
            if (tray != null)
            {
                var top = tray.Find("Tray Board");
                if (top != null)
                    getaTop = top.localPosition.y + top.localScale.y * 0.5f;
            }
        }
    }

    /// <summary>The lump of wasabi that is rubbed over the grater.</summary>
    void BuildWasabiRoot()
    {
        // Parented to the station, not to the grater. The grater is a
        // squashed box, and a child of it would inherit that squash.
        wasabiRoot = new GameObject("Wasabi Root").transform;
        wasabiRoot.SetParent(stations[1], false);
        wasabiRoot.localPosition = grater.localPosition + new Vector3(0f, 0.38f, 0.18f);
        wasabiHome = wasabiRoot.localPosition;
        // A thin tapered root, built as three cylinders of falling width, so
        // it narrows towards the end the way a rhizome does. One capsule read
        // as a green pill; the taper is what says root.
        Part(PrimitiveType.Cylinder, "Root Top", wasabiRoot,
             new Vector3(0f, 0.11f, 0f), new Vector3(0.125f, 0.11f, 0.125f), wasabiMaterial);
        Part(PrimitiveType.Cylinder, "Root Middle", wasabiRoot,
             new Vector3(0f, -0.05f, 0f), new Vector3(0.105f, 0.09f, 0.105f), wasabiMaterial);
        Part(PrimitiveType.Cylinder, "Root Tip", wasabiRoot,
             new Vector3(0f, -0.19f, 0f), new Vector3(0.072f, 0.07f, 0.072f), wasabiMaterial);
        Part(PrimitiveType.Sphere, "Root End", wasabiRoot,
             new Vector3(0f, -0.26f, 0f), new Vector3(0.072f, 0.06f, 0.072f), wasabiMaterial);

        // Held against the sloped plate, the way a hand holds the root.
        wasabiRoot.localRotation = Quaternion.Euler(56f, 0f, 0f);
    }

    void Update()
    {
        RunFlights();
        RunKnife();
        RunGrinding();
        RunBedMarker();
        RunMissMess();
    }

    // ------------------------------------------------- a press that missed

    /// <summary>
    /// A press off the green used to cost the players a piece of fish, and
    /// the counter said so: a hacked up slice left on the board, a piece
    /// lying on its side beside the beds. The timing bar now freezes for a
    /// second and hands the same piece back instead, which is kinder, but it
    /// also means a group can miss ten times in a row and look down at a
    /// counter as clean as the one they started on. Nothing on screen
    /// remembers that anything went wrong.
    ///
    /// The mess is put back here, and only the mess. No stock is spent and
    /// nothing is counted, so the players still get as many tries as they
    /// want; what they lose is a clean counter. It is wiped with the rest of
    /// the lap's damage when the elephant walks back to the chop station.
    ///
    /// This reads the timing bar rather than the rules, because as far as the
    /// rules are concerned a frozen bar is not an event at all.
    /// </summary>
    void RunMissMess()
    {
        if (timing == null) timing = GetComponent<ShokuninMeter>();
        if (thrower == null) thrower = GetComponent<ShokuninDropper>();

        // Yellow and red both count. A piece that was nearly right is still a
        // piece that was not served, and a near miss that leaves the counter
        // spotless reads as a press that did nothing at all.
        bool missing = (timing != null && timing.ClapRetryPaused)
                    || (thrower != null && thrower.ClapRetryPaused);

        // Only the frame the freeze begins on. It lasts a second, and a piece
        // of ruined food per frame would bury the kitchen.
        if (missing && !missShowing) ShowTheMiss();
        missShowing = missing;
    }

    /// <summary>
    /// What the miss leaves behind, which is whatever that station was
    /// working on. The chop station loses the slice it was cutting, and the
    /// other two end up with a piece on the counter where it should not be.
    /// </summary>
    void ShowTheMiss()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return;

        var step = game.CurrentStep;
        var station = stations[(int)step];
        if (station == null) return;

        if (step == ShokuninGame.Step.Chop) ScatterBadCut(station);
        else OnDropFell(step, 0);
    }

    // ------------------------------------------------- which bed is in play

    /// <summary>
    /// An arrow over the bed of rice that is in play.
    ///
    /// Five identical beds of rice in a row look like five choices, and only
    /// one of them is the one the wasabi and the fish are going to. Without
    /// something pointing at it, the players have to work out the order from
    /// what happened last time, and the one who has to let the fish go has no
    /// way of knowing where to let it go.
    ///
    /// The bed is not lifted, and nothing is lit. A bed of rice that rises off
    /// the counter reads as the rice doing something rather than as the game
    /// telling you something, and a lamp over the rice blew out the whole
    /// counter: it cost the players the one thing the marker exists to help
    /// them see, which is where the food is.
    /// </summary>
    void RunBedMarker()
    {
        // Both stations where something is dropped. The geta asks the same
        // question as the beds of rice, which free place is this one going to,
        // and it needs the same answer.
        bool dropping = game.CurrentStep == ShokuninGame.Step.Roll
                     || game.CurrentStep == ShokuninGame.Step.Plate;

        bool wanted = bedsRoot != null
                   && game.CurrentPhase == ShokuninGame.Phase.Cooking
                   && dropping
                   && game.Waiting == ShokuninGame.Pending.None;

        if (!wanted)
        {
            if (bedMarker != null) bedMarker.gameObject.SetActive(false);
            if (landingGuide != null) landingGuide.gameObject.SetActive(false);
            return;
        }

        if (bedMarker == null) BuildBedMarker();
        if (bedMarker == null) return;

        Transform under;
        Vector3 where;
        float clearance;

        if (game.CurrentStep == ShokuninGame.Step.Roll)
        {
            var bed = Bed(game.BedsUsed + 1);
            if (bed == null) { bedMarker.gameObject.SetActive(false); return; }

            under = bed.parent;
            where = bed.localPosition;

            // The bed's position is its middle, so clearing the rice means
            // half its height plus a little.
            clearance = ShokuninNeta.RiceSize.y * 0.5f + 0.03f;
        }
        else
        {
            if (tray == null) { bedMarker.gameObject.SetActive(false); return; }

            under = tray;
            where = GetaSlot(game.PlatedPieces + 1);
            clearance = ShokuninNeta.RiceSize.y * 0.5f + 0.02f;
        }

        bedMarker.gameObject.SetActive(true);
        bedMarker.SetParent(under, false);

        // The window, drawn, but only on the geta. At the roll station the bed
        // of rice is itself the thing being aimed at and is about the size of
        // the window, so an outline around it would be clutter. The geta is
        // bare wood: there is nothing there to tell anybody how far off still
        // counts, which is why a drop one slot over felt like an arbitrary
        // refusal rather than a miss.
        ShowLandingGuide(game.CurrentStep == ShokuninGame.Step.Plate, under, where);

        // Bobbing, because a still arrow over a still bed of rice in a still
        // kitchen is easy to stop seeing.
        //
        // There is only about 0.19 between the food and the piece floating
        // above it, so the arrow lives in that gap rather than above the
        // floating piece, where it was competing with the thing being aimed.
        // Low enough that at the bottom of its bob the point all but touches
        // the rice.
        float bob = Mathf.Sin(Time.time * 3.4f) * 0.015f;
        bedMarker.localPosition = where
                               + new Vector3(0f, clearance + 0.015f + bob, 0f);
    }

    /// <summary>
    /// A dashed outline on the geta showing how far from the marked slot a
    /// piece can still land. Its width is read from the dropper itself, so it
    /// cannot tell the players one thing while the rules do another.
    /// </summary>
    void ShowLandingGuide(bool wanted, Transform under, Vector3 where)
    {
        if (!wanted)
        {
            if (landingGuide != null) landingGuide.gameObject.SetActive(false);
            return;
        }

        if (thrower == null) thrower = GetComponent<ShokuninDropper>();

        float half = thrower != null ? thrower.bedTolerance : 0.22f;
        float deep = ShokuninNeta.RiceSize.z * 0.62f;

        // Rebuilt rather than scaled when the window changes, which in practice
        // means once, or again if somebody drags the tolerance in the
        // Inspector while the game is running to find a value that feels right.
        if (landingGuide == null || !Mathf.Approximately(guideWidth, half))
            BuildLandingGuide(half, deep);
        if (landingGuide == null) return;

        landingGuide.gameObject.SetActive(true);
        landingGuide.SetParent(under, false);

        // Flat on the board, a hair above it so it does not fight the wood for
        // the same pixels.
        landingGuide.localPosition = new Vector3(where.x,
            where.y - ShokuninNeta.RiceSize.y * 0.5f + 0.012f, where.z);

        // Wider than it is deep, because the judgement is how far along the
        // counter the piece was let go and nothing else. A circle would promise
        // a tolerance front to back that does not exist.
        landingGuide.localScale = Vector3.one;
    }

    /// <summary>
    /// Lays the dashes out at the size asked for. The dashes are placed at
    /// their real positions rather than the whole outline being scaled,
    /// because a non uniform scale on a parent skews rotated children and the
    /// dashes would come out as leaning slivers.
    /// </summary>
    void BuildLandingGuide(float halfWidth, float halfDepth)
    {
        if (landingGuide != null) Destroy(landingGuide.gameObject);

        landingGuide = new GameObject("Landing Guide").transform;
        landingGuide.SetParent(transform, false);
        guideWidth = halfWidth;

        // The same vermilion as the arrow. White on pale wood is nearly
        // invisible, and the guide and the arrow are one thing: the arrow says
        // where, the dashes say how far off is still there.
        var chalk = ShokuninFood.Make("Landing Guide", null, 0.1f);
        chalk.color = new Color(0.84f, 0.22f, 0.16f);
        if (chalk.HasProperty("_BaseColor")) chalk.SetColor("_BaseColor", chalk.color);
        chalk.EnableKeyword("_EMISSION");
        if (chalk.HasProperty("_EmissionColor"))
            chalk.SetColor("_EmissionColor", new Color(0.42f, 0.07f, 0.04f));

        // Sixteen dashes with a gap between each, which reads as a guide drawn
        // on the board rather than as a part of it.
        const int Dashes = 16;
        for (int i = 0; i < Dashes; i++)
        {
            float around = i / (float)Dashes * Mathf.PI * 2f;
            float x = Mathf.Cos(around) * halfWidth;
            float z = Mathf.Sin(around) * halfDepth;

            var dash = Part(PrimitiveType.Cube, "Dash " + (i + 1), landingGuide,
                            new Vector3(x, 0f, z),
                            new Vector3(0.055f, 0.008f, 0.02f), chalk);

            // Turned to lie along the outline. Taken from the tangent of the
            // ellipse, so the dashes still follow the curve when the window is
            // much wider than it is deep, which it is.
            float tx = -Mathf.Sin(around) * halfWidth;
            float tz = Mathf.Cos(around) * halfDepth;
            dash.transform.localRotation =
                Quaternion.LookRotation(new Vector3(tx, 0f, tz), Vector3.up);
        }
    }

    void BuildBedMarker()
    {
        if (bedsRoot == null) return;

        bedMarker = new GameObject("Bed Marker").transform;
        bedMarker.SetParent(bedsRoot, false);

        // Vermilion, the colour this game already uses for the noren and for
        // danger. Everything else on this counter is cream, rice, pale wood and
        // amber, so red is the one colour nothing else here can be mistaken
        // for. Barely any emission: the grade in this scene blooms anything
        // brighter than white, and a marker that blooms is a smear.
        var paint = ShokuninFood.Make("Bed Marker", null, 0.25f);
        paint.color = new Color(0.84f, 0.22f, 0.16f);
        if (paint.HasProperty("_BaseColor")) paint.SetColor("_BaseColor", paint.color);
        paint.EnableKeyword("_EMISSION");
        if (paint.HasProperty("_EmissionColor"))
            paint.SetColor("_EmissionColor", new Color(0.5f, 0.09f, 0.05f));

        // An actual cone, point down. The first attempt used a cylinder, which
        // Unity has, rather than a cone, which it does not, so what hung over
        // the rice was a peg and read as one.
        var head = new GameObject("Head");
        head.transform.SetParent(bedMarker, false);
        head.transform.localPosition = Vector3.zero;
        head.transform.localScale = new Vector3(0.13f, 0.10f, 0.13f);
        head.AddComponent<MeshFilter>().sharedMesh = Cone(14);
        head.AddComponent<MeshRenderer>().sharedMaterial = paint;

        Part(PrimitiveType.Cube, "Shaft", bedMarker,
             new Vector3(0f, 0.13f, 0f), new Vector3(0.04f, 0.06f, 0.04f), paint);
    }

    /// <summary>
    /// A cone with its point at the origin and its base one unit up, so
    /// scaling it sets how tall and how wide the arrow head is and the point
    /// stays where the object is put.
    /// </summary>
    static Mesh Cone(int sides)
    {
        var mesh = new Mesh { name = "Shokunin Cone" };

        var vertices = new Vector3[sides + 2];
        vertices[0] = Vector3.zero;
        for (int i = 0; i < sides; i++)
        {
            float around = i / (float)sides * Mathf.PI * 2f;
            vertices[i + 1] = new Vector3(Mathf.Cos(around) * 0.5f, 1f,
                                          Mathf.Sin(around) * 0.5f);
        }
        vertices[sides + 1] = new Vector3(0f, 1f, 0f);

        var triangles = new int[sides * 6];
        int at = 0;
        for (int i = 0; i < sides; i++)
        {
            int a = i + 1;
            int b = (i + 1) % sides + 1;

            // Wound so the outside faces out. The other way round the cone is
            // inside out, which looks like a hole rather than like a mistake.
            triangles[at++] = 0; triangles[at++] = a; triangles[at++] = b;
            triangles[at++] = sides + 1; triangles[at++] = b; triangles[at++] = a;
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ------------------------------------------------------------ the chop

    void OnSliceCut(int index)
    {
        knifeLeft = knifeSeconds;
        if (stations[0] == null) return;

        // The slices pile up along the far edge of the board, one per cut. The
        // bottom of the first one sits exactly on the surface of the board,
        // and each one after it is one thickness higher, so the pile is flush
        // all the way up rather than a stack with daylight between the slices.
        var slice = NewSlice("Tuna Slice " + index, stations[0]);
        float lift = boardTop + (index - 1) * ShokuninNeta.Thickness
                   + ShokuninNeta.Thickness * 0.5f;
        slice.localPosition = new Vector3(0.95f, lift, 0.35f);
        slice.localRotation = Quaternion.Euler(0f, index * 7f, 0f);
        chopSlices.Add(slice.gameObject);
    }

    void RunKnife()
    {
        if (knife == null) return;

        if (knifeLeft <= 0f)
        {
            knife.localPosition = Vector3.Lerp(knife.localPosition, knifeHome, Time.deltaTime * 8f);
            knife.localRotation = Quaternion.Slerp(knife.localRotation,
                                                   knifeRest, Time.deltaTime * 8f);
            return;
        }

        knifeLeft -= Time.deltaTime;

        // Up on the first half of the stroke, down hard on the second half.
        float t = 1f - Mathf.Clamp01(knifeLeft / knifeSeconds);
        float lift = t < 0.5f ? Mathf.Sin(t * Mathf.PI) : Mathf.Sin(t * Mathf.PI);
        knife.localPosition = knifeHome + Vector3.up * (lift * knifeLift);
        // Tilted away from however the kitchen builder laid the knife down,
        // rather than from a fixed angle written in here. The knife was turned
        // round so its handle faces the elephant, and a fixed angle would have
        // snapped it back the moment it was first used.
        // Pitched so the tip rises and the heel stays near the board, which is
        // how a long blade is actually drawn through fish. The blade stands on
        // its edge now, so the old sideways tilt would have tipped it over
        // flat instead of lifting it.
        knife.localRotation = knifeRest * Quaternion.Euler(lift * 26f, 0f, 0f);
    }

    // ------------------------------------------------------------ the roll

    void RunGrinding()
    {
        if (wasabiRoot == null) return;

        bool grinding = game.CurrentPhase == ShokuninGame.Phase.Cooking
                     && game.CurrentStep == ShokuninGame.Step.Roll
                     && !game.WasabiIsOn
                     && game.ReadyToWork;

        wasabiRoot.gameObject.SetActive(grinding);
        if (!grinding) return;

        // Rubbed up and down the sloped plate, the way wasabi is really
        // ground: the root travels along the slope, so it rises as it goes
        // back and sinks as it comes forward towards the dish.
        float t = Time.time * 6f;
        float along = Mathf.Sin(t);
        wasabiRoot.localPosition = wasabiHome
                                 + new Vector3(Mathf.Sin(t * 0.6f) * 0.05f,
                                               along * 0.17f,
                                               along * 0.26f);
        wasabiRoot.localRotation = Quaternion.Euler(56f, 0f, Mathf.Sin(t) * 10f);
    }

    void OnWasabiPlaced(int index)
    {
        var bed = Bed(index);
        if (bed == null || grater == null) return;

        // A dab of the ground wasabi travels from the grater onto the rice.
        var dab = new GameObject("Wasabi " + index).transform;
        dab.SetParent(transform, false);

        // Big enough to read as a mound of wasabi on the rice. It was shrunk
        // and flattened before, to stop it pushing up through the slice that
        // goes on next, and at that size it could not be seen at all: the one
        // thing the player had just earned was invisible.
        //
        // It is hidden when the fish lands instead, in OnTunaPlaced. Wasabi
        // goes between the rice and the fish, so once the fish is on there is
        // nothing left for it to show, and trying to keep it visible under a
        // solid slice is what made it have to be tiny.
        Part(PrimitiveType.Sphere, "Dab", dab, Vector3.zero,
             new Vector3(0.13f, 0.07f, 0.13f), wasabiMaterial);
        dab.position = grater.position + Vector3.up * 0.3f;
        pieceInHand.Add(dab.gameObject);

        // Landed food is parented to the group, never to a rice bed itself,
        // because the beds are squashed spheres and would squash the food.
        //
        // Sat into the top of the rice rather than balanced on it, so it looks
        // pressed on. Half of it stands proud, which is the part that is meant
        // to be seen, and it is narrower than the rice so it never hangs over
        // the side.
        Fly(dab, dab.position, bed.position + Vector3.up * 0.075f, bedsRoot);
    }

    void OnTunaPlaced(int index)
    {
        var bed = Bed(index);
        if (bed == null) return;

        // The wasabi underneath has done its job. Everything still in
        // pieceInHand at this point is this piece's own dab, because the list
        // is handed over to rollPieces and started again at the bottom of this
        // method, so hiding all of it hides exactly the right dab.
        //
        // A bed that was ruined instead keeps its wasabi, because that heap is
        // the failure the player is meant to see, and a ruined bed never gets
        // here.
        foreach (var under in pieceInHand)
            if (under != null) under.SetActive(false);

        var slice = NewNeta("Tuna On Rice " + index, bedsRoot);
        // Clear of the wasabi underneath it. At the same height the two
        // shapes cut through each other and the wasabi looks buried.
        // Sat at the middle of the rice, not above it. The shape carries its
        // own height, and its underside follows the top of the rice from there.
        slice.position = bed.position;
        slice.rotation = bedsRoot.rotation;
        pieceInHand.Add(slice.gameObject);
        rollPieces.Add(pieceInHand);
        rollBeds.Add(index);
        pieceInHand = new List<GameObject>();

        // The slice that just landed is one off the pile cut earlier.
        TakeOneCutSlice();
    }

    // ----------------------------------------------------------- the plate

    void OnSushiPlated(int index)
    {
        if (tray == null) return;

        var sushi = new GameObject("Sushi " + index).transform;
        sushi.SetParent(tray, false);
        Part(PrimitiveType.Sphere, "Rice", sushi, Vector3.zero,
             ShokuninNeta.RiceSize, riceMaterial);
        // Draped over the rice it is sitting on, same shape as everywhere else.
        ShokuninNeta.Build("Tuna", sushi, tunaMaterial);
        // The slot is the number the rules gave, so a piece carried over from
        // the last lap takes the slot after the ones already sitting there
        // rather than starting the row again.
        sushi.localPosition = GetaSlot(index);
        sushi.localRotation = Quaternion.Euler(0f, 4f, 0f);
        platedSushi.Add(sushi.gameObject);

        // The nigiri that was just plated leaves the rice beds.
        TakeOneRollPiece();
    }

    // ------------------------------------------------------------- failure

    void OnPieceLost(ShokuninGame.Step step)
    {
        var station = stations[(int)step];

        // A bad cut leaves a hacked up slice on the board. It is the one piece
        // of feedback at this station that survives the moment it happened, so
        // the players can see how much fish they have ruined this lap without
        // reading a number.
        if (step == ShokuninGame.Step.Chop && station != null) ScatterBadCut(station);

        if (step == ShokuninGame.Step.Roll)
        {
            // A slice lost here is one off the pile, and the wasabi that was
            // already waiting for it goes with it.
            TakeOneCutSlice();
            Wipe(pieceInHand);
        }

        // A nigiri dropped at the plate station leaves the rice beds too.
        if (step == ShokuninGame.Step.Plate) TakeOneRollPiece();
    }

    /// <summary>
    /// A slice that came off the board in the wrong shape. Three chunks of
    /// different sizes at different angles, jumbled together and thrown down
    /// somewhere on or beside the board. Both the shape and the spot are
    /// random, so two bad cuts never look like the same prop placed twice.
    /// </summary>
    void ScatterBadCut(Transform station)
    {
        var ruin = new GameObject("Bad Cut").transform;
        ruin.SetParent(station, false);
        ruin.localPosition = new Vector3(Random.Range(-0.35f, 1.5f), boardTop,
                                         Random.Range(-0.6f, 0.8f));
        ruin.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        int chunks = Random.Range(2, 5);
        float stacked = 0f;

        for (int i = 0; i < chunks; i++)
        {
            // Each chunk is a piece of the slice that went wrong: the right
            // thickness, but a fraction of the length and never square on.
            var size = new Vector3(
                ShokuninNeta.Width * Random.Range(0.45f, 1.05f),
                ShokuninNeta.Thickness * Random.Range(0.8f, 1.7f),
                ShokuninNeta.Length * Random.Range(0.18f, 0.42f));

            // Piled on the board from its surface upwards, each chunk resting
            // on the one under it rather than every chunk sharing one height
            // and sinking into the wood.
            var chunk = Part(PrimitiveType.Cube, "Chunk " + i, ruin,
                             new Vector3(Random.Range(-0.1f, 0.1f),
                                         stacked + size.y * 0.5f,
                                         Random.Range(-0.12f, 0.12f)),
                             size, tunaMaterial);
            stacked += size.y * 0.85f;
            chunk.transform.localRotation = Quaternion.Euler(Random.Range(-22f, 22f),
                                                             Random.Range(0f, 360f),
                                                             Random.Range(-26f, 26f));
        }

        mess.Add(ruin.gameObject);
    }

    /// <summary>
    /// The hand slipped on the grater and this bed of rice took far too much
    /// wasabi. A heap of it sits on the rice, far bigger than a dab, so it is
    /// obvious at a glance which bed can no longer take any fish.
    /// </summary>
    void OnBedSpoiled(int bed)
    {
        var rice = Bed(bed);
        if (rice == null || bedsRoot == null) return;

        var heap = new GameObject("Too Much Wasabi " + bed).transform;
        heap.SetParent(bedsRoot, false);
        heap.position = rice.position + Vector3.up * 0.06f;

        // Several overlapping lumps rather than one dome, which is how a heap
        // of something grated actually sits.
        Part(PrimitiveType.Sphere, "Heap", heap, Vector3.zero,
             new Vector3(0.26f, 0.12f, 0.34f), wasabiMaterial);
        for (int i = 0; i < 5; i++)
        {
            Part(PrimitiveType.Sphere, "Lump " + i, heap,
                 new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(0f, 0.05f),
                             Random.Range(-0.14f, 0.14f)),
                 Vector3.one * Random.Range(0.08f, 0.16f), wasabiMaterial);
        }

        mess.Add(heap.gameObject);

        // The slice that was waiting for this bed is gone with it.
        Wipe(pieceInHand);
    }

    /// <summary>
    /// A piece that was dropped and landed where it should not have: on bare
    /// counter, or on top of one that is already finished. It is left lying
    /// exactly where it fell, tipped over, until the elephant walks back to
    /// the chop station.
    /// </summary>
    void OnDropFell(ShokuninGame.Step step, int slot)
    {
        var station = stations[(int)step];
        if (station == null) return;

        var fallen = new GameObject("Fallen Piece").transform;

        if (step == ShokuninGame.Step.Plate)
        {
            // Off the board, never on it. It used to land in the slot it was
            // aimed at, sitting proud of the row, which said plainly enough
            // that it did not count and then sat in the way of the next piece:
            // the place the players were being told to aim at already had a
            // wrecked piece standing in it.
            //
            // In front of the geta instead, on the bare counter, which is
            // where something knocked off a board actually ends up.
            fallen.SetParent(station, false);
            fallen.localPosition = new Vector3(
                Random.Range(-0.9f, 0.9f),
                ShokuninNeta.RiceSize.y * 0.5f,
                Random.Range(-1.05f, -0.68f));
        }
        else
        {
            // Off the front of the counter, short of the beds of rice.
            fallen.SetParent(station, false);
            fallen.localPosition = new Vector3(
                Random.Range(-0.6f, 0.6f),
                ShokuninNeta.Thickness * 0.5f + 0.01f,
                Random.Range(-1.05f, -0.6f));
        }

        // What was actually lost. At the geta the player dropped a finished
        // piece, so a whole nigiri lies there. At the roll station the player
        // dropped a slice of fish onto bare counter: there was no rice under
        // it yet, and showing a whole nigiri said a finished piece had been
        // wrecked when the rice it was meant for is still sitting on the
        // counter waiting.
        if (step == ShokuninGame.Step.Plate)
        {
            Part(PrimitiveType.Sphere, "Rice", fallen, Vector3.zero,
                 ShokuninNeta.RiceSize, riceMaterial);
        }

        ShokuninNeta.Build("Tuna", fallen, tunaMaterial);

        // Tipped a long way over, because a piece that has come apart is the
        // clearest way of saying this one does not count. A bare slice lands
        // flatter: a slice of fish does not stand on its edge.
        fallen.localRotation = step == ShokuninGame.Step.Plate
            ? Quaternion.Euler(Random.Range(28f, 74f), Random.Range(0f, 360f),
                               Random.Range(-40f, 40f))
            : Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0f, 360f),
                               Random.Range(-14f, 14f));

        mess.Add(fallen.gameObject);
    }

    /// <summary>Where the nth finished piece sits on the geta, counting from one.</summary>
    Vector3 GetaSlot(int index)
    {
        int slot = Mathf.Clamp(index - 1, 0, 4);
        // 36cm apart, which is just wider than one piece, so the tuna of one
        // never touches the next. The height is the top of the geta plus half
        // the rice, so the rice rests on the wood instead of half inside it.
        return new Vector3(-0.72f + slot * 0.36f,
                           getaTop + ShokuninNeta.RiceSize.y * 0.5f,
                           -0.18f);
    }

    /// <summary>
    /// Everything that went wrong this lap goes away, and only that. The
    /// finished pieces on the geta are untouched, because a part plate is
    /// exactly what the elephant has come back to finish.
    /// </summary>
    void ClearTheMess()
    {
        Wipe(mess);
        Wipe(chopSlices);
        Wipe(pieceInHand);
        for (int i = 0; i < rollPieces.Count; i++) Wipe(rollPieces[i]);
        rollPieces.Clear();
        rollBeds.Clear();
        LayOutFreshRice();
    }

    /// <summary>
    /// The tray goes out to the guests, so it comes back empty. Without this
    /// the finished pieces stayed on the geta and the next plate was built on
    /// top of the last one, until the tray was buried.
    ///
    /// This runs as the elephant turns to walk back, which is late enough that
    /// the plate is still there to be seen under the paper and early enough
    /// that the tray is clear long before the elephant could reach it again.
    /// </summary>
    void ClearTheTray()
    {
        Wipe(platedSushi);
    }

    /// <summary>One slice comes off the pile that was cut at the chop station.</summary>
    void TakeOneCutSlice()
    {
        for (int i = chopSlices.Count - 1; i >= 0; i--)
        {
            if (chopSlices[i] == null) { chopSlices.RemoveAt(i); continue; }
            Destroy(chopSlices[i]);
            chopSlices.RemoveAt(i);
            return;
        }
    }

    /// <summary>The newest finished nigiri comes off the rice beds.</summary>
    /// <summary>
    /// The elephant has carried one of the finished pieces to the geta, so it
    /// leaves the roll station.
    ///
    /// The whole piece goes, rice and all, and it goes from the left hand end.
    /// It used to take the last one made and wipe only the fish, which left
    /// the bed of rice sitting there: it looked as though the elephant were
    /// peeling the fish off and leaving the rice behind, and the row emptied
    /// from the wrong end. Taking the leftmost whole piece reads as carrying
    /// pieces away one at a time, which is what is happening.
    ///
    /// The beds come back all five together when the elephant returns to the
    /// chop station, which is where fresh rice would be laid out.
    /// </summary>
    void TakeOneRollPiece()
    {
        if (rollPieces.Count == 0) return;

        Wipe(rollPieces[0]);
        rollPieces.RemoveAt(0);

        if (rollBeds.Count > 0)
        {
            var bed = Bed(rollBeds[0]);
            if (bed != null) bed.gameObject.SetActive(false);
            rollBeds.RemoveAt(0);
        }
    }

    /// <summary>
    /// Fresh rice. The beds are part of the kitchen rather than something this
    /// file makes, so they are switched back on rather than built again.
    /// </summary>
    void LayOutFreshRice()
    {
        for (int i = 0; i < riceBeds.Count; i++)
            if (riceBeds[i] != null) riceBeds[i].gameObject.SetActive(true);
    }

    /// <summary>A fresh round. Only then does the whole counter go clean.</summary>
    void ClearEverything()
    {
        Wipe(chopSlices);
        Wipe(pieceInHand);
        for (int i = 0; i < rollPieces.Count; i++) Wipe(rollPieces[i]);
        rollPieces.Clear();
        rollBeds.Clear();
        LayOutFreshRice();
        Wipe(platedSushi);
        Wipe(mess);
        flights.Clear();
    }

    void Wipe(List<GameObject> list)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) Destroy(list[i]);
        list.Clear();
    }

    // ------------------------------------------------------------- helpers

    Transform Bed(int index)
    {
        if (riceBeds.Count == 0) return null;
        return riceBeds[Mathf.Clamp(index - 1, 0, riceBeds.Count - 1)];
    }

    /// <summary>
    /// A slice as it comes off the board: flat, straight edged, stacked.
    /// </summary>
    /// <summary>
    /// A slice lying on rice. The shape is the one in ShokuninNeta, which the
    /// nigiri lab and the floating piece use as well, so all three match.
    /// </summary>
    Transform NewNeta(string name, Transform parent)
    {
        var neta = new GameObject(name).transform;
        neta.SetParent(parent, false);
        ShokuninNeta.Build("Neta", neta, tunaMaterial);
        return neta;
    }

    Transform NewSlice(string name, Transform parent)
    {
        var slice = new GameObject(name).transform;
        slice.SetParent(parent, false);
        // Same width and length as the slice ends up with on the rice, so a
        // slice does not change size when it is picked up off the board.
        Part(PrimitiveType.Cube, "Slice", slice, Vector3.zero,
             new Vector3(ShokuninNeta.Width, ShokuninNeta.Thickness, ShokuninNeta.Length),
             tunaMaterial);
        return slice;
    }

    void Fly(Transform what, Vector3 from, Vector3 to, Transform parent)
    {
        flights.Add(new Flight
        {
            what = what, from = from, to = to, parent = parent,
            left = flySeconds, total = flySeconds
        });
    }

    void RunFlights()
    {
        for (int i = flights.Count - 1; i >= 0; i--)
        {
            var f = flights[i];
            if (f.what == null) { flights.RemoveAt(i); continue; }

            f.left -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(f.left / f.total);

            // A low arc, so the dab clearly leaves the grater and lands.
            var p = Vector3.Lerp(f.from, f.to, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 0.35f;
            f.what.position = p;

            if (f.left > 0f) { flights[i] = f; continue; }

            f.what.position = f.to;
            if (f.parent != null) f.what.SetParent(f.parent, true);
            flights.RemoveAt(i);
        }
    }

    /// <summary>Returns the new piece, so a caller can tilt or turn it.</summary>
    static GameObject Part(PrimitiveType type, string name, Transform parent,
                           Vector3 localPosition, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Destroy(part.GetComponent<Collider>());
        return part;
    }

    /// <summary>
    /// A plain coloured material, for anything that does not carry one of the
    /// generated food pictures.
    /// </summary>
    static Material Flat(Color colour)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        return new Material(shader) { color = colour };
    }
}
