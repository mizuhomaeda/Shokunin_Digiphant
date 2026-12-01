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
    List<GameObject> pieceInHand = new List<GameObject>();
    readonly List<GameObject> platedSushi = new List<GameObject>();
    readonly List<GameObject> wasted = new List<GameObject>();
    int platedSoFar;

    Transform knife;
    Vector3 knifeHome;
    Quaternion knifeRest = Quaternion.identity;
    float knifeLeft;

    Transform wasabiRoot;    // the lump being ground on the grater
    Transform grater;
    Vector3 wasabiHome;

    Transform tray;
    Transform bedsRoot;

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

        if (stations[2] != null) tray = stations[2].Find("Serving Tray");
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
    }

    // ------------------------------------------------------------ the chop

    void OnSliceCut(int index)
    {
        knifeLeft = knifeSeconds;
        if (stations[0] == null) return;

        // The slices pile up along the far edge of the board, one per cut.
        var slice = NewSlice("Tuna Slice " + index, stations[0]);
        slice.localPosition = new Vector3(0.95f, 0.1f + (index - 1) * 0.05f, 0.35f);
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
        Part(PrimitiveType.Sphere, "Dab", dab, Vector3.zero,
             new Vector3(0.14f, 0.07f, 0.14f), wasabiMaterial);
        dab.position = grater.position + Vector3.up * 0.3f;
        pieceInHand.Add(dab.gameObject);

        // Landed food is parented to the group, never to a rice bed itself,
        // because the beds are squashed spheres and would squash the food.
        Fly(dab, dab.position, bed.position + Vector3.up * 0.09f, bedsRoot);
    }

    void OnTunaPlaced(int index)
    {
        var bed = Bed(index);
        if (bed == null) return;

        var slice = NewSlice("Tuna On Rice " + index, bedsRoot);
        // Clear of the wasabi underneath it. At the same height the two
        // shapes cut through each other and the wasabi looks buried.
        slice.position = bed.position + Vector3.up * 0.16f;
        slice.rotation = bedsRoot.rotation;
        pieceInHand.Add(slice.gameObject);
        rollPieces.Add(pieceInHand);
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
             new Vector3(0.26f, 0.14f, 0.42f), riceMaterial);
        // A plain slab. The rounded version looked wrong on the rice, so the
        // shape stays rectangular until there is time to model it properly.
        Part(PrimitiveType.Cube, "Tuna", sushi, new Vector3(0f, 0.1f, 0f),
             new Vector3(0.3f, 0.05f, 0.48f), tunaMaterial);
        // The tray fills up across the round, five to a row.
        int slot = platedSoFar % 5;
        int row = (platedSoFar / 5) % 2;
                // 36cm apart, which is just wider than one piece, so the tuna of one
        // never touches the next.
        sushi.localPosition = new Vector3(-0.72f + slot * 0.36f, 0.24f, -0.18f + row * 0.34f);
        sushi.localRotation = Quaternion.Euler(0f, 4f, 0f);
        platedSushi.Add(sushi.gameObject);
        platedSoFar++;

        // The nigiri that was just plated leaves the rice beds.
        TakeOneRollPiece();
    }

    // ------------------------------------------------------------- failure

    void OnPieceLost(ShokuninGame.Step step)
    {
        var station = stations[(int)step];
        if (station == null) return;

        // Wasted food lands beside the station and stays there for the rest
        // of the round. The mess is the score nobody wants to look at.
        var lost = NewSlice("Wasted", station);
        lost.localPosition = new Vector3(Random.Range(-1.1f, 1.1f), 0.1f, -0.95f);
        lost.localRotation = Quaternion.Euler(Random.Range(-18f, 18f),
                                              Random.Range(0f, 360f), 0f);
        wasted.Add(lost.gameObject);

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
    void TakeOneRollPiece()
    {
        for (int i = rollPieces.Count - 1; i >= 0; i--)
        {
            Wipe(rollPieces[i]);
            rollPieces.RemoveAt(i);
            return;
        }
    }

    /// <summary>A fresh round. Only then does the whole counter go clean.</summary>
    void ClearEverything()
    {
        Wipe(chopSlices);
        Wipe(pieceInHand);
        for (int i = 0; i < rollPieces.Count; i++) Wipe(rollPieces[i]);
        rollPieces.Clear();
        Wipe(platedSushi);
        Wipe(wasted);
        platedSoFar = 0;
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
    Transform NewSlice(string name, Transform parent)
    {
        var slice = new GameObject(name).transform;
        slice.SetParent(parent, false);
        Part(PrimitiveType.Cube, "Slice", slice, Vector3.zero,
             new Vector3(0.3f, 0.05f, 0.48f), tunaMaterial);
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
