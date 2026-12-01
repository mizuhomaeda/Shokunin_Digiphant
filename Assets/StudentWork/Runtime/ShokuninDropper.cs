using UnityEngine;

/// <summary>
/// Team Shokunin: the food that floats above the counter and drops.
///
/// The chop station uses a sliding meter. The other two stations do not.
/// There a piece of food hangs in the air above the station and slides left
/// and right, and P1 drops it by clapping. Landing it near enough to the
/// middle of the station is a hit, and dropping it off to the side wastes it.
///
/// The piece is built from primitives here so that nothing has to be set up
/// by hand. Replacing it with real artwork later means changing BuildPiece
/// and nothing else.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninDropper : MonoBehaviour
{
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

    [Tooltip("How close to the middle counts as perfect, in metres.")]
    [Min(0.02f)] public float perfectTolerance = 0.2f;

    [Tooltip("How long the piece takes to fall, in seconds.")]
    [Min(0.05f)] public float fallSeconds = 0.25f;

    ShokuninGame game;
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];
    Transform piece;
    Material tunaMaterial, riceMaterial;
    float phase;
    float falling;       // seconds left of the fall, 0 when not falling
    float fallFrom;
    bool fallWasGood;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();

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

        tunaMaterial = FlatMaterial(new Color(0.80f, 0.23f, 0.25f));
        riceMaterial = FlatMaterial(new Color(0.98f, 0.97f, 0.94f));
        // Forced here, not left to the value in the field. A component that is
        // already saved in the scene keeps the number it was given when it was
        // added, so changing the default in this file does nothing to it.
        // Forced because a component already saved in the scene keeps the
        // number it was given when it was added.
        height = 0.4f;
        swing = 0.95f;
        floatingScale = 1.2f;
        plateHeight = 0.6f;
        plateSwing = 1.7f;
        tolerance = 0.3f;
        perfectTolerance = 0.12f;

        BuildPiece();
    }

    void Update()
    {
        if (piece == null) return;

        if (falling > 0f) { Fall(); return; }

        bool live = game.DropIsLive;
        piece.gameObject.SetActive(live);
        if (!live) return;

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
        float reach = atTray ? plateSwing : swing;
        float up = atTray ? plateHeight : height;

        phase += speed * Time.deltaTime * 4f * reach;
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

    /// <summary>P1 clapped, so the piece lets go and falls.</summary>
    public void Press()
    {
        if (!game.DropIsLive || piece == null || falling > 0f) return;

        float off = Mathf.Abs(OffsetFromCentre());
        fallWasGood = off <= tolerance;
        bool perfect = off <= perfectTolerance;

        falling = fallSeconds;
        fallFrom = piece.localPosition.y;

        if (fallWasGood) game.Hit(perfect);
        else game.Miss();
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
        Part(PrimitiveType.Cube, "Tuna", piece, new Vector3(0f, 0.1f, 0f),
             new Vector3(0.3f, 0.05f, 0.48f), tunaMaterial);
        Part(PrimitiveType.Sphere, "Rice", piece, Vector3.zero,
             new Vector3(0.26f, 0.14f, 0.42f), riceMaterial);

        piece.gameObject.SetActive(false);
    }

    void OnGUI()
    {
        if (!game.DropIsLive) return;

        float width = Screen.width * 0.45f;
        var area = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.06f, width, 56f);
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(area,
                  game.CurrentStep == ShokuninGame.Step.Plate
                      ? "The sushi is sliding in the air.\nDrop it when it is over the tray."
                      : "The tuna is sliding in the air.\nDrop it when it is over a bed of rice.",
                  style);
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
