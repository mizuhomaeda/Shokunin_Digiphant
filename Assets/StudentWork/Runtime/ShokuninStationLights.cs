using UnityEngine;

/// <summary>
/// Team Shokunin: the spotlight over the station the elephant is working at
/// comes up, and the other two drop back.
///
/// The three spotlights are built by the kitchen stage menu, one straight down
/// over each station. On their own they only make the counter look like a
/// sushi bar. This component makes them say something as well: the station
/// being worked at is the brightest thing in the room, so three players
/// looking at a screen from across a room can tell where to look without
/// reading anything.
///
/// The change is deliberately slow. A light that snapped between two
/// brightnesses read as a bug rather than as a lamp being turned up, and the
/// elephant takes about a second to slide between stations anyway.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninStationLights : MonoBehaviour
{
    [Tooltip("How much brighter the station being worked at is.")]
    [Range(1f, 3f)] public float workingLift = 1.7f;

    [Tooltip("How far the other two stations drop back.")]
    [Range(0.2f, 1f)] public float restingDrop = 0.55f;

    [Tooltip("How long the change takes, in seconds.")]
    [Min(0.05f)] public float fadeSeconds = 0.8f;

    ShokuninGame game;
    ShokuninStationMover mover;

    readonly Light[] lamps = new Light[ShokuninGame.StepCount];
    readonly float[] built = new float[ShokuninGame.StepCount];

    void Awake()
    {
        // Forced, because a component already saved in the scene keeps the
        // numbers it was given when it was added.
        workingLift = 1.7f;
        restingDrop = 0.55f;
        fadeSeconds = 0.8f;

        game = GetComponent<ShokuninGame>();
        mover = GetComponent<ShokuninStationMover>();

        var lighting = GameObject.Find("Lighting");
        if (lighting == null)
        {
            Debug.LogWarning("Shokunin: no Lighting group in the scene, so the station "
                           + "lights will not follow the elephant. Run Build kitchen stage.");
            return;
        }

        for (int i = 0; i < lamps.Length; i++)
        {
            var lamp = lighting.transform.Find("Counter Light " + (i + 1));
            if (lamp == null) continue;

            lamps[i] = lamp.GetComponent<Light>();
            // Whatever the stage builder set is taken as full brightness, so
            // the brightness of the room is still decided in one place.
            if (lamps[i] != null) built[i] = lamps[i].intensity;
        }
    }

    void Update()
    {
        // While a plate is being celebrated the elephant is still standing at
        // the plate station, so the light stays there with it rather than
        // running ahead to wherever the rules have moved on to.
        int at = (int)game.CurrentStep;
        if (mover != null && mover.IsCelebrating) at = ShokuninGame.StepCount - 1;

        for (int i = 0; i < lamps.Length; i++)
        {
            if (lamps[i] == null) continue;

            float wanted = built[i] * (i == at ? workingLift : restingDrop);
            lamps[i].intensity = Mathf.MoveTowards(
                lamps[i].intensity, wanted,
                built[i] * (workingLift - restingDrop) / fadeSeconds * Time.deltaTime);
        }
    }
}
