using System;
using UnityEngine;

/// <summary>
/// Team Shokunin: the elephant walks itself between the three stations.
///
/// Nobody steers it. When the rules say the step has changed, the elephant
/// slides along the counter to the stop marker for that step, and waits
/// there. Going back a step looks the same, only in the other direction.
///
/// The markers are the children of "Elephant Stops" that the kitchen stage
/// menu creates, so moving the kitchen moves the stops with it.
///
/// There is one exception to walking straight off. When a plate has just been
/// served the elephant stays where it is and jumps on the spot for a couple of
/// seconds first. The paper goes up at the moment the plate is served, and
/// without the pause the elephant was already halfway back to the first
/// station before anybody had looked up at it.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninStationMover : MonoBehaviour
{
    [Tooltip("What moves. Leave empty and the elephant's own travel root is found.")]
    public Transform elephant;

    [Tooltip("How fast the elephant slides along the counter.")]
    [Min(0.5f)] public float speed = 3f;

    [Tooltip("How close counts as arrived.")]
    [Min(0.01f)] public float arriveDistance = 0.1f;

    [Tooltip("How long the elephant celebrates a served plate, in seconds.")]
    [Min(0f)] public float celebrateSeconds = 2.4f;

    [Tooltip("How high each celebration hop goes, in metres.")]
    [Min(0f)] public float hopHeight = 0.55f;

    [Tooltip("How many hops fit into the celebration.")]
    [Range(1, 6)] public int hops = 3;

    public bool IsMoving { get; private set; }

    /// <summary>True while the elephant is jumping over a served plate.</summary>
    public bool IsCelebrating => celebrateLeft > 0f;

    /// <summary>
    /// Raised when the celebration ends and the walk back actually begins.
    /// The finished sushi is cleared off the tray on this, rather than the
    /// moment the plate is served, so the plate is still sitting there to be
    /// looked at while the paper is in the air.
    /// </summary>
    public event Action WalkBackStarted;

    ShokuninGame game;
    readonly Transform[] stops = new Transform[ShokuninGame.StepCount];
    Vector3 target;

    float celebrateLeft;
    float celebrateTotal;
    float groundHeight;
    bool walkWhenDone;

    void Awake()
    {
        // Forced, because a component already saved in the scene keeps the
        // numbers it was given when it was added.
        celebrateSeconds = 2.4f;
        hopHeight = 0.55f;
        hops = 3;

        game = GetComponent<ShokuninGame>();
        game.StepChanged += GoTo;
        game.PlateServed += _ => Celebrate();

        var root = GameObject.Find("Elephant Stops");
        if (root != null)
        {
            stops[0] = root.transform.Find("Stop Chop");
            stops[1] = root.transform.Find("Stop Roll");
            stops[2] = root.transform.Find("Stop Plate");
        }

        if (elephant == null) elephant = FindElephant();
        if (elephant != null) target = elephant.position;

        // The built in walking writes the position every frame, so it would
        // drag the elephant straight back off the station it was sent to.
        var locomotion = FindFirstObjectByType<DigiPhant.DigiPhantLocomotion>();
        if (locomotion != null) locomotion.enabled = false;

        var strafe = FindFirstObjectByType<ShokuninStrafe>();
        if (strafe != null) strafe.enabled = false;
    }

    void Start()
    {
        // The round opens at the left hand station, so the elephant is put
        // there rather than walked there from wherever it was parked.
        var stop = stops[(int)game.CurrentStep];
        if (elephant != null && stop != null)
            elephant.position = new Vector3(stop.position.x, elephant.position.y, stop.position.z);
        GoTo(game.CurrentStep);
    }

    static Transform FindElephant()
    {
        var locomotion = FindFirstObjectByType<DigiPhant.DigiPhantLocomotion>();
        if (locomotion == null) return null;
        return locomotion.travelRoot != null ? locomotion.travelRoot : locomotion.transform;
    }

    /// <summary>A plate went out. Jump on the spot before walking back.</summary>
    void Celebrate()
    {
        if (elephant == null || celebrateSeconds <= 0f) return;

        celebrateTotal = celebrateSeconds;
        celebrateLeft = celebrateSeconds;
        groundHeight = elephant.position.y;

        // Whatever the rules asked for next is held until the hopping is over.
        IsMoving = false;
    }

    void GoTo(ShokuninGame.Step step)
    {
        var stop = stops[(int)step];
        if (stop == null || elephant == null) return;

        // Only the sideways position changes. The elephant keeps its own
        // height and keeps facing the camera.
        target = new Vector3(stop.position.x, elephant.position.y, stop.position.z);

        // Asked to move in the middle of a celebration, which is what happens
        // on the plate that was just served. The walk is remembered and started
        // the moment the hopping finishes.
        if (IsCelebrating) { walkWhenDone = true; return; }

        IsMoving = true;
    }

    void Update()
    {
        if (elephant == null) return;

        if (celebrateLeft > 0f) { Hop(); return; }
        if (!IsMoving) return;

        elephant.position = Vector3.MoveTowards(elephant.position, target, speed * Time.deltaTime);
        if (Vector3.Distance(elephant.position, target) <= arriveDistance) IsMoving = false;
    }

    /// <summary>
    /// Hops on the spot. The height is the top half of a sine wave repeated,
    /// which gives a real bounce: fast off the ground, slow at the top, fast
    /// back down, and a flat beat on the floor between one hop and the next.
    /// </summary>
    void Hop()
    {
        celebrateLeft -= Time.deltaTime;

        float through = 1f - Mathf.Clamp01(celebrateLeft / celebrateTotal);
        float lift = Mathf.Abs(Mathf.Sin(through * Mathf.PI * hops));

        // The last hop is the biggest, so the celebration builds rather than
        // just repeating itself three times.
        float build = 0.75f + through * 0.45f;

        var at = elephant.position;
        elephant.position = new Vector3(at.x, groundHeight + lift * hopHeight * build, at.z);

        if (celebrateLeft > 0f) return;

        // Back on the floor exactly, so a half finished hop cannot leave the
        // elephant hanging in the air.
        elephant.position = new Vector3(at.x, groundHeight, at.z);
        celebrateLeft = 0f;

        WalkBackStarted?.Invoke();

        if (!walkWhenDone) return;
        walkWhenDone = false;
        IsMoving = true;
    }
}
