using UnityEngine;

/// <summary>
/// Team Shokunin: the camera moves with the work.
///
/// The chop station is watched from the wide shot, because the whole kitchen
/// matters there, the mice included. The other two stations are about one
/// small piece of food landing in one small spot, and from the wide shot you
/// cannot see whether it landed well. So the camera pushes in on the station
/// the elephant is standing at, and pulls back out when the work moves on.
///
/// The wide shot is whatever the camera was set to in the scene, so the
/// framing made with the kitchen menu is still the one the round opens on.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninCameraRig : MonoBehaviour
{
    [Tooltip("How far the close shot moves towards the counter, in metres.")]
    [Min(0f)] public float pushIn = 1.4f;

    [Tooltip("How far the close shot rises, in metres.")]
    public float riseWhenClose = 0.3f;

    [Tooltip("The angle of view of the close shot. Smaller is tighter.")]
    [Range(15f, 70f)] public float closeFieldOfView = 48f;

    [Tooltip("How long the camera takes to move between the two shots.")]
    [Min(0.05f)] public float travelSeconds = 0.6f;

    [Tooltip("Push in at these stations. Both are off: every station is framed "
           + "like the first one.")]
    public bool zoomOnRoll = false;
    public bool zoomOnPlate = false;

    [Tooltip("Always slide sideways so the station in use is in the middle.")]
    public bool followSideways = true;

    ShokuninGame game;
    Camera view;
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];

    ShokuninStationMover mover;

    /// <summary>
    /// The station the camera is looking at, which is not always the station
    /// the rules are on.
    ///
    /// Serving a plate sends the rules straight back to the first station, and
    /// the camera used to slide back with them while the elephant was still
    /// standing at the third one celebrating. The camera arrived home before
    /// the elephant had even started jumping, so nobody saw the jump. It now
    /// stays where it is until the elephant actually sets off, and the two
    /// travel together.
    /// </summary>
    int shownStep;

    Vector3 widePosition;
    Quaternion wideRotation;
    float wideFieldOfView;

    void Awake()
    {
        // All three stations are framed the same way for now. The close shots
        // at the second and third stations were tight enough that the counter
        // around them stopped reading, and a shot that changes size between
        // steps makes the three steps look like three different places.
        //
        // Forced here rather than changed above, because a component already
        // saved in the scene keeps whatever it was given when it was added.
        zoomOnRoll = false;
        zoomOnPlate = false;

        game = GetComponent<ShokuninGame>();
        mover = GetComponent<ShokuninStationMover>();
        view = Camera.main;

        var counter = GameObject.Find("Counter");
        if (counter != null)
        {
            stations[0] = counter.transform.Find("Station Chop");
            stations[1] = counter.transform.Find("Station Roll");
            stations[2] = counter.transform.Find("Station Plate");
        }

        if (view == null) return;

        // Whatever the scene was framed to is the wide shot from now on.
        widePosition = view.transform.position;
        wideRotation = view.transform.rotation;
        wideFieldOfView = view.fieldOfView;
    }

    void OnDisable()
    {
        // Put the camera back where the scene had it. Without this the shifted
        // close up is what gets saved when play stops, and the kitchen menu
        // then works out the framing from a camera that is already off to one
        // side, which is how the straight on view gets lost.
        if (view == null) return;
        view.transform.position = widePosition;
        view.transform.rotation = wideRotation;
        view.fieldOfView = wideFieldOfView;
    }

    void LateUpdate()
    {
        if (view == null) return;

        // The camera never turns. It only slides along the counter and moves
        // straight in and out, because this is a game about lining things up
        // left and right, and a turned camera makes left and right lie.
        var right = wideRotation * Vector3.right;
        var forward = wideRotation * Vector3.forward;

        var wantPosition = widePosition;
        float wantFieldOfView = wideFieldOfView;

        // Held on the station the elephant is actually standing at.
        if (mover == null || !mover.IsCelebrating) shownStep = (int)game.CurrentStep;

        var station = stations[shownStep];
        if (station != null && followSideways)
        {
            float sideways = Vector3.Dot(station.position - CounterCentre(), right);
            wantPosition += right * sideways;
        }

        if (ShouldPushIn())
        {
            wantPosition += forward * pushIn + Vector3.up * riseWhenClose;
            wantFieldOfView = closeFieldOfView;
        }

        float step = Time.deltaTime / travelSeconds;
        view.transform.position = Vector3.Lerp(view.transform.position, wantPosition, step);
        view.transform.rotation = wideRotation;
        view.fieldOfView = Mathf.Lerp(view.fieldOfView, wantFieldOfView, step);
    }

    /// <summary>The middle of the counter, which the wide shot is framed on.</summary>
    Vector3 CounterCentre()
    {
        var middle = stations[1];
        return middle != null ? middle.position : transform.position;
    }

    bool ShouldPushIn()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return false;
        if (game.OnChair) return false;
        switch ((ShokuninGame.Step)shownStep)
        {
            case ShokuninGame.Step.Roll: return zoomOnRoll;
            case ShokuninGame.Step.Plate: return zoomOnPlate;
            default: return false;
        }
    }
}
