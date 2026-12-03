using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Team Shokunin: the mice, and the trunk that pushes them away.
///
/// A mouse appears every two seconds from a random side and
/// walks straight at the station the elephant is working at. One swing of the
/// trunk clears the closest mouse in range on the chosen side. A mouse that reaches the
/// food tells the rules, and the rules take a star and send the elephant back
/// to the start.
///
/// While the elephant is up on the chair the mice clear out and none appear.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninMice : MonoBehaviour
{
    [Tooltip("Turn this off during Play to test the cooking stations without mouse attacks.")]
    public bool letThemIn = true;

    [Header("How often they come")]
    const float SpawnInterval = 3f;

    [Tooltip("How many mice can be on the floor at once.")]
    [Range(1, 30)] public int mostAtOnce = 12;

    [Header("How they move")]
    [Min(0.1f)] public float speed = 0.50f;

    [Tooltip("How close to the food counts as reaching it.")]
    [Min(0.1f)] public float reachDistance = 0.9f;

    [Tooltip("How big a mouse is. They are standing on a counter, not a floor.")]
    [Min(0.05f)] public float size = 0.42f;

    [Tooltip("The height of the counter top they crawl along.")]
    public float counterHeight = 1.95f;

    [Tooltip("How far in front of the station they climb onto the counter.")]
    [Min(0.5f)] public float approachDepth = 2.9f;

    [Tooltip("How far off the line to the camera they may start, in degrees.")]
    [Range(0f, 80f)] public float approachAngle = 45f;

    [Header("The trunk")]
    [Tooltip("One swing can clear one mouse within this radius on the chosen side.")]
    [Min(0.5f)] public float swingRadius = 4f;

    [Tooltip("How long before the trunk can swing again, in seconds.")]
    [Min(0f)] public float swingCooldown = 0.4f;

    public int MouseCount => mice.Count;
    public float SwingReadyIn => Mathf.Max(0f, swingReadyAt - Time.time);
    public event System.Action<int> TrunkSwung;

    ShokuninGame game;
    ShokuninStationMover mover;
    Transform pack;

    /// <summary>
    /// True from the moment a plate is served until the elephant is back at
    /// the first station.
    ///
    /// The round sends the elephant home as soon as a plate goes out, and it
    /// spends a couple of seconds jumping before it sets off. The mice were
    /// still coming the whole time, and they aim at whichever station the
    /// rules are on, which by then is the first one. So a player could lose a
    /// star during the one stretch of the round where there is nothing they
    /// can do about it: the elephant is not there yet and its trunk cannot
    /// reach. They clear out instead, and come back when it arrives.
    /// </summary>
    bool waitingForTheElephant;
    readonly List<Transform> mice = new List<Transform>();
    readonly List<float> restingHeight = new List<float>();
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];
    Material coat, trim;
    float nextSpawn;
    float swingReadyAt;
    int latestApproachSide = 1;

    void Awake()
    {
        // A kitchen saved during the P1 timing test may still have attacks off.
        letThemIn = true;

        // Forced here because a component already saved in the scene keeps the
        // numbers it was given when it was added. The mice moved from the floor
        // up onto the counter, so these three have to change for everyone.
        speed = 0.50f;
        reachDistance = 0.9f;
        size = 0.42f;
        counterHeight = 1.95f;
        approachDepth = 2.9f;
        approachAngle = 45f;

        game = GetComponent<ShokuninGame>();
        mover = GetComponent<ShokuninStationMover>();
        game.ChairChanged += OnChair;
        game.PlateServed += _ => waitingForTheElephant = true;
        game.SentBackToStart += ClearAll;

        pack = new GameObject("Live Mice").transform;
        pack.SetParent(transform, false);

        coat = FlatMaterial(new Color(0.70f, 0.70f, 0.73f));
        trim = FlatMaterial(new Color(0.24f, 0.25f, 0.28f));

        var counter = GameObject.Find("Counter");
        if (counter != null)
        {
            stations[0] = counter.transform.Find("Station Chop");
            stations[1] = counter.transform.Find("Station Roll");
            stations[2] = counter.transform.Find("Station Plate");
        }

        nextSpawn = Time.time + SpawnInterval;
    }

    void Update()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return;
        if (game.OnChair) return;

        if (waitingForTheElephant)
        {
            bool stillComing = mover != null && (mover.IsCelebrating || mover.IsMoving);
            if (stillComing)
            {
                // Anything already on its way goes too, so a mouse that was
                // halfway across the counter when the plate went out does not
                // simply carry on.
                if (mice.Count > 0) ClearAll();
                nextSpawn = Time.time + SpawnInterval;
                return;
            }

            waitingForTheElephant = false;
        }

        if (!letThemIn)
        {
            if (mice.Count > 0) ClearAll();
            return;
        }

        if (Time.time >= nextSpawn)
        {
            if (mice.Count < mostAtOnce) Spawn();
            nextSpawn = Time.time + SpawnInterval;
        }

        var food = FoodPosition();

        for (int i = mice.Count - 1; i >= 0; i--)
        {
            var m = mice[i];
            if (m == null) { Forget(i); continue; }

            float resting = restingHeight[i];
            var target = new Vector3(food.x, resting, food.z);
            m.position = Vector3.MoveTowards(m.position, target, speed * Time.deltaTime);

            var flat = target - m.position;
            if (flat.sqrMagnitude > 0.001f) m.rotation = Quaternion.LookRotation(flat, Vector3.up);

            // A small bob and roll, so they read as scurrying across the wood
            // rather than sliding along it. The offset per mouse comes from the
            // index, so two mice next to each other are not in step.
            float beat = Time.time * 11f + i * 1.7f;
            m.position = new Vector3(m.position.x,
                                     resting + Mathf.Abs(Mathf.Sin(beat)) * 0.035f,
                                     m.position.z);
            m.rotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(beat * 0.5f) * 7f);

            if (Vector3.Distance(m.position, target) > reachDistance) continue;

            Forget(i);
            Destroy(m.gameObject);
            game.MouseReachedFood();
            return;   // the round state just changed, so the rest waits a frame
        }
    }

    // The keyboard preview aims towards the newest arrival.
    public int SwingTrunk() => SwingTrunk(latestApproachSide);

    public int SwingTrunk(int side) => SwingTrunk(side, acrossCounter: false);

    // One pass travels from right to left across both approach lanes.
    public int SweepAcrossCounter() => SwingTrunk(-1, acrossCounter: true);

    int SwingTrunk(int side, bool acrossCounter)
    {
        if (Time.time < swingReadyAt) return 0;
        swingReadyAt = Time.time + swingCooldown;
        side = side < 0 ? -1 : 1;
        TrunkSwung?.Invoke(side);

        var centre = FoodPosition();
        var station = CurrentStation();
        var sideways = station != null ? station.right : Vector3.right;
        float closest = swingRadius * swingRadius;
        int target = -1;
        for (int i = mice.Count - 1; i >= 0; i--)
        {
            var m = mice[i];
            if (m == null) continue;
            var offset = m.position - centre;
            offset.y = 0f;
            float distance = offset.sqrMagnitude;
            if (distance > closest || (!acrossCounter && Vector3.Dot(offset, sideways) * side < 0f)) continue;
            closest = distance;
            target = i;
        }
        if (target < 0) return 0;
        var mouse = mice[target];
        var away = mouse.position - centre;
        away.y = 0f;
        Forget(target);
        if (acrossCounter)
        {
            // Carry the mouse with the swipe while still pushing it away from the food.
            away = away.normalized + sideways * (side * 0.65f);
        }
        StartCoroutine(ScurryAway(mouse, away));
        return 1;
    }

    IEnumerator ScurryAway(Transform mouse, Vector3 away)
    {
        // The mouse is already out of play. Let the trunk lift before it bolts.
        yield return new WaitForSeconds(0.10f);
        if (mouse == null) yield break;

        if (away.sqrMagnitude < 0.001f) away = -mouse.forward;
        var direction = away.normalized;
        var start = mouse.position;
        float elapsed = 0f;
        while (mouse != null && elapsed < 0.22f)
        {
            float progress = elapsed / 0.22f;
            mouse.SetPositionAndRotation(
                start + direction * (progress * 1.25f) + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.24f),
                Quaternion.LookRotation(direction, Vector3.up));
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (mouse != null) Destroy(mouse.gameObject);
    }

    void OnChair(bool up)
    {
        if (up) ClearAll();
    }

    void ClearAll()
    {
        for (int i = 0; i < mice.Count; i++)
            if (mice[i] != null) Destroy(mice[i].gameObject);
        mice.Clear();
        restingHeight.Clear();
    }

    /// <summary>Drops a mouse from both lists, which are kept side by side.</summary>
    void Forget(int index)
    {
        mice.RemoveAt(index);
        restingHeight.RemoveAt(index);
    }

    /// <summary>The station the elephant is working at, if the scene has it.</summary>
    Transform CurrentStation()
    {
        return stations[(int)game.CurrentStep];
    }

    /// <summary>The spot the mice walk to: the station being worked at.</summary>
    Vector3 FoodPosition()
    {
        var station = CurrentStation();
        if (station != null) return station.position;
        return transform.position;
    }

    /// <summary>
    /// A mouse climbs onto the counter on the camera's side of the station the
    /// elephant is working at, and walks straight back towards it.
    ///
    /// The direction is taken from the station's own transform rather than from
    /// a fixed world direction. The whole kitchen is turned to face the camera
    /// when it is built, so a fixed direction points somewhere different every
    /// time the kitchen is rebuilt, and the mice were arriving from behind the
    /// elephant because of it. The station faces the elephant, so the way back
    /// out towards the camera is the station's own backward direction, whatever
    /// angle the kitchen ended up at.
    ///
    /// Within that, a mouse starts anywhere up to 45 degrees to either side of
    /// the straight line from the station to the camera. It then walks in, so
    /// its path converges on its own station and never passes over the food at
    /// either of the other two.
    /// </summary>
    void Spawn()
    {
        var station = CurrentStation();
        var centre = station != null ? station.position : transform.position;

        // Backward is towards the camera, because the station faces the
        // elephant on the far side of the counter.
        var toCamera = station != null ? -station.forward : Vector3.back;
        var sideways = station != null ? station.right : Vector3.right;

        latestApproachSide = Random.value < 0.5f ? -1 : 1;
        float turn = latestApproachSide * Random.Range(approachAngle * 0.4f, approachAngle) * Mathf.Deg2Rad;
        var heading = toCamera * Mathf.Cos(turn) + sideways * Mathf.Sin(turn);

        float depth = approachDepth * Random.Range(0.85f, 1f);
        var start = centre + heading * depth;
        start.y = counterHeight;

        mice.Add(BuildMouse(start));
        restingHeight.Add(start.y);
    }

    Transform BuildMouse(Vector3 position)
    {
        var mouse = new GameObject("Mouse").transform;
        mouse.SetParent(pack, false);
        mouse.position = position;
        mouse.localScale = Vector3.one * size;

        Part(PrimitiveType.Sphere, "Body", mouse, new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0.4f, 0.7f), coat);
        Part(PrimitiveType.Sphere, "Head", mouse, new Vector3(0f, 0.05f, 0.4f), new Vector3(0.32f, 0.32f, 0.32f), coat);
        Part(PrimitiveType.Sphere, "Ear Left", mouse, new Vector3(-0.16f, 0.22f, 0.38f), new Vector3(0.2f, 0.2f, 0.06f), trim);
        Part(PrimitiveType.Sphere, "Ear Right", mouse, new Vector3(0.16f, 0.22f, 0.38f), new Vector3(0.2f, 0.2f, 0.06f), trim);
        Part(PrimitiveType.Cube, "Tail", mouse, new Vector3(0f, 0f, -0.5f), new Vector3(0.05f, 0.05f, 0.5f), trim);
        return mouse;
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
        var material = new Material(shader) { color = colour };
        return material;
    }
}
