using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Team Shokunin: the burst of paper when a plate goes out.
///
/// Serving a plate is the only thing in the round that actually scores, and
/// until now it looked exactly like everything else: the sushi left the tray
/// and a number in the corner changed. Three people standing in front of a
/// camera are watching the counter, not the corner of the screen, so the one
/// moment worth celebrating was the one moment nobody noticed.
///
/// The paper is thrown from above the tray so it lands where the work happened.
/// It is deliberately short: a second and a half, gone before the next piece is
/// cut, because this fires on every plate and anything longer would be in the
/// way by the third time.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninConfetti : MonoBehaviour
{
    [Tooltip("How many pieces of paper go up.")]
    [Range(10, 200)] public int pieces = 70;

    [Tooltip("How long a piece lasts, in seconds.")]
    [Min(0.3f)] public float seconds = 1.6f;

    [Tooltip("How hard the paper is thrown.")]
    [Min(0.5f)] public float throwSpeed = 4.2f;

    [Tooltip("How far above the tray it comes from, in metres.")]
    public float height = 1.1f;

    /// <summary>One piece of paper, falling under its own steam.</summary>
    struct Scrap
    {
        public Transform what;
        public Vector3 drift;
        public Vector3 spin;
        public float left;
        public Vector3 size;
    }

    ShokuninGame game;
    Transform burstRoot;
    Transform tray;
    readonly List<Scrap> scraps = new List<Scrap>();
    readonly List<Material> colours = new List<Material>();

    void Awake()
    {
        // Forced, because a component already saved in the scene keeps the
        // numbers it was given when it was added.
        pieces = 70;
        seconds = 2.1f;
        throwSpeed = 3.4f;
        height = 1.1f;
        pieces = 170;

        game = GetComponent<ShokuninGame>();
        game.PlateServed += _ => Burst();

        burstRoot = new GameObject("Confetti").transform;
        burstRoot.SetParent(transform, false);

        // The kitchen's own colours, plus white paper. Anything brighter than
        // this turns the moment into a slot machine.
        Paper(new Color(0.95f, 0.80f, 0.36f));   // amber
        Paper(new Color(0.84f, 0.26f, 0.26f));   // tuna red
        Paper(new Color(0.96f, 0.94f, 0.88f));   // off white
        Paper(new Color(0.24f, 0.33f, 0.55f));   // indigo
        Paper(new Color(0.52f, 0.72f, 0.42f));   // wasabi green
    }

    void Start()
    {
        // Looked up here rather than in Awake, so the kitchen has been built
        // and faced to the camera before anything is searched for.
        var counter = GameObject.Find("Counter");
        if (counter != null) tray = counter.transform.Find("Station Plate");
    }

    void Paper(Color colour)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { color = colour };

        // Flat and slightly bright, so a scrap stays readable while it tumbles
        // through the shadow under the lights instead of going black.
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
        colours.Add(material);
    }

    /// <summary>One plate went out. Throw the paper.</summary>
    public void Burst()
    {
        var centre = tray != null ? tray.position + Vector3.up * height
                                  : transform.position + Vector3.up * height;

        // How wide to throw it, worked out from what the camera can actually
        // see rather than from a number picked by eye.
        //
        // The burst used to start inside a quarter metre sphere over the plate
        // station, which is directly in front of the elephant's face, so all
        // of it happened around the head and the rest of the screen stayed
        // empty. A plate going out is the one moment this game celebrates and
        // it was the smallest thing on screen.
        //
        // Measuring the frame at the counter's distance means the spread is
        // right whatever the camera is set to, and it stays right the next
        // time the framing is changed.
        var view = Camera.main;
        float halfWide = 4f, halfTall = 2.2f;
        Vector3 across = Vector3.right, upward = Vector3.up;

        if (view != null)
        {
            float away = Vector3.Distance(view.transform.position, centre);
            halfTall = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * away;
            halfWide = halfTall * Mathf.Max(view.aspect, 1f);
            across = view.transform.right;
            upward = view.transform.up;
        }

        for (int i = 0; i < pieces; i++)
        {
            var scrap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            scrap.name = "Scrap";
            var t = scrap.transform;
            t.SetParent(burstRoot, false);

            // Thin rectangles rather than cubes, so each one catches the light
            // differently as it turns and the burst sparkles instead of
            // looking like a cloud of dice.
            var size = new Vector3(Random.Range(0.05f, 0.09f),
                                   Random.Range(0.05f, 0.09f),
                                   0.008f);
            t.localScale = size;
            // Across eighty percent of the frame, and from the middle of it
            // upwards, so the paper is already spread out when it appears and
            // then falls through the shot rather than climbing into it.
            t.position = centre
                       + across * (halfWide * 0.8f * Random.Range(-1f, 1f))
                       + upward * (halfTall * Random.Range(-0.1f, 0.85f))
                       + Random.insideUnitSphere * 0.2f;
            t.rotation = Random.rotation;

            scrap.GetComponent<Renderer>().sharedMaterial =
                colours[Random.Range(0, colours.Count)];
            Destroy(scrap.GetComponent<Collider>());

            // Thrown outwards more than upwards now. The paper no longer has
            // to climb across the screen to fill it, because it starts spread
            // across the screen, so what is left for the throw to do is open it
            // out and let it fall.
            var out1 = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            var up = Vector3.up * Random.Range(0.25f, 0.85f);
            var drift = (out1 * 0.9f + up).normalized * throwSpeed * Random.Range(0.5f, 1f);

            scraps.Add(new Scrap
            {
                what = t,
                drift = drift,
                spin = Random.insideUnitSphere * 540f,
                left = seconds * Random.Range(0.75f, 1f),
                size = size
            });
        }
    }

    void Update()
    {
        if (scraps.Count == 0) return;

        for (int i = scraps.Count - 1; i >= 0; i--)
        {
            var scrap = scraps[i];
            if (scrap.what == null) { scraps.RemoveAt(i); continue; }

            scrap.left -= Time.deltaTime;
            if (scrap.left <= 0f)
            {
                Destroy(scrap.what.gameObject);
                scraps.RemoveAt(i);
                continue;
            }

            // Gravity, softened, and air that slows the paper down. Paper does
            // not fall like a stone, and at full gravity the burst is over
            // before anybody has looked up.
            scrap.drift += Vector3.down * 7f * Time.deltaTime;
            scrap.drift *= 1f - 1.6f * Time.deltaTime;

            scrap.what.position += scrap.drift * Time.deltaTime;
            scrap.what.Rotate(scrap.spin * Time.deltaTime, Space.Self);

            // Shrunk away at the end rather than left to blink out, because a
            // piece that simply vanishes reads as a bug.
            float fade = Mathf.Clamp01(scrap.left / (seconds * 0.35f));
            scrap.what.localScale = scrap.size * fade;

            scraps[i] = scrap;
        }
    }
}
