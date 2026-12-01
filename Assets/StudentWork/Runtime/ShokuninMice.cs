using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Team Shokunin: the mice, and the trunk that pushes them away.
///
/// A mouse appears roughly every three seconds, never on an exact beat, and
/// walks straight at the station the elephant is working at. One swing of the
/// trunk clears every mouse inside a radius, so the swing is worth more when
/// the player waits for a few of them to bunch up. A mouse that reaches the
/// food tells the rules, and the rules take a star and send the elephant back
/// to the start.
///
/// While the elephant is up on the chair the mice clear out and none appear.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ShokuninGame))]
public class ShokuninMice : MonoBehaviour
{
    [Tooltip("Turn this off to walk through the rules without being eaten.")]
    public bool letThemIn = true;

    [Header("How often they come")]
    [Tooltip("The shortest gap between two mice, in seconds.")]
    [Min(0.2f)] public float shortestGap = 2f;

    [Tooltip("The longest gap between two mice, in seconds.")]
    [Min(0.3f)] public float longestGap = 4f;

    [Tooltip("How many mice can be on the floor at once.")]
    [Range(1, 30)] public int mostAtOnce = 12;

    [Header("How they move")]
    [Min(0.1f)] public float speed = 1.2f;

    [Tooltip("How close to the food counts as reaching it.")]
    [Min(0.1f)] public float reachDistance = 1.6f;

    [Header("The trunk")]
    [Tooltip("One swing clears every mouse inside this radius.")]
    [Min(0.5f)] public float swingRadius = 4f;

    [Tooltip("How long before the trunk can swing again, in seconds.")]
    [Min(0f)] public float swingCooldown = 0.4f;

    public int MouseCount => mice.Count;
    public float SwingReadyIn => Mathf.Max(0f, swingReadyAt - Time.time);

    ShokuninGame game;
    Transform pack;
    readonly List<Transform> mice = new List<Transform>();
    readonly List<Transform> spawnPoints = new List<Transform>();
    readonly Transform[] stations = new Transform[ShokuninGame.StepCount];
    Material coat, trim;
    float nextSpawn;
    float swingReadyAt;

    void Awake()
    {
        game = GetComponent<ShokuninGame>();
        game.ChairChanged += OnChair;
        game.SentBackToStart += ClearAll;

        pack = new GameObject("Live Mice").transform;
        pack.SetParent(transform, false);

        coat = FlatMaterial(new Color(0.70f, 0.70f, 0.73f));
        trim = FlatMaterial(new Color(0.24f, 0.25f, 0.28f));

        var spawnRoot = GameObject.Find("Mouse Spawn Points");
        if (spawnRoot != null)
            foreach (Transform child in spawnRoot.transform) spawnPoints.Add(child);

        var counter = GameObject.Find("Counter");
        if (counter != null)
        {
            stations[0] = counter.transform.Find("Station Chop");
            stations[1] = counter.transform.Find("Station Roll");
            stations[2] = counter.transform.Find("Station Plate");
        }

        nextSpawn = Time.time + Random.Range(shortestGap, longestGap);
    }

    void Update()
    {
        if (game.CurrentPhase != ShokuninGame.Phase.Cooking) return;
        if (game.OnChair) return;

        if (!letThemIn)
        {
            if (mice.Count > 0) ClearAll();
            return;
        }

        if (Time.time >= nextSpawn)
        {
            if (mice.Count < mostAtOnce) Spawn();
            nextSpawn = Time.time + Random.Range(shortestGap, Mathf.Max(shortestGap, longestGap));
        }

        var food = FoodPosition();

        for (int i = mice.Count - 1; i >= 0; i--)
        {
            var m = mice[i];
            if (m == null) { mice.RemoveAt(i); continue; }

            var target = new Vector3(food.x, m.position.y, food.z);
            m.position = Vector3.MoveTowards(m.position, target, speed * Time.deltaTime);

            var flat = target - m.position;
            if (flat.sqrMagnitude > 0.001f) m.rotation = Quaternion.LookRotation(flat, Vector3.up);

            if (Vector3.Distance(m.position, target) > reachDistance) continue;

            mice.RemoveAt(i);
            Destroy(m.gameObject);
            game.MouseReachedFood();
            return;   // the round state just changed, so the rest waits a frame
        }
    }

    /// <summary>One swing of the trunk. Everything close enough runs away.</summary>
    public int SwingTrunk()
    {
        if (Time.time < swingReadyAt) return 0;
        swingReadyAt = Time.time + swingCooldown;

        var centre = FoodPosition();
        centre.y = 0f;
        int cleared = 0;
        for (int i = mice.Count - 1; i >= 0; i--)
        {
            var m = mice[i];
            if (m == null) { mice.RemoveAt(i); continue; }
            var flat = m.position; flat.y = 0f;
            if (Vector3.Distance(flat, centre) > swingRadius) continue;
            mice.RemoveAt(i);
            Destroy(m.gameObject);
            cleared++;
        }
        return cleared;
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
    }

    /// <summary>The spot the mice walk to: the station being worked at.</summary>
    Vector3 FoodPosition()
    {
        var station = stations[(int)game.CurrentStep];
        if (station != null) return station.position;
        return transform.position;
    }

    void Spawn()
    {
        Vector3 start;
        if (spawnPoints.Count > 0)
        {
            start = spawnPoints[Random.Range(0, spawnPoints.Count)].position;
        }
        else
        {
            // No markers in the scene, so they come in from a ring around the food.
            var angle = Random.Range(0f, Mathf.PI * 2f);
            start = FoodPosition() + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 10f;
        }

        start.y = 0.2f;
        start += new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
        mice.Add(BuildMouse(start));
    }

    Transform BuildMouse(Vector3 position)
    {
        var mouse = new GameObject("Mouse").transform;
        mouse.SetParent(pack, false);
        mouse.position = position;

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
