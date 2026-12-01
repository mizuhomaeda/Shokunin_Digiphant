using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Team Shokunin: somewhere to try shapes for the finished nigiri without
/// touching the game.
///
/// The slice on the rice is the one shape worth getting right, because it is
/// what the whole game is about and it is what the camera pushes in on. Trying
/// shapes inside the live kitchen means editing the file the game draws from,
/// and a bad guess breaks the round. This builds a row of candidates in the air
/// above the counter instead, numbered from the left, and throws them away
/// again when asked. Nothing in the game reads any of it.
///
/// What a real piece of nigiri does, from looking at how they are made and
/// photographed:
///
/// The slice is longer than the rice, not the same length, and it hangs over
/// both ends of it rather than sitting on top within its footprint. Seen from
/// the side it is not a plank and not a dome. It follows the rice: highest over
/// the middle of the mound, falling away towards each end, and the fall is
/// gradual in the middle and flattens out at the ends, which is the shape of a
/// bell curve. That is why each candidate here is built from a row of short
/// segments whose height follows a bell curve and whose tilt follows its slope.
/// The segments are also slightly narrower at the ends than in the middle, so
/// the outline is not a hard rectangle.
///
/// The five candidates differ in how long the slice is and how far it drapes.
/// Pick one by its number and the shape can be moved into the game.
/// </summary>
public static class ShokuninNigiriLab
{
    const string GroupName = "Nigiri Lab";

    /// <summary>How far in front of the lens the row hangs, in metres.</summary>
    const float Distance = 2f;

    /// <summary>
    /// The row is five wide and two deep. At two metres with the camera's own
    /// field of view the frame is about three and a half metres across, so this
    /// spacing fills it without any piece running into its neighbour.
    /// </summary>
    const int Columns = 5;
    const float Spacing = 0.66f;
    const float RowGap = 0.52f;

    /// <summary>One candidate shape, as a set of numbers to compare.</summary>
    struct Candidate
    {
        public string note;
        public float length;      // how long the slice is
        public float rise;        // how high the middle of the drape sits
        public float spread;      // how much of the length the bell covers
        public float thickness;
    }

    static readonly Candidate[] Candidates =
    {
        // Rice is 0.42 long in the game, so anything past that overhangs.
        new Candidate { note = "short, flat",   length = 0.46f, rise = 0.030f, spread = 0.34f, thickness = 0.044f },
        new Candidate { note = "standard",      length = 0.54f, rise = 0.045f, spread = 0.30f, thickness = 0.040f },
        new Candidate { note = "long, draped",  length = 0.60f, rise = 0.055f, spread = 0.28f, thickness = 0.038f },
        new Candidate { note = "long, flatter", length = 0.60f, rise = 0.034f, spread = 0.36f, thickness = 0.042f },
        new Candidate { note = "very long",     length = 0.68f, rise = 0.050f, spread = 0.26f, thickness = 0.036f },
    };

