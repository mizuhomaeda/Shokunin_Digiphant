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

    public bool IsMoving { get; private set; }

    ShokuninGame game;
    readonly Transform[] stops = new Transform[ShokuninGame.StepCount];
    Vector3 target;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        game.StepChanged += GoTo;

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

    void GoTo(ShokuninGame.Step step)
    {
        var stop = stops[(int)step];
        if (stop == null || elephant == null) return;

        // Only the sideways position changes. The elephant keeps its own
        // height and keeps facing the camera.
        target = new Vector3(stop.position.x, elephant.position.y, stop.position.z);
        IsMoving = true;
    }

    void Update()
    {
        if (!IsMoving || elephant == null) return;

        elephant.position = Vector3.MoveTowards(elephant.position, target, speed * Time.deltaTime);
        if (Vector3.Distance(elephant.position, target) <= arriveDistance) IsMoving = false;
    }
}
