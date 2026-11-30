using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

/// <summary>
/// Team Shokunin: builds the kitchen stage for the three performer idea.
///
/// The look is deliberately flat and bright, like the kitchens in Overcooked:
/// a chequered floor, tiled mint walls, warm wooden counters and saturated
/// props, so the set reads as a kitchen from far away in the game camera.
///
/// This only places the set. Nothing moves and nothing is scripted yet. Every
/// piece is a named primitive so it can be replaced with a real model later.
/// Empty markers are left where the mice appear and where the customers stand,
/// so behaviour can be attached to them without moving the set.
/// </summary>
public static class ShokuninKitchenStage
{
    const string RootName = "Kitchen Stage";
    const string MaterialFolder = "Assets/StudentWork/Materials";

    [MenuItem("DigiPhant/Shokunin/Build kitchen stage")]
    public static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("Shokunin: no scene is open.");
            return;
        }

        var existing = GameObject.Find(RootName);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        // Flat, saturated palette. Almost nothing is metallic, because shiny
        // surfaces read as grey under the scene light and kill the toy look.
        var floorLight = Material("Kitchen Floor Light", new Color(0.95f, 0.91f, 0.82f));
        var floorDark = Material("Kitchen Floor Dark", new Color(0.46f, 0.68f, 0.66f));
        var wall = Material("Kitchen Wall", new Color(0.63f, 0.81f, 0.75f));
        var wallTile = Material("Kitchen Wall Tile", new Color(0.96f, 0.95f, 0.91f));
        var wood = Material("Kitchen Wood", new Color(0.82f, 0.56f, 0.30f));
        var woodDark = Material("Kitchen Wood Dark", new Color(0.60f, 0.38f, 0.20f));
        var top = Material("Kitchen Top", new Color(0.97f, 0.96f, 0.92f));
        var metal = Material("Kitchen Metal", new Color(0.80f, 0.82f, 0.85f), 0.3f, 0.5f);
        var dark = Material("Kitchen Dark", new Color(0.24f, 0.25f, 0.28f));
        var red = Material("Kitchen Red", new Color(0.86f, 0.30f, 0.26f));
        var yellow = Material("Kitchen Yellow", new Color(0.97f, 0.76f, 0.24f));
        var green = Material("Kitchen Green", new Color(0.45f, 0.71f, 0.34f));
        var blue = Material("Kitchen Blue", new Color(0.30f, 0.56f, 0.80f));
        var mouse = Material("Mouse Grey", new Color(0.70f, 0.70f, 0.73f));
        var bird = Material("Bird Teal", new Color(0.16f, 0.38f, 0.42f));

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build kitchen stage");
        root.transform.position = Vector3.zero;

        HideGroundPlane();
        BuildRoom(root.transform, floorLight, floorDark, wall, wallTile, woodDark);
        BuildCounter(root.transform, wood, woodDark, top, metal, dark, red, yellow, green, blue);
        BuildSideProps(root.transform, wood, woodDark, metal, dark, red, yellow, green, blue, top);
        BuildPerformers(root.transform, wood, mouse, bird, dark);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Shokunin: kitchen stage built. Nothing is animated yet. " +
                  "Save the scene to keep it, and move the root object if it sits wrong against the elephant.");
    }

    /// <summary>
    /// Points the camera straight at the elephant and turns the kitchen so the
    /// counter is parallel to the screen. The result is a flat, side-on view
    /// where left and right on screen match left and right of the performer.
    /// </summary>
    [MenuItem("DigiPhant/Shokunin/Face the kitchen to the camera")]
    public static void FaceCamera() => FaceCamera(false);

    /// <summary>
    /// Same view from the opposite side. The rig's forward axis does not always
    /// match the side the elephant visually faces, so this is the way out when
    /// the kitchen ends up between the camera and the elephant.
    /// </summary>
    [MenuItem("DigiPhant/Shokunin/Face the kitchen to the camera (other side)")]
    public static void FaceCameraFlipped() => FaceCamera(true);

    static void FaceCamera(bool flip)
    {
        var elephant = FindElephantRoot();
        if (elephant == null)
        {
            Debug.LogError("Shokunin: the elephant could not be found in the scene.");
            return;
        }
        var camera = Camera.main;
        if (camera == null)
        {
            Debug.LogError("Shokunin: no camera tagged MainCamera was found.");
            return;
        }

        // The side the camera is already on, so the framing the user set up is
        // kept. Everything else is placed relative to this one direction.
        var toCamera = camera.transform.position - elephant.position;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < 0.0001f) toCamera = Vector3.back;
        toCamera.Normalize();
        if (flip) toCamera = -toCamera;

        // Looking from the camera: the counter first, then the elephant behind
        // it, then the back wall. The set is pushed towards the camera so the
        // elephant ends up on the cooking side of the counter.
        var stage = GameObject.Find(RootName);
        if (stage != null)
        {
            Undo.RecordObject(stage.transform, "Face the kitchen to the camera");
            stage.transform.rotation = Quaternion.LookRotation(-toCamera, Vector3.up);
            var origin = elephant.position + toCamera * CookSideOffset(elephant);
            stage.transform.position = new Vector3(origin.x, 0f, origin.z);
        }

        // Face the elephant at the camera.
        Undo.RecordObject(elephant, "Face the kitchen to the camera");
        elephant.rotation = Quaternion.LookRotation(toCamera, Vector3.up);

        // A fixed spot inside the room. Working the distance out from the size
        // of the elephant pushed the camera through the walls, so the shot is
        // widened with the field of view instead of by stepping back.
        Undo.RecordObject(camera.transform, "Face the kitchen to the camera");
        // Aimed at the counter rather than at the elephant, and narrowed, so
        // the counter runs edge to edge and the floor does not take over the
        // lower half of the screen. The yaw still points straight at the
        // elephant, so the counter stays parallel to the screen.
        // The counter sits at z 3.2 inside the set, and the set's origin is
        // CookSideOffset in front of the elephant, so this lands on the counter
        // itself however long the elephant turns out to be.
        var counterCentre = elephant.position
                          + toCamera * (CookSideOffset(elephant) - 3.2f)
                          + Vector3.up * 2.0f;
        camera.transform.position = counterCentre + toCamera * 8f + Vector3.up * 2.8f;
        camera.transform.LookAt(counterCentre, Vector3.up);
        Undo.RecordObject(camera, "Face the kitchen to the camera");
        camera.fieldOfView = 64f;
        camera.nearClipPlane = 0.1f;

        Debug.Log("Shokunin: the elephant now stands behind the counter facing the camera. " +
                  "Save the scene to keep this view. If it faces away, use the 'other side' menu item.");
    }

    /// <summary>
    /// How far behind the counter the elephant stands. The counter spans z 2.2
    /// to 4.2, so the elephant's own length is added to the far edge to keep
    /// its body out of the cupboards.
    /// </summary>
    static float CookSideOffset(Transform elephant)
    {
        var length = 0f;
        foreach (var r in elephant.GetComponentsInChildren<Renderer>())
            length = Mathf.Max(length, Mathf.Max(r.bounds.size.x, r.bounds.size.z));
        return 4.2f + Mathf.Max(1.5f, length * 0.6f);
    }

    /// <summary>Height of the elephant in world units, used to frame the shot.</summary>
    static float ElephantSize(Transform elephant)
    {
        var size = 0f;
        foreach (var r in elephant.GetComponentsInChildren<Renderer>())
            size = Mathf.Max(size, r.bounds.size.y);
        return size > 0.01f ? size : 3f;
    }

    /// <summary>The object the locomotion script moves, which is the elephant.</summary>
    static Transform FindElephantRoot()
    {
        foreach (var l in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (l == null || l.GetType().Name != "DigiPhantLocomotion") continue;
            var field = l.GetType().GetField("travelRoot");
            if (field != null && field.GetValue(l) is Transform t && t != null) return t;
            return l.transform;
        }
        SkinnedMeshRenderer best = null;
        var bestSize = 0f;
        foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            var size = r.bounds.size.magnitude;
            if (size > bestSize) { bestSize = size; best = r; }
        }
        return best != null ? best.transform : null;
    }

    /// <summary>
    /// Hides the savannah ground plane without removing it. Its mesh collider
    /// is what the elephant walks on, so only the renderer is switched off.
    /// Turn it back on from the Inspector when the savannah course is needed.
    /// </summary>
    static void HideGroundPlane()
    {
        var stage = GameObject.Find("Stage");
        if (stage == null) return;
        var renderer = stage.GetComponent<MeshRenderer>();
        if (renderer == null || !renderer.enabled) return;
        Undo.RecordObject(renderer, "Hide ground plane");
        renderer.enabled = false;
        Debug.Log("Shokunin: the savannah ground plane is now hidden. " +
                  "Its collider still holds the elephant up. Tick Mesh Renderer on 'Stage' to bring it back.");
    }

    // ---------------------------------------------------------------- room

    /// <summary>
    /// Floor, walls and skirting. The negative z side is left open so the game
    /// camera can look into the room.
    /// </summary>
    static void BuildRoom(Transform parent, Material light, Material darkTile,
                          Material wall, Material tile, Material skirting)
    {
        var room = Group("Room", parent, Vector3.zero);

        // Chequered floor, built from 2 by 2 tiles.
        var floor = Group("Floor", room.transform, Vector3.zero);
        const int columns = 20;
        const int rows = 15;
        const float tileSize = 2f;
        for (int x = 0; x < columns; x++)
        {
            for (int z = 0; z < rows; z++)
            {
                var px = (x - (columns - 1) * 0.5f) * tileSize;
                var pz = (z - (rows - 1) * 0.5f) * tileSize + 1.5f;
                var material = ((x + z) % 2 == 0) ? light : darkTile;
                // The top of each tile sits 10cm above the savannah ground
                // plane. Any closer and the two surfaces fight for the same
                // pixels, and the pattern flickers as the camera moves.
                Box($"Tile {x}_{z}", floor.transform, new Vector3(px, 0.05f, pz),
                    new Vector3(tileSize, 0.1f, tileSize), material);
            }
        }

        Box("Back Wall", room.transform, new Vector3(0f, 5.0f, 10.4f), new Vector3(24f, 10f, 0.3f), wall);
        Box("Side Wall Left", room.transform, new Vector3(-12f, 5.0f, 1.5f), new Vector3(0.3f, 10f, 26f), wall);
        Box("Side Wall Right", room.transform, new Vector3(12f, 5.0f, 1.5f), new Vector3(0.3f, 10f, 26f), wall);

        // White tile band along the lower part of the walls.
        Box("Tile Band Back", room.transform, new Vector3(0f, 1.6f, 10.22f), new Vector3(23.6f, 3.2f, 0.1f), tile);
        Box("Tile Band Left", room.transform, new Vector3(-11.82f, 1.6f, 1.5f), new Vector3(0.1f, 3.2f, 25.6f), tile);
        Box("Tile Band Right", room.transform, new Vector3(11.82f, 1.6f, 1.5f), new Vector3(0.1f, 3.2f, 25.6f), tile);

        // Dark skirting so the wall does not melt into the floor.
        Box("Skirting Back", room.transform, new Vector3(0f, 0.15f, 10.18f), new Vector3(23.6f, 0.3f, 0.16f), skirting);
        Box("Skirting Left", room.transform, new Vector3(-11.78f, 0.15f, 1.5f), new Vector3(0.16f, 0.3f, 25.6f), skirting);
        Box("Skirting Right", room.transform, new Vector3(11.78f, 0.15f, 1.5f), new Vector3(0.16f, 0.3f, 25.6f), skirting);
    }

    // ------------------------------------------------------------- counter

    /// <summary>
    /// The counter the elephant works behind, with the three work stations on
    /// top of it: cooking, chopping and serving.
    /// </summary>
    static void BuildCounter(Transform parent, Material wood, Material woodDark, Material top,
                             Material metal, Material dark, Material red, Material yellow,
                             Material green, Material blue)
    {
        var counter = Group("Counter", parent, new Vector3(0f, 0f, 3.2f));
        Box("Counter Body", counter.transform, new Vector3(0f, 0.9f, 0f), new Vector3(10f, 1.8f, 2.0f), wood);
        Box("Counter Top", counter.transform, new Vector3(0f, 1.85f, 0f), new Vector3(10.4f, 0.12f, 2.2f), top);

        // Coloured cupboard doors on the customer side of the counter.
        var doors = Group("Counter Doors", counter.transform, new Vector3(0f, 0.9f, 1.02f));
        Box("Door 1", doors.transform, new Vector3(-3.6f, 0f, 0f), new Vector3(2.0f, 1.3f, 0.08f), red);
        Box("Door 2", doors.transform, new Vector3(-1.2f, 0f, 0f), new Vector3(2.0f, 1.3f, 0.08f), yellow);
        Box("Door 3", doors.transform, new Vector3(1.2f, 0f, 0f), new Vector3(2.0f, 1.3f, 0.08f), blue);
        Box("Door 4", doors.transform, new Vector3(3.6f, 0f, 0f), new Vector3(2.0f, 1.3f, 0.08f), green);

        // Cooking station: two burners, a pot and a pan.
        var cooking = Group("Cooking Station", counter.transform, new Vector3(-3.2f, 1.91f, 0f));
        Box("Hob Plate", cooking.transform, new Vector3(0f, 0.03f, 0f), new Vector3(2.8f, 0.08f, 1.5f), dark);
        Cylinder("Burner Left", cooking.transform, new Vector3(-0.7f, 0.08f, 0f), new Vector3(0.9f, 0.02f, 0.9f), metal);
        Cylinder("Burner Right", cooking.transform, new Vector3(0.7f, 0.08f, 0f), new Vector3(0.9f, 0.02f, 0.9f), metal);

        var pot = Group("Soup Pot", cooking.transform, new Vector3(-0.7f, 0.1f, 0f));
        Cylinder("Pot Body", pot.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.9f, 0.22f, 0.9f), red);
        Cylinder("Pot Soup", pot.transform, new Vector3(0f, 0.44f, 0f), new Vector3(0.78f, 0.02f, 0.78f), yellow);
        Box("Pot Handle Left", pot.transform, new Vector3(-0.52f, 0.3f, 0f), new Vector3(0.18f, 0.08f, 0.1f), dark);
        Box("Pot Handle Right", pot.transform, new Vector3(0.52f, 0.3f, 0f), new Vector3(0.18f, 0.08f, 0.1f), dark);

        var pan = Group("Frying Pan", cooking.transform, new Vector3(0.7f, 0.1f, 0f));
        Cylinder("Pan Body", pan.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.95f, 0.07f, 0.95f), dark);
        Box("Pan Handle", pan.transform, new Vector3(0f, 0.1f, -0.85f), new Vector3(0.12f, 0.07f, 0.9f), woodDark);

        // Chopping station: board, knife and vegetables.
        var chopping = Group("Chopping Station", counter.transform, new Vector3(-0.2f, 1.91f, 0f));
        Box("Cutting Board", chopping.transform, new Vector3(0f, 0.05f, 0f), new Vector3(1.8f, 0.1f, 1.2f), woodDark);
        var knife = Group("Knife", chopping.transform, new Vector3(-0.55f, 0.14f, 0.2f));
        knife.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
        Box("Knife Blade", knife.transform, Vector3.zero, new Vector3(0.1f, 0.03f, 0.8f), metal);
        Box("Knife Handle", knife.transform, new Vector3(0f, 0f, -0.55f), new Vector3(0.13f, 0.11f, 0.35f), dark);
        Sphere("Tomato", chopping.transform, new Vector3(0.35f, 0.22f, 0.25f), new Vector3(0.34f, 0.32f, 0.34f), red);
        Sphere("Cabbage", chopping.transform, new Vector3(0.62f, 0.25f, -0.2f), new Vector3(0.42f, 0.4f, 0.42f), green);
        Cylinder("Carrot", chopping.transform, new Vector3(0.1f, 0.14f, -0.35f), new Vector3(0.16f, 0.26f, 0.16f), yellow);

        // Serving side: plates and the trays the food is handed over on.
        var serving = Group("Serving Station", counter.transform, new Vector3(3.2f, 1.91f, 0f));
        Box("Serving Tray A", serving.transform, new Vector3(-0.95f, 0.05f, 0f), new Vector3(1.6f, 0.1f, 1.2f), metal);
        Box("Serving Tray B", serving.transform, new Vector3(0.95f, 0.05f, 0f), new Vector3(1.6f, 0.1f, 1.2f), metal);
        var plates = Group("Plate Stack", serving.transform, new Vector3(-0.95f, 0.1f, 0f));
        Cylinder("Plate 1", plates.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.9f, 0.03f, 0.9f), top);
        Cylinder("Plate 2", plates.transform, new Vector3(0f, 0.11f, 0f), new Vector3(0.9f, 0.03f, 0.9f), top);
        Cylinder("Plate 3", plates.transform, new Vector3(0f, 0.18f, 0f), new Vector3(0.9f, 0.03f, 0.9f), top);

    }

    // ---------------------------------------------------------- side props

    /// <summary>
    /// Everything that is not the counter: sink, shelf, hanging pots, crates
    /// of vegetables, bin, lamps and the fire extinguisher.
    /// </summary>
    static void BuildSideProps(Transform parent, Material wood, Material woodDark, Material metal,
                               Material dark, Material red, Material yellow, Material green,
                               Material blue, Material top)
    {
        // Sink unit against the back wall, on the left.
        var sink = Group("Sink Unit", parent, new Vector3(-7.5f, 0f, 9.2f));
        Box("Sink Body", sink.transform, new Vector3(0f, 0.9f, 0f), new Vector3(4.4f, 1.8f, 1.6f), woodDark);
        Box("Sink Top", sink.transform, new Vector3(0f, 1.85f, 0f), new Vector3(4.6f, 0.12f, 1.8f), metal);
        Box("Sink Basin", sink.transform, new Vector3(0f, 1.78f, 0f), new Vector3(2.4f, 0.2f, 1.1f), dark);
        Cylinder("Tap Body", sink.transform, new Vector3(0f, 2.2f, 0.6f), new Vector3(0.12f, 0.4f, 0.12f), metal);
        Box("Tap Spout", sink.transform, new Vector3(0f, 2.55f, 0.35f), new Vector3(0.1f, 0.1f, 0.6f), metal);

        // Open shelf on the back wall, with pots on it.
        var shelf = Group("Shelf", parent, new Vector3(2.0f, 4.3f, 9.9f));
        Box("Shelf Board", shelf.transform, Vector3.zero, new Vector3(10f, 0.16f, 1.0f), wood);
        Box("Shelf Bracket Left", shelf.transform, new Vector3(-4.2f, -0.3f, 0.2f), new Vector3(0.14f, 0.5f, 0.5f), woodDark);
        Box("Shelf Bracket Right", shelf.transform, new Vector3(4.2f, -0.3f, 0.2f), new Vector3(0.14f, 0.5f, 0.5f), woodDark);
        Cylinder("Jar A", shelf.transform, new Vector3(-3.2f, 0.36f, 0f), new Vector3(0.7f, 0.28f, 0.7f), yellow);
        Cylinder("Jar B", shelf.transform, new Vector3(-1.8f, 0.32f, 0f), new Vector3(0.6f, 0.24f, 0.6f), green);
        Cylinder("Jar C", shelf.transform, new Vector3(1.6f, 0.4f, 0f), new Vector3(0.75f, 0.32f, 0.75f), blue);
        Cylinder("Jar D", shelf.transform, new Vector3(3.4f, 0.3f, 0f), new Vector3(0.6f, 0.22f, 0.6f), red);

        // Pots hanging over the counter.
        var rack = Group("Pot Rack", parent, new Vector3(-3.2f, 4.6f, 3.2f));
        var bar = Cylinder("Rack Bar", rack.transform, Vector3.zero, new Vector3(0.08f, 2.6f, 0.08f), metal);
        bar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        HangingPot("Hanging Pot A", rack.transform, new Vector3(-1.6f, -0.5f, 0f), metal, dark);
        HangingPot("Hanging Pot B", rack.transform, new Vector3(0f, -0.5f, 0f), red, dark);
        HangingPot("Hanging Pot C", rack.transform, new Vector3(1.6f, -0.5f, 0f), blue, dark);

        // Crates of vegetables on the floor, left of the counter.
        Crate("Crate A", parent, new Vector3(-9.4f, 0f, 5.4f), wood, woodDark, green, red);
        Crate("Crate B", parent, new Vector3(-9.4f, 0f, 3.4f), wood, woodDark, yellow, green);

        // Bin on the right.
        var bin = Group("Bin", parent, new Vector3(9.2f, 0f, 8.4f));
        Cylinder("Bin Body", bin.transform, new Vector3(0f, 0.6f, 0f), new Vector3(1.3f, 0.6f, 1.3f), green);
        Cylinder("Bin Lid", bin.transform, new Vector3(0f, 1.24f, 0f), new Vector3(1.4f, 0.06f, 1.4f), dark);

        // Hanging lamps.
        Lamp("Lamp Left", parent, new Vector3(-4.0f, 0f, 2.0f), metal, yellow);
        Lamp("Lamp Right", parent, new Vector3(4.0f, 0f, 2.0f), metal, yellow);

        // Menu board on the back wall, above the counter. The middle is left
        // fairly empty, because the score and other UI go there later.
        var menu = Group("Menu Board", parent, new Vector3(-6.6f, 4.4f, 10.1f));
        Box("Board", menu.transform, Vector3.zero, new Vector3(4.6f, 2.6f, 0.12f), dark);
        Box("Board Frame", menu.transform, new Vector3(0f, 0f, 0.02f), new Vector3(4.9f, 2.9f, 0.08f), wood);
        Box("Dish Card 1", menu.transform, new Vector3(-1.2f, 0.7f, -0.08f), new Vector3(1.6f, 0.5f, 0.02f), yellow);
        Box("Dish Card 2", menu.transform, new Vector3(1.0f, 0.7f, -0.08f), new Vector3(1.4f, 0.5f, 0.02f), red);
        Box("Dish Card 3", menu.transform, new Vector3(-1.0f, -0.1f, -0.08f), new Vector3(1.4f, 0.5f, 0.02f), green);
        Box("Dish Card 4", menu.transform, new Vector3(1.2f, -0.1f, -0.08f), new Vector3(1.6f, 0.5f, 0.02f), blue);
        Box("Dish Card 5", menu.transform, new Vector3(-0.6f, -0.9f, -0.08f), new Vector3(1.8f, 0.5f, 0.02f), top);

        // Clock, so the kitchen reads as a service with a time pressure.
        var clock = Group("Wall Clock", parent, new Vector3(7.4f, 5.0f, 10.1f));
        Cylinder("Clock Rim", clock.transform, Vector3.zero, new Vector3(1.5f, 0.08f, 1.5f), dark);
        clock.transform.GetChild(0).localRotation = Quaternion.Euler(90f, 0f, 0f);
        Cylinder("Clock Face", clock.transform, new Vector3(0f, 0f, -0.1f), new Vector3(1.3f, 0.06f, 1.3f), top);
        clock.transform.GetChild(1).localRotation = Quaternion.Euler(90f, 0f, 0f);
        Box("Clock Hand Hour", clock.transform, new Vector3(0f, 0.2f, -0.18f), new Vector3(0.08f, 0.4f, 0.02f), dark);
        Box("Clock Hand Minute", clock.transform, new Vector3(0.25f, 0f, -0.18f), new Vector3(0.5f, 0.07f, 0.02f), red);

        // Utensils hanging on a rail on the back wall.
        var rail = Group("Utensil Rail", parent, new Vector3(2.0f, 3.1f, 10.05f));
        var bar2 = Cylinder("Rail Bar", rail.transform, Vector3.zero, new Vector3(0.07f, 2.4f, 0.07f), metal);
        bar2.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Box("Spatula", rail.transform, new Vector3(-1.4f, -0.7f, 0f), new Vector3(0.4f, 1.4f, 0.06f), metal);
        Box("Ladle Handle", rail.transform, new Vector3(0f, -0.7f, 0f), new Vector3(0.12f, 1.4f, 0.06f), dark);
        Sphere("Ladle Cup", rail.transform, new Vector3(0f, -1.5f, 0f), new Vector3(0.45f, 0.35f, 0.3f), metal);
        Box("Whisk", rail.transform, new Vector3(1.4f, -0.7f, 0f), new Vector3(0.3f, 1.4f, 0.06f), metal);

        // Fire extinguisher on the right wall, because this is a kitchen run
        // by an elephant.
        var fire = Group("Fire Extinguisher", parent, new Vector3(11.5f, 0f, 6.0f));
        Cylinder("Extinguisher Body", fire.transform, new Vector3(0f, 1.4f, 0f), new Vector3(0.45f, 0.55f, 0.45f), red);
        Cylinder("Extinguisher Neck", fire.transform, new Vector3(0f, 2.02f, 0f), new Vector3(0.16f, 0.1f, 0.16f), dark);
    }

    // -------------------------------------------------------- performers

    /// <summary>
    /// The chair, the pests and the markers the behaviour will be attached to.
    /// </summary>
    static void BuildPerformers(Transform parent, Material wood, Material mouse, Material bird, Material dark)
    {
        var chair = Group("Chair", parent, new Vector3(-6.0f, 0f, 1.6f));
        chair.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
        Box("Chair Seat", chair.transform, new Vector3(0f, 1.0f, 0f), new Vector3(1.4f, 0.12f, 1.4f), wood);
        Box("Chair Back", chair.transform, new Vector3(0f, 1.7f, -0.64f), new Vector3(1.4f, 1.3f, 0.12f), wood);
        Box("Chair Leg FL", chair.transform, new Vector3(-0.6f, 0.5f, 0.6f), new Vector3(0.12f, 1.0f, 0.12f), wood);
        Box("Chair Leg FR", chair.transform, new Vector3(0.6f, 0.5f, 0.6f), new Vector3(0.12f, 1.0f, 0.12f), wood);
        Box("Chair Leg BL", chair.transform, new Vector3(-0.6f, 0.5f, -0.6f), new Vector3(0.12f, 1.0f, 0.12f), wood);
        Box("Chair Leg BR", chair.transform, new Vector3(0.6f, 0.5f, -0.6f), new Vector3(0.12f, 1.0f, 0.12f), wood);

        var mice = Group("Mice", parent, new Vector3(0f, 0f, 1.2f));
        Mouse("Mouse 1", mice.transform, new Vector3(-1.8f, 0f, -0.4f), mouse, dark);
        Mouse("Mouse 2", mice.transform, new Vector3(0.4f, 0f, 0.3f), mouse, dark);
        Mouse("Mouse 3", mice.transform, new Vector3(2.2f, 0f, -0.2f), mouse, dark);

        var spawns = Group("Mouse Spawn Points", parent, Vector3.zero);
        Marker("Spawn Left", spawns.transform, new Vector3(-9f, 0f, 1.0f));
        Marker("Spawn Centre", spawns.transform, new Vector3(0f, 0f, -3.0f));
        Marker("Spawn Right", spawns.transform, new Vector3(9f, 0f, 1.0f));

        var birdRoot = Group("Bird", parent, new Vector3(7.4f, 0f, 1.6f));
        birdRoot.transform.localRotation = Quaternion.Euler(0f, -40f, 0f);
        Sphere("Bird Body", birdRoot.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.9f, 0.8f, 1.1f), bird);
        Sphere("Bird Head", birdRoot.transform, new Vector3(0f, 1.1f, 0.35f), new Vector3(0.5f, 0.5f, 0.5f), bird);
        Box("Bird Leg Left", birdRoot.transform, new Vector3(-0.18f, 0.1f, 0f), new Vector3(0.08f, 0.2f, 0.08f), dark);
        Box("Bird Leg Right", birdRoot.transform, new Vector3(0.18f, 0.1f, 0f), new Vector3(0.08f, 0.2f, 0.08f), dark);

        var customers = Group("Customer Spots", parent, new Vector3(0f, 0f, -2.0f));
        Marker("Customer A", customers.transform, new Vector3(-2.0f, 0f, 0f));
        Marker("Customer B", customers.transform, new Vector3(2.0f, 0f, 0f));
    }

    // ----------------------------------------------------------- builders

    static void HangingPot(string name, Transform parent, Vector3 localPosition, Material body, Material handle)
    {
        var go = Group(name, parent, localPosition);
        Cylinder("Hook", go.transform, new Vector3(0f, 0.3f, 0f), new Vector3(0.05f, 0.3f, 0.05f), handle);
        Cylinder("Body", go.transform, Vector3.zero, new Vector3(0.7f, 0.22f, 0.7f), body);
    }

    static void Crate(string name, Transform parent, Vector3 localPosition,
                      Material wood, Material woodDark, Material produceA, Material produceB)
    {
        var go = Group(name, parent, localPosition);
        Box("Crate Body", go.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.8f, 0.9f, 1.8f), wood);
        Box("Crate Rim", go.transform, new Vector3(0f, 0.92f, 0f), new Vector3(1.9f, 0.1f, 1.9f), woodDark);
        Sphere("Produce 1", go.transform, new Vector3(-0.35f, 1.1f, 0.2f), new Vector3(0.5f, 0.5f, 0.5f), produceA);
        Sphere("Produce 2", go.transform, new Vector3(0.3f, 1.08f, -0.25f), new Vector3(0.45f, 0.45f, 0.45f), produceB);
        Sphere("Produce 3", go.transform, new Vector3(0.1f, 1.12f, 0.45f), new Vector3(0.4f, 0.4f, 0.4f), produceA);
    }

    static void Lamp(string name, Transform parent, Vector3 localPosition, Material cord, Material shade)
    {
        var go = Group(name, parent, localPosition);
        Cylinder("Cord", go.transform, new Vector3(0f, 5.4f, 0f), new Vector3(0.05f, 0.6f, 0.05f), cord);
        Cylinder("Shade", go.transform, new Vector3(0f, 4.7f, 0f), new Vector3(1.3f, 0.35f, 1.3f), shade);
    }

    static void Mouse(string name, Transform parent, Vector3 localPosition, Material material, Material dark)
    {
        var go = Group(name, parent, localPosition);
        Sphere("Body", go.transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.34f, 0.26f, 0.5f), material);
        Sphere("Head", go.transform, new Vector3(0f, 0.2f, 0.26f), new Vector3(0.22f, 0.2f, 0.22f), material);
        Sphere("Ear Left", go.transform, new Vector3(-0.1f, 0.3f, 0.24f), new Vector3(0.16f, 0.16f, 0.04f), material);
        Sphere("Ear Right", go.transform, new Vector3(0.1f, 0.3f, 0.24f), new Vector3(0.16f, 0.16f, 0.04f), material);
        Sphere("Nose", go.transform, new Vector3(0f, 0.17f, 0.38f), new Vector3(0.07f, 0.07f, 0.07f), dark);
    }

    // ------------------------------------------------------------ helpers

    static GameObject Group(string name, Transform parent, Vector3 localPosition)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go;
    }

    static GameObject Marker(string name, Transform parent, Vector3 localPosition)
    {
        return Group(name, parent, localPosition);
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent,
                                Vector3 localPosition, Vector3 localScale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
        return go;
    }

    static GameObject Box(string name, Transform parent, Vector3 p, Vector3 s, Material m)
    {
        return Primitive(PrimitiveType.Cube, name, parent, p, s, m);
    }

    static GameObject Sphere(string name, Transform parent, Vector3 p, Vector3 s, Material m)
    {
        return Primitive(PrimitiveType.Sphere, name, parent, p, s, m);
    }

    static GameObject Cylinder(string name, Transform parent, Vector3 p, Vector3 s, Material m)
    {
        return Primitive(PrimitiveType.Cylinder, name, parent, p, s, m);
    }

    /// <summary>
    /// Reuses a material asset if it is already there, so rebuilding the stage
    /// does not fill the project with copies.
    /// </summary>
    static Material Material(string name, Color colour, float metallic = 0f, float smoothness = 0.2f)
    {
        Directory.CreateDirectory(MaterialFolder);
        var path = $"{MaterialFolder}/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { name = name };

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
        if (material.HasProperty("_Color")) material.SetColor("_Color", colour);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);

        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
}
