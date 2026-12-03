using DigiPhant;
using UnityEngine;

/// <summary>
/// Team Shokunin: the timing meter P1 plays.
///
/// A marker runs back and forth along a bar in three bands. Pressing on the
/// green band in the middle finishes the piece. Pressing on the yellow band to
/// either side of it is a near miss: nothing is made and nothing is lost, and
/// the same piece can be tried again. Pressing on the bare red track outside
/// both ruins the piece in hand.
///
/// Yellow used to count as a slower success, which meant there was no way to
/// fail a press without losing food, and a press that was nearly right and a
/// press that was nowhere near looked the same on screen.
///
/// This component holds the rule and nothing else. ShokuninHud draws the bar
/// from Marker, ZoneCentre and the two half widths below, so how the bar looks
/// is decided in ShokuninHud.uss and never in here.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninMeter : MonoBehaviour
{
    public const float MinimumGreenWidth = 0.30f;

    [Tooltip("How many times the marker crosses the bar in a second.")]
    [Min(0.1f)] public float speed = 0.8f;

    [Tooltip("How wide the green band is, as a part of the whole bar.")]
    [Range(MinimumGreenWidth, 0.8f)] public float greenWidth = MinimumGreenWidth;

    [Tooltip("How far the yellow band reaches past the green, on each side.")]
    [Range(0.01f, 0.4f)] public float yellowWidth = 0.13f;

    [Tooltip("Move the green zone to a new spot after every press.")]
    public bool moveZone = true;

    /// <summary>Where the marker is, from 0 at the left to 1 at the right.</summary>
    public float Marker { get; private set; }

    /// <summary>The middle of the green zone, from 0 to 1.</summary>
    public float ZoneCentre { get; private set; } = 0.5f;

    /// <summary>Half the green band, as a part of the whole bar.</summary>
    public float GoodHalf => Mathf.Max(greenWidth, MinimumGreenWidth) * 0.5f;

    /// <summary>Half the green and yellow bands together.</summary>
    public float WarnHalf => GoodHalf + yellowWidth;

    /// <summary>True while the marker is anywhere that is not a miss.</summary>
    public bool MarkerIsInTheZone => Mathf.Abs(Marker - ZoneCentre) <= WarnHalf;

    /// <summary>True while the marker is on the green band.</summary>
    public bool MarkerIsOnGreen => Mathf.Abs(Marker - ZoneCentre) <= GoodHalf;
    public bool ClapRetryPaused => Time.time < clapRetryUntil;
    public bool ClapNearMiss => ClapRetryPaused && clapWasNear;
    public bool ClapSucceeded => Time.time < clapSuccessUntil;

    ShokuninGame game;
    DigiPhantController tracking;
    float direction = 1f;
    float clapRetryUntil;
    float clapSuccessUntil;
    bool clapWasNear;

    void Awake()
    {
        // Forced because a component already saved in the scene keeps the
        // numbers it was given when it was added, so changing the defaults
        // above would do nothing to the one in the scene.
        greenWidth = Mathf.Max(greenWidth, MinimumGreenWidth);
        yellowWidth = 0.13f;

        game = GetComponent<ShokuninGame>();
        tracking = FindAnyObjectByType<DigiPhantController>();
        game.StepChanged += OnStepChanged;
        PickZone();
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

    void OnDestroy() => game.StepChanged -= OnStepChanged;

    void OnStepChanged(ShokuninGame.Step step)
    {
        clapRetryUntil = clapSuccessUntil = 0f;
        PickZone();
    }

    void Update()
    {
        // The meter only exists while P3 is holding up the right prop. That
        // is what makes the two players depend on each other.
        if (!game.MeterIsLive || ClapRetryPaused) return;

        Marker += direction * speed * Time.deltaTime;
        if (Marker > 1f) { Marker = 1f; direction = -1f; }
        else if (Marker < 0f) { Marker = 0f; direction = 1f; }
    }

    /// <summary>P1's clap freezes an off-green marker briefly and retries the same piece.</summary>
    public void PressClap()
    {
        if (!game.MeterIsLive || ClapRetryPaused) return;

        if (MarkerIsOnGreen)
        {
            Press();
            clapSuccessUntil = Time.time + 0.75f;
            return;
        }

        // The piece is ruined and scatters, so the rules count it, but the
        // players keep the same fish and try again: the count is all that
        // moves.
        game.WasteOnRetry();
        clapSuccessUntil = 0f;
        clapWasNear = MarkerIsInTheZone;
        clapRetryUntil = Time.time + 1f;
    }

    /// <summary>P1 pressed using the meter's original three-band scoring.</summary>
    public void Press()
    {
        if (!game.MeterIsLive) return;

        // Green is a clean slice, yellow still works, and the bare red track
        // ruins it. The green band is wide on purpose: this is a game three
        // people play standing up in front of a camera, not a rhythm game.
        float off = Mathf.Abs(Marker - ZoneCentre);

        if (off <= GoodHalf) game.Hit(true);
        else if (off <= WarnHalf) game.Nearly();
        else game.Miss();

        // The zone only moves once something actually happened. A near miss
        // leaves the same piece to be tried again, so moving the target would
        // be punishing the players for the retry the near miss already gave
        // them.
        if (moveZone && (off > WarnHalf || off <= GoodHalf)) PickZone();
    }

    void PickZone()
    {
        // Kept far enough in that the whole yellow band stays on the bar, so
        // the band is never clipped by an end and never silently narrower.
        float edge = WarnHalf;
        ZoneCentre = Random.Range(edge, 1f - edge);
    }
}
