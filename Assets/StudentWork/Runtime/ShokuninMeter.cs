using UnityEngine;

/// <summary>
/// Team Shokunin: the timing meter P1 plays.
///
/// A marker runs back and forth along a bar. Pressing while the marker is
/// inside the green zone finishes a piece, and the middle of that zone is a
/// perfect hit. Pressing anywhere else throws the piece away.
///
/// The bar is drawn with the old on screen drawing for now, because the real
/// artwork is a separate job. The rules never look at the drawing, so the
/// bar can be replaced without touching anything else.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninMeter : MonoBehaviour
{
    [Tooltip("How many times the marker crosses the bar in a second.")]
    [Min(0.1f)] public float speed = 0.8f;

    [Tooltip("How wide the green zone is, as a part of the whole bar.")]
    [Range(0.05f, 0.6f)] public float zoneWidth = 0.22f;

    [Tooltip("How much of the green zone counts as perfect.")]
    [Range(0.05f, 1f)] public float perfectPart = 0.35f;

    [Tooltip("Move the green zone to a new spot after every press.")]
    public bool moveZone = true;

    [Tooltip("Draw the bar on screen. Turn this off once the real art is in.")]
    public bool drawBar = true;

    /// <summary>Where the marker is, from 0 at the left to 1 at the right.</summary>
    public float Marker { get; private set; }

    /// <summary>The middle of the green zone, from 0 to 1.</summary>
    public float ZoneCentre { get; private set; } = 0.5f;

    public bool MarkerIsInTheZone => Mathf.Abs(Marker - ZoneCentre) <= zoneWidth * 0.5f;

    ShokuninGame game;
    float direction = 1f;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        game.StepChanged += _ => PickZone();
    }

    void Update()
    {
        // The meter only exists while P3 is holding up the right prop. That
        // is what makes the two players depend on each other.
        if (!game.MeterIsLive) return;

        Marker += direction * speed * Time.deltaTime;
        if (Marker > 1f) { Marker = 1f; direction = -1f; }
        else if (Marker < 0f) { Marker = 0f; direction = 1f; }
    }

    /// <summary>P1 pressed. This is the only way a piece is ever finished.</summary>
    public void Press()
    {
        if (!game.MeterIsLive) return;

        float off = Mathf.Abs(Marker - ZoneCentre);
        float half = zoneWidth * 0.5f;

        if (off <= half * perfectPart) game.Hit(true);
        else if (off <= half) game.Hit(false);
        else game.Miss();

        if (moveZone) PickZone();
    }

    void PickZone()
    {
        float half = zoneWidth * 0.5f;
        ZoneCentre = Random.Range(half, 1f - half);
    }

    void OnGUI()
    {
        if (!drawBar || game.CurrentPhase != ShokuninGame.Phase.Cooking) return;
        if (!game.UsesMeter) return;   // the other stations drop the food instead

        // Measured as a fraction of the screen, for the same reason the test
        // panel is: a scaled Game view draws wider than it shows.
        float width = Screen.width * 0.45f;
        float height = Mathf.Max(24f, Screen.height * 0.04f);
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height * 0.06f;

        var waiting = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold
        };

        if (!game.MeterIsLive)
        {
            // No meter yet. The screen says what P3 has to hold up.
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(x - 4f, y - 4f, width + 8f, height + 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y, width, height),
                      game.OnChair ? "On the chair" : "P3: hold up the " + game.NeededProp,
                      waiting);
            return;
        }

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 4f, y - 4f, width + 8f, height + 8f), Texture2D.whiteTexture);

        GUI.color = new Color(0.85f, 0.85f, 0.88f, 0.95f);
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);

        // The green zone, with the perfect part a shade darker inside it.
        float zoneLeft = x + (ZoneCentre - zoneWidth * 0.5f) * width;
        GUI.color = new Color(0.45f, 0.78f, 0.38f, 1f);
        GUI.DrawTexture(new Rect(zoneLeft, y, zoneWidth * width, height), Texture2D.whiteTexture);

        float perfectWidth = zoneWidth * perfectPart * width;
        GUI.color = new Color(0.98f, 0.80f, 0.20f, 1f);
        GUI.DrawTexture(new Rect(x + ZoneCentre * width - perfectWidth * 0.5f, y, perfectWidth, height),
                        Texture2D.whiteTexture);

        GUI.color = new Color(0.15f, 0.15f, 0.18f, 1f);
        GUI.DrawTexture(new Rect(x + Marker * width - 3f, y - 6f, 6f, height + 12f), Texture2D.whiteTexture);

        GUI.color = Color.white;
        GUI.Label(new Rect(x, y + height + 2f, width, 20f),
                  game.CurrentStep == ShokuninGame.Step.Roll && !game.WasabiIsOn
                      ? "Grinding the wasabi. SPACE to stop at the right moment"
                      : "SPACE to hit",
                  waiting);
    }
}
