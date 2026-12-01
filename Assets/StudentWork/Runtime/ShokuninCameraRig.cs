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

    [Tooltip("Push in at these stations. The chop station stays wide.")]
    public bool zoomOnRoll = true;
    public bool zoomOnPlate = true;

    [Tooltip("Always slide sideways so the station in use is in the middle.")]
    public bool followSideways = true;

    ShokuninGame game;
    Camera view;
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];

    Vector3 widePosition;
    Quaternion wideRotation;
    float wideFieldOfView;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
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

        var station = stations[(int)game.CurrentStep];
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
        switch (game.CurrentStep)
        {
            case ShokuninGame.Step.Roll: return zoomOnRoll;
            case ShokuninGame.Step.Plate: return zoomOnPlate;
            default: return false;
        }
    }
}