    [MenuItem("DigiPhant/Shokunin/Nigiri lab/Show the shape tests", false, 40)]
    public static void Show()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Shokunin: the nigiri lab cannot be built while the game "
                           + "is playing. Press Play to stop first.");
            return;
        }

        Remove(false);

        var camera = Camera.main;
        if (camera == null)
        {
            Debug.LogError("Shokunin: no camera tagged MainCamera was found.");
            return;
        }

        // Hung off the camera itself, two metres in front of it.
        //
        // The first version stood the row in the air above the counter, and it
        // fell outside the shot. Parented to the camera it cannot: it is always
        // the same distance in front of the lens, so it stays in frame whatever
        // the framing is and wherever the camera rig moves during play.
        var lab = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(lab, "Show the nigiri shape tests");
        lab.transform.SetParent(camera.transform, false);
        lab.transform.localPosition = new Vector3(0f, 0f, Distance);
        lab.transform.localRotation = Quaternion.identity;

        var tuna = Load("Sushi Tuna");
        var rice = Load("Sushi Rice");
        var backing = Load("Kitchen Dark");

        // A dark panel behind the row, so the outlines read against the
        // kitchen instead of disappearing into the counter behind them.
        Primitive(PrimitiveType.Cube, "Backing", lab.transform,
                  new Vector3(0f, 0f, 0.5f),
                  new Vector3(Columns * Spacing + 0.2f, RowGap * 2.1f, 0.04f), backing);

        float start = -(Columns - 1) * Spacing * 0.5f;

        for (int i = 0; i < Candidates.Length; i++)
        {
            float x = start + i * Spacing;

            // Two of each: the top one turned side on, which is the view the
            // curve has to be judged from, and the bottom one square on, to
            // check the width and the overhang at the ends.
            Build($"Nigiri {i + 1} side ({Candidates[i].note})", lab.transform,
                  new Vector3(x, RowGap * 0.5f, 0f), 90f, tuna, rice, Candidates[i]);

            Build($"Nigiri {i + 1} front ({Candidates[i].note})", lab.transform,
                  new Vector3(x, -RowGap * 0.5f, 0f), 0f, tuna, rice, Candidates[i]);
        }

        Selection.activeGameObject = lab;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Shokunin: five nigiri shapes are in front of the camera, numbered "
                + "1 to 5 from the left. The top row is turned side on and the bottom "
                + "row is square on. Use Nigiri lab > Remove the shape tests to clear "
                + "them, and Show the shape tests to bring them back.");
    }

    /// <summary>One candidate, rice and slice, turned by the given angle.</summary>
    static void Build(string name, Transform parent, Vector3 at, float turn,
                      Material tuna, Material rice, Candidate shape)
    {
        var piece = new GameObject(name);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = at;
        piece.transform.localRotation = Quaternion.Euler(0f, turn, 0f);

        // The same rice as the game uses, so the slice is judged against the
        // thing it actually has to sit on.
        Primitive(PrimitiveType.Sphere, "Rice", piece.transform, Vector3.zero,
                  new Vector3(0.26f, 0.14f, 0.42f), rice);

        Drape(piece.transform, tuna, shape);
    }

    [MenuItem("DigiPhant/Shokunin/Nigiri lab/Remove the shape tests", false, 41)]
    public static void RemoveMenu() => Remove(true);

    static void Remove(bool talk)
    {
        bool found = false;
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
        {
            if (go.name != GroupName) continue;
            Undo.DestroyObjectImmediate(go);
            found = true;
        }

        if (!talk) return;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log(found ? "Shokunin: the nigiri shape tests were removed."
                        : "Shokunin: there were no nigiri shape tests in the scene.");
    }

    /// <summary>
    /// One slice, built as a row of short segments laid along a bell curve.
    ///
    /// Each segment sits at the height the curve gives it and is tilted to the
    /// slope of the curve at that point, so the segments meet edge to edge and
    /// the top reads as one continuous surface rather than a staircase. The
    /// width tapers with the same curve, which rounds off the outline at the
    /// two ends.
    /// </summary>
    static void Drape(Transform parent, Material material, Candidate shape)
    {
        const int segments = 13;
        const float width = 0.30f;

        // How wide the bell is, in the same units as the length.
        float sigma = shape.length * shape.spread;
        float step = shape.length / segments;

        for (int i = 0; i < segments; i++)
        {
            float z = ((i + 0.5f) / segments - 0.5f) * shape.length;

            // The bell itself, and its slope at this point.
            float bell = Mathf.Exp(-(z * z) / (2f * sigma * sigma));
            float slope = -(z / (sigma * sigma)) * bell * shape.rise;

            // Overlapped a little, so no gap opens between two tilted segments.
            var piece = Primitive(PrimitiveType.Cube, "Segment " + i, parent,
                                  new Vector3(0f, 0.105f + shape.rise * bell, z),
                                  new Vector3(width * (0.74f + 0.26f * bell),
                                              shape.thickness,
                                              step * 1.5f),
                                  material);

            piece.transform.localRotation =
                Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, 0f, 0f);
        }
    }

    // ------------------------------------------------------------- helpers

    static Material Load(string name)
    {
        var path = $"Assets/StudentWork/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
            Debug.LogWarning("Shokunin: could not find " + path
                           + ". Run Build kitchen stage first, so the materials exist.");
        return material;
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent,
                                Vector3 localPosition, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;

        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);

        return go;
    }
}
