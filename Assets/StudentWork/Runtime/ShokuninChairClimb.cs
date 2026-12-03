using UnityEngine;

/// <summary>
/// Team Shokunin: shows the elephant climbing onto a red wooden chair while
/// the rules say it is up on one, and climbing back down afterwards.
///
/// The rules already decide everything about the chair (ShokuninGame.OnChair,
/// how long it lasts, the mice clearing). This only draws it, and reads
/// OnChair rather than keeping any chair state of its own.
///
/// The station mover writes the elephant's position every frame, and it is a
/// shared file. Rather than fight it, the lift and the squash are added just
/// before the frame is drawn and taken off again before any other script runs
/// next frame. Everything else in the game only ever sees the elephant on the
/// floor, exactly where the station mover left it.
/// </summary>
[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public sealed class ShokuninChairClimb : MonoBehaviour
{
    // Seconds for each part of the move. Kept short: the rules only give the
    // chair four seconds, and the climb should leave most of it standing.
    const float Crouch = 0.14f;
    const float Jump = 0.42f;
    const float Settle = 0.22f;
    const float GetDown = 0.45f;
    const float ChairSlide = 0.3f;

    static readonly Color Lacquer = new Color(0.66f, 0.09f, 0.07f);
    static readonly Color DarkLacquer = new Color(0.42f, 0.05f, 0.04f);

    enum State { Floor, Climbing, Up, GettingDown }

    ShokuninGame game;
    Transform elephant;
    Transform chair;
    Transform chairBody;
    State state = State.Floor;
    float clock;

    // Measured from the elephant each time it climbs, so the chair fits
    // whatever size the elephant is in this scene.
    float seatWidth;
    float lift;
    Vector3 slideFrom;

    // What was added at the end of last frame, so exactly that can be taken
    // off again. Nothing else in the game touches the elephant's scale.
    Vector3 appliedOffset;
    Vector3 baseScale;
    bool applied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AttachToGame()
    {
        var game = FindAnyObjectByType<ShokuninGame>();
        if (game != null && game.GetComponent<ShokuninChairClimb>() == null)
            game.gameObject.AddComponent<ShokuninChairClimb>();
    }

    void Awake() => game = GetComponent<ShokuninGame>();

    void Start()
    {
        var locomotion = FindAnyObjectByType<DigiPhant.DigiPhantLocomotion>();
        if (locomotion != null)
            elephant = locomotion.travelRoot != null ? locomotion.travelRoot : locomotion.transform;
    }

    void Update()
    {
        // First thing in the frame: put the elephant back where the other
        // scripts left it, before any of them reads or writes it.
        Restore();
        if (elephant == null) return;

        bool up = game.OnChair;
        switch (state)
        {
            case State.Floor:
                if (up) Begin(State.Climbing);
                break;
            case State.Climbing:
            case State.Up:
                if (!up) Begin(State.GettingDown);
                break;
            case State.GettingDown:
                if (up) Begin(State.Climbing);
                break;
        }
        clock += Time.deltaTime;

        if (state == State.Climbing && clock >= Crouch + Jump + Settle) state = State.Up;
        if (state == State.GettingDown && clock >= GetDown + ChairSlide)
        {
            state = State.Floor;
            if (chair != null) chair.gameObject.SetActive(false);
        }
    }

    void LateUpdate()
    {
        if (elephant == null || state == State.Floor) return;

        float height = 0f;
        Vector3 squash = Vector3.one;
        float chairIn = 1f;

        if (state == State.Climbing)
        {
            if (clock < Crouch)
            {
                // Bend the knees before the jump, which is what makes it read
                // as a jump and not as the elephant floating up.
                float k = Mathf.Sin(clock / Crouch * Mathf.PI * 0.5f);
                squash = Squash(1f - 0.14f * k);
            }
            else if (clock < Crouch + Jump)
            {
                float u = (clock - Crouch) / Jump;
                height = Mathf.Lerp(0f, lift, Smooth(u)) + Mathf.Sin(u * Mathf.PI) * lift * 0.55f;
                squash = Squash(1f + 0.1f * Mathf.Sin(u * Mathf.PI));
            }
            else
            {
                float u = Mathf.Clamp01((clock - Crouch - Jump) / Settle);
                height = lift;
                squash = Squash(1f - 0.12f * Mathf.Sin(u * Mathf.PI));
            }
            // The chair arrives under the elephant while it is still in the air.
            chairIn = Smooth(Mathf.Clamp01(clock / (Crouch + Jump * 0.7f)));
        }
        else if (state == State.Up)
        {
            // Standing on the seat, trembling a little, the way anyone stands
            // on a chair to get away from a mouse.
            float t = clock;
            height = lift + Mathf.Abs(Mathf.Sin(t * 9f)) * lift * 0.03f;
            squash = Squash(1f + 0.02f * Mathf.Sin(t * 18f));
        }
        else if (state == State.GettingDown)
        {
            float u = Mathf.Clamp01(clock / GetDown);
            height = Mathf.Lerp(lift, 0f, Smooth(u)) + Mathf.Sin(u * Mathf.PI) * lift * 0.4f;
            squash = u < 1f ? Squash(1f + 0.08f * Mathf.Sin(u * Mathf.PI)) : Vector3.one;
            // The chair waits until the elephant is clear of it, then goes.
            chairIn = 1f - Smooth(Mathf.Clamp01((clock - GetDown * 0.6f) / ChairSlide));
        }

        PlaceChair(chairIn);

        baseScale = elephant.localScale;
        appliedOffset = new Vector3(0f, height, 0f);
        elephant.position += appliedOffset;
        elephant.localScale = Vector3.Scale(baseScale, squash);
        applied = true;
    }

    void Restore()
    {
        if (!applied || elephant == null) return;
        elephant.position -= appliedOffset;
        elephant.localScale = baseScale;
        applied = false;
    }

    void OnDisable()
    {
        Restore();
        if (chair != null) chair.gameObject.SetActive(false);
        state = State.Floor;
    }

    void Begin(State next)
    {
        if (next == State.Climbing && state == State.Floor) Measure();
        state = next;
        clock = 0f;
        if (chair != null) chair.gameObject.SetActive(true);
    }

    /// <summary>Sizes the chair to the elephant and works out how high to lift it.</summary>
    void Measure()
    {
        var renderers = elephant.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);

        // A seat much smaller than the elephant: an elephant balanced on
        // a chair too small for it is the joke.
        // Measured against the elephant's narrower side, so the seat is
        // clearly smaller than the elephant whichever way it faces.
        seatWidth = Mathf.Max(0.15f, Mathf.Min(bounds.size.x, bounds.size.z) * 0.42f);
        float seatHeight = Mathf.Clamp(bounds.size.y * 0.2f, 0.12f, seatWidth);
        Debug.Log($"[Shokunin] Chair sized to elephant {bounds.size.x:0.00} x {bounds.size.y:0.00} x {bounds.size.z:0.00}: " +
                  $"seat {seatWidth:0.00} wide, {seatHeight:0.00} high");

        // Lift so the lowest point of the elephant, normally its feet, ends up
        // on the seat, whether or not its pivot sits exactly on the floor.
        lift = elephant.position.y + seatHeight - bounds.min.y;

        if (chair == null) BuildChair();
        chairBody.localScale = new Vector3(seatWidth, seatHeight, seatWidth);

        // Slides in from the screen's right, so the players see it arrive.
        var view = Camera.main;
        Vector3 side = view != null ? view.transform.right : Vector3.right;
        side.y = 0f;
        slideFrom = side.normalized * seatWidth * 2.2f;
    }

    void PlaceChair(float into)
    {
        if (chair == null) return;
        var at = elephant.position;
        chair.position = at + slideFrom * (1f - into);

        // The back of the chair on the far side from the camera, so the legs
        // and the seat face the players and the back shows above the counter.
        var view = Camera.main;
        Vector3 away = view != null ? at - view.transform.position : Vector3.forward;
        away.y = 0f;
        if (away.sqrMagnitude > 1e-4f) chair.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);

        float s = Mathf.Lerp(0.6f, 1f, into);
        chair.localScale = new Vector3(s, 1f, s);
    }

    /// <summary>
    /// Builds a red lacquered wooden chair, one unit wide, one unit to the
    /// seat and with the back on +z. It is scaled to the elephant afterwards.
    /// </summary>
    void BuildChair()
    {
        chair = new GameObject("Chair Climb").transform;
        chairBody = new GameObject("Body").transform;
        chairBody.SetParent(chair, false);

        var grain = WoodGrain();
        var wood = Lacquered(Lacquer, grain);
        var dark = Lacquered(DarkLacquer, grain);

        const float seat = 0.12f;
        const float leg = 0.11f;
        float legHeight = 1f - seat;
        float inset = 0.5f - leg * 0.5f - 0.02f;

        // Seat, as three planks with thin gaps between them.
        for (int i = 0; i < 3; i++)
        {
            float z = -0.5f + (i + 0.5f) / 3f;
            Part("Seat Plank", new Vector3(0f, 1f - seat * 0.5f, z), new Vector3(1.04f, seat, 1f / 3f - 0.02f), wood);
        }
        // A darker apron under the seat edge, which gives the seat thickness.
        Part("Apron Front", new Vector3(0f, legHeight - 0.06f, -inset), new Vector3(0.96f, 0.12f, 0.06f), dark);
        Part("Apron Side L", new Vector3(-inset, legHeight - 0.06f, 0f), new Vector3(0.06f, 0.12f, 0.96f), dark);
        Part("Apron Side R", new Vector3(inset, legHeight - 0.06f, 0f), new Vector3(0.06f, 0.12f, 0.96f), dark);

        foreach (var x in new[] { -inset, inset })
            foreach (var z in new[] { -inset, inset })
                Part("Leg", new Vector3(x, legHeight * 0.5f, z), new Vector3(leg, legHeight, leg), wood);

        // Rails low between the legs.
        Part("Rail Front", new Vector3(0f, 0.25f, -inset), new Vector3(0.9f, 0.06f, 0.06f), dark);
        Part("Rail Back", new Vector3(0f, 0.25f, inset), new Vector3(0.9f, 0.06f, 0.06f), dark);
        Part("Rail L", new Vector3(-inset, 0.32f, 0f), new Vector3(0.06f, 0.06f, 0.9f), dark);
        Part("Rail R", new Vector3(inset, 0.32f, 0f), new Vector3(0.06f, 0.06f, 0.9f), dark);

        // The back: two posts carried up from the back legs, a curved-looking
        // top rail and two slats.
        const float backHeight = 0.8f;
        foreach (var x in new[] { -inset, inset })
            Part("Back Post", new Vector3(x, 1f + backHeight * 0.5f, inset), new Vector3(leg, backHeight, leg), wood);
        Part("Top Rail", new Vector3(0f, 1f + backHeight - 0.08f, inset), new Vector3(1.12f, 0.17f, 0.1f), wood);
        Part("Back Slat 1", new Vector3(0f, 1f + backHeight * 0.55f, inset), new Vector3(0.86f, 0.1f, 0.06f), dark);
        Part("Back Slat 2", new Vector3(0f, 1f + backHeight * 0.3f, inset), new Vector3(0.86f, 0.1f, 0.06f), dark);

        chair.gameObject.SetActive(false);
    }

    void Part(string name, Vector3 at, Vector3 size, Material material)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(chairBody, false);
        part.transform.localPosition = at;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Destroy(part.GetComponent<Collider>());
    }

    static Material Lacquered(Color colour, Texture2D grain)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { color = colour, mainTexture = grain };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", grain);
        // Lacquer has a soft shine, more than bare wood and far less than plastic.
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.45f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.45f);
        return material;
    }

    /// <summary>
    /// Pale streaks for the grain, multiplied over the red, so the chair reads
    /// as painted wood rather than red plastic.
    /// </summary>
    static Texture2D WoodGrain()
    {
        const int w = 64, h = 256;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float warp = Mathf.PerlinNoise(x * 0.05f, y * 0.01f) * 6f;
            float ring = Mathf.Sin((x + warp) * 0.9f) * 0.5f + 0.5f;
            float fleck = Mathf.PerlinNoise(x * 0.4f + 10f, y * 0.04f);
            float v = Mathf.Lerp(0.78f, 1f, ring * 0.7f + fleck * 0.3f);
            pixels[y * w + x] = new Color(v, v, v, 1f);
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    static Vector3 Squash(float y)
    {
        // Keep the volume roughly the same, so a squash also bulges sideways.
        float side = 1f / Mathf.Sqrt(Mathf.Max(0.5f, y));
        return new Vector3(side, y, side);
    }

    static float Smooth(float t) => t * t * (3f - 2f * t);
}
