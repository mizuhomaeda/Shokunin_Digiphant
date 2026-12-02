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
    /// How tall the dark panel behind the pair is. At two metres with the
    /// camera's own field of view the frame is about three and a half metres
    /// across, so two pieces at this size sit comfortably inside it.
    /// </summary>
    const float RowGap = 0.6f;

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
                  new Vector3(2.2f, RowGap * 2.1f, 0.04f), backing);

        // One shape now, not five. The second of the five was chosen, and the
        // shape itself is built by ShokuninNeta, which is the same code the
        // kitchen uses. Whatever is judged here is exactly what is in the game,
        // rather than a copy of it that can drift.
        Build("Nigiri side on", lab.transform,
              new Vector3(-0.42f, 0f, 0f), 90f, tuna, rice);

        Build("Nigiri square on", lab.transform,
              new Vector3(0.42f, 0f, 0f), 0f, tuna, rice);

        Selection.activeGameObject = lab;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Shokunin: the nigiri is in front of the camera, side on at the "
                + "left and square on at the right. It is built by ShokuninNeta, so "
                + "this is the same shape the kitchen uses. Use Nigiri lab > Remove "
                + "the shape tests to clear it.");
    }

    /// <summary>Rice and slice, turned by the given angle.</summary>
    static void Build(string name, Transform parent, Vector3 at, float turn,
                      Material tuna, Material rice)
    {
        var piece = new GameObject(name);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = at;
        piece.transform.localRotation = Quaternion.Euler(0f, turn, 0f);

        // Twice life size, so the curve can actually be judged. The real piece
        // is about half a metre long in this kitchen.
        piece.transform.localScale = Vector3.one * 2f;

        Primitive(PrimitiveType.Sphere, "Rice", piece.transform, Vector3.zero,
                  ShokuninNeta.RiceSize, rice);

        ShokuninNeta.Build("Neta", piece.transform, tuna);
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
