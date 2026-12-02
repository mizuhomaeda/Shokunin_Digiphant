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
    const string TextureFolder = "Assets/StudentWork/Textures";
    const string CeilingFrameName = "Ceiling Frame";

    /// <summary>
    /// Refuses to run while the game is playing, and says why.
    ///
    /// Unity throws every scene edit away when play stops, so a menu command
    /// run during play looks as though it worked and then takes the whole
    /// kitchen with it when the game is stopped. Worse, this command reads
    /// where the camera is to decide which way the kitchen should face, and
    /// during play the camera has been moved by the camera rig, so the kitchen
    /// came out turned at an angle.
    /// </summary>
    static bool NotWhilePlaying(string what)
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) return true;

        Debug.LogWarning("Shokunin: " + what + " cannot be run while the game is "
                       + "playing. Press Play to stop first, then run it again. "
                       + "Anything changed during play is thrown away when play stops.");
        return false;
    }

    [MenuItem("DigiPhant/Shokunin/Build kitchen stage", false, 0)]
    public static void Build()
    {
        if (!NotWhilePlaying("Build kitchen stage")) return;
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

        // The counter is the brightest thing in the room, and the room is dark.
        //
        // Both of those are the same decision and the references make it in
        // one move: an almost white hinoki counter standing in a room whose
        // walls and floor are nearly black. The counter is not lit brighter
        // than the walls so much as made of something paler than them.
        //
        // This matters more than any lamp setting. A room built out of pale
        // surfaces cannot be made to look dim by turning the lights down: the
        // counter goes down with everything else, and the one surface the
        // players have to read goes with it. Dark walls let the lamps over the
        // counter stay bright while the room around them falls away, which is
        // also what makes the corners dark without a vignette painted over the
        // picture.
        var floorLight = Material("Kitchen Floor Light", new Color(0.14f, 0.13f, 0.12f));
        var floorDark = Material("Kitchen Floor Dark", new Color(0.11f, 0.10f, 0.10f));
        var wall = Material("Kitchen Wall", new Color(0.19f, 0.17f, 0.16f));
        var wallTile = Material("Kitchen Wall Tile", new Color(0.22f, 0.20f, 0.18f));
        var wood = Material("Kitchen Wood", new Color(0.93f, 0.86f, 0.71f));
        var woodDark = Material("Kitchen Wood Dark", new Color(0.84f, 0.74f, 0.57f));
        var top = Material("Kitchen Top", new Color(0.95f, 0.91f, 0.80f));
        // The one mid tone, so the wall is not a single flat black field. In
        // the references this is the band of timber that runs along the wall
        // at counter height.
        var wainscot = Material("Kitchen Wainscot", new Color(0.33f, 0.28f, 0.23f));
        var frame = Material("Kitchen Frame", new Color(0.86f, 0.80f, 0.68f));

        // Paper and plaster that are lit from behind. Emission is what makes a
        // shoji read as a window rather than as a pale wall.
        var glow = Glowing("Kitchen Glow", new Color(0.99f, 0.95f, 0.85f), 0.55f);
        var metal = Material("Kitchen Metal", new Color(0.62f, 0.63f, 0.65f), 0.3f, 0.5f);
        var dark = Material("Kitchen Dark", new Color(0.12f, 0.12f, 0.13f));
        var red = Material("Kitchen Red", new Color(0.63f, 0.18f, 0.18f));
        var yellow = Material("Kitchen Yellow", new Color(0.86f, 0.78f, 0.58f));
        var green = Material("Kitchen Green", new Color(0.33f, 0.40f, 0.28f));
        var blue = Material("Kitchen Blue", new Color(0.13f, 0.22f, 0.40f));
        var mouse = Material("Mouse Grey", new Color(0.70f, 0.70f, 0.73f));
        var bird = Material("Bird Teal", new Color(0.16f, 0.38f, 0.42f));

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build kitchen stage");
        root.transform.position = Vector3.zero;

        HideGroundPlane();
        BuildLighting(root.transform);
        BuildRoom(root.transform, floorLight, floorDark, wall, wallTile, woodDark, wainscot);
        BuildCeilingFrame(root.transform, frame, glow);
        BuildCounter(root.transform, wood, woodDark, top, metal, dark, red, yellow, green, blue);
        BuildSideProps(root.transform, wood, woodDark, metal, dark, red, yellow, green, blue, top, glow);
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
    [MenuItem("DigiPhant/Shokunin/Face the kitchen to the camera", false, 1)]
    public static void FaceCamera() => FaceCamera(false);

    /// <summary>
    /// Same view from the opposite side. The rig's forward axis does not always
    /// match the side the elephant visually faces, so this is the way out when
    /// the kitchen ends up between the camera and the elephant.
    /// </summary>
    [MenuItem("DigiPhant/Shokunin/Face the kitchen to the camera (other side)", false, 2)]
    public static void FaceCameraFlipped() => FaceCamera(true);

    static void FaceCamera(bool flip)
    {
        if (!NotWhilePlaying("Face the kitchen to the camera")) return;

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

        // Which side of the elephant the camera is on, snapped to the nearest
        // of the four square directions.
        //
        // It used to use the direction exactly as it found it, and the counter
        // then came out at whatever angle the camera happened to be sitting at.
        // This game is about lining something up left and right, so a counter
        // at an angle makes left and right lie. Snapping keeps whichever side
        // the user is viewing from and throws the angle away, which also means
        // running this command twice gives the same framing both times.
        var toCamera = camera.transform.position - elephant.position;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < 0.0001f) toCamera = Vector3.back;

        toCamera = Mathf.Abs(toCamera.x) > Mathf.Abs(toCamera.z)
                 ? new Vector3(Mathf.Sign(toCamera.x), 0f, 0f)
                 : new Vector3(0f, 0f, Mathf.Sign(toCamera.z));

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
        camera.transform.position = counterCentre + toCamera * 5.4f + Vector3.up * 2.2f;
        camera.transform.LookAt(counterCentre, Vector3.up);
        Undo.RecordObject(camera, "Face the kitchen to the camera");

        // Was 52, which the team read as standing too far back. Narrowing the
        // view is how this shot gets closer: the camera sits at a fixed spot
        // inside the room, and walking it forward instead would put it through
        // the front edge of the counter. 43 is about twenty percent tighter.
        camera.fieldOfView = 43f;
        camera.nearClipPlane = 0.1f;

        // LookAt above has already thrown away any roll, and the yaw is snapped
        // to the nearest wall, so running this command is the way back from a
        // camera that was dragged to a strange angle by hand. Perspective is
        // forced for the same reason: it is the one camera setting that can be
        // switched by accident and cannot be undone by aiming it again.
        camera.orthographic = false;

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
    /// <summary>
    /// Warm light pooled on the counter, with the back of the room left
    /// darker. An evenly lit room reads as a canteen; a sushi bar is lit
    /// where the work happens and dim everywhere else.
    /// </summary>
    static void BuildLighting(Transform parent)
    {
        var lights = Group("Lighting", parent, Vector3.zero);
        // Warm, not yellow. 0.72 on blue is a strong amber, and with three of
        // these lighting the room plus a warm grade on top the whole kitchen
        // came out looking stained. The lamps are allowed to be warm; the room
        // is not supposed to be a colour.
        var warm = new Color(1f, 0.94f, 0.87f);

        // The room's own light, before any lamp in it. This was left at the
        // default, which fills every surface from the sky evenly and is most
        // of why the kitchen came out bright and flat however the lamps were
        // set. A sushi counter at night has almost none of it. Dropping it to
        // a dark warm trickle is what lets the spotlights below read as
        // spotlights rather than as slightly brighter patches.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        // Darker again, and much closer to grey. This is the light that fills
        // the parts of the room no lamp reaches, and the corners going dark on
        // their own is what replaces the vignette that used to be painted over
        // the picture.
        RenderSettings.ambientLight = new Color(0.075f, 0.070f, 0.066f);

        // One spotlight straight down over each station.
        //
        // These were point lights before, and that is why the room looked
        // evenly lit however the numbers were changed: three point lights
        // 3.7m apart with a 9m reach overlap completely, so there was never
        // a pool of light anywhere, only one flat wash over everything.
        //
        // A spotlight is cut off outside its cone, so each station gets its
        // own circle of light on the counter and the wood between the
        // stations falls away. That is what a sushi bar actually looks like,
        // and it also tells the players where the work is happening.
        for (int i = 0; i < 3; i++)
        {
            var spot = new GameObject("Counter Light " + (i + 1));
            spot.transform.SetParent(lights.transform, false);
            spot.transform.localPosition = new Vector3(-3.7f + i * 3.7f, 5.3f, 0.6f);

            // Straight down. Pointed at an angle the cone comes out as an
            // ellipse stretched across the counter, which reads as a stage
            // light rather than as a lamp over a work surface.
            spot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var light = spot.AddComponent<Light>();
            light.type = LightType.Spot;
            // A shade warmer than the room, so the pool reads as a lamp close
            // over the work rather than as a brighter patch of the same light.
            light.color = new Color(1f, 0.91f, 0.78f);
            light.range = 10f;

            // Tighter than it was, and with the inner angle close to the outer
            // one, which is what gives the pool an edge instead of a long fade.
            // A wide soft cone over a lit room is indistinguishable from no
            // spotlight at all.
            light.spotAngle = 46f;
            light.innerSpotAngle = 30f;
            light.intensity = 5.2f;

            // Shadows on, because the pool only reads as a pool if the things
            // standing in it drop something onto the counter.
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.9f;
        }

        // The warmth of the room, which the spotlights on their own cannot
        // give it.
        //
        // A spotlight is cut off outside its cone, so three of them pointing
        // down at the counter leave the walls, the floor and the elephant
        // itself with almost nothing on them. Replacing the old point lights
        // with spotlights therefore took the warm glow out of the room and
        // left it looking like a default scene. These are the old lights put
        // back at a lower level: they carry the colour of the room, and the
        // spotlights sit on top of them as the bright pools.
        //
        // They are named apart from the counter lights on purpose, because
        // ShokuninStationLights raises and lowers the spotlights by name and
        // must not touch these.
        for (int i = 0; i < 3; i++)
        {
            var glow = new GameObject("Room Warmth " + (i + 1));
            glow.transform.SetParent(lights.transform, false);
            glow.transform.localPosition = new Vector3(-3.7f + i * 3.7f, 4.6f, 3.2f);

            var soft = glow.AddComponent<Light>();
            soft.type = LightType.Point;
            soft.color = warm;
            soft.range = 11f;
            soft.intensity = 1.35f;
            soft.shadows = LightShadows.None;
        }

        // A low wash over the whole counter, so the wood between two pools is
        // dim rather than black. Without it the stations look like three
        // separate tables floating in the dark.
        var wash = new GameObject("Counter Wash");
        wash.transform.SetParent(lights.transform, false);
        wash.transform.localPosition = new Vector3(0f, 4.4f, 1.2f);
        var spread = wash.AddComponent<Light>();
        spread.type = LightType.Point;
        spread.color = new Color(1f, 0.95f, 0.89f);
        spread.range = 22f;
        spread.intensity = 0.18f;
        spread.shadows = LightShadows.None;

        // One dim light at the back, so the shoji glow rather than going
        // black. It is warm as well: a neutral light here was enough on its
        // own to make the back of the room read as daylight while the front
        // read as lamps.
        var back = new GameObject("Back Glow");
        back.transform.SetParent(lights.transform, false);
        back.transform.localPosition = new Vector3(0f, 5.5f, 9.2f);
        var fill = back.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(1f, 0.96f, 0.91f);
        fill.range = 16f;
        // The shoji at the back still has to glow, so this one is cut least.
        fill.intensity = 0.45f;
        fill.shadows = LightShadows.None;
    }

    /// <summary>
    /// The wooden frame that drops out of the ceiling over the counter, with
    /// the lights hidden inside it.
    ///
    /// Every one of the reference rooms does something to the ceiling above
    /// the counter: a dropped box, a lit beam, a run of slats. None of them
    /// has a flat ceiling. It is what tells you the counter is the important
    /// part of the room before you have looked at anything on it.
    ///
    /// Built switched off, and left that way unless somebody asks for it.
    /// With the camera where it is, the frame sits above the top of the shot
    /// and all that reaches the picture is the shadow it throws down the back
    /// wall, which reads as a fault rather than as a beam. It is its own group
    /// so "Ceiling frame on or off" can bring it back without rebuilding the
    /// kitchen, for a wider shot or a different camera height.
    /// </summary>
    static void BuildCeilingFrame(Transform parent, Material frame, Material glow)
    {
        var box = Group(CeilingFrameName, parent, new Vector3(0f, 0f, 3.2f));

        const float Height = 6.1f;     // the underside of the frame
        const float Deep = 0.75f;      // how far it drops
        const float Long = 15f;
        const float Wide = 6.2f;

        // Four sides of a box, open in the middle, so the ceiling shows
        // through and the frame reads as something hung below it.
        Box("Frame Front", box.transform, new Vector3(0f, Height + Deep * 0.5f, -Wide * 0.5f),
            new Vector3(Long, Deep, 0.5f), frame);
        Box("Frame Back", box.transform, new Vector3(0f, Height + Deep * 0.5f, Wide * 0.5f),
            new Vector3(Long, Deep, 0.5f), frame);
        Box("Frame Left", box.transform, new Vector3(-Long * 0.5f, Height + Deep * 0.5f, 0f),
            new Vector3(0.5f, Deep, Wide), frame);
        Box("Frame Right", box.transform, new Vector3(Long * 0.5f, Height + Deep * 0.5f, 0f),
            new Vector3(0.5f, Deep, Wide), frame);

        // The ceiling inside the frame, lit from the frame itself.
        Box("Frame Ceiling", box.transform, new Vector3(0f, Height + Deep, 0f),
            new Vector3(Long - 1f, 0.2f, Wide - 1f), glow);

        // The downlights, as small bright discs in the underside of the frame.
        var lamps = Group("Frame Lamps", box.transform, Vector3.zero);
        for (int i = 0; i < 4; i++)
        {
            Cylinder("Lamp " + (i + 1), lamps.transform,
                     new Vector3(-5.1f + i * 3.4f, Height + 0.02f, -1.4f),
                     new Vector3(0.5f, 0.03f, 0.5f), glow);
        }

        // Off by default. Everything above is still built, so turning it on is
        // one menu command and not a rebuild.
        box.SetActive(false);
    }

    [MenuItem("DigiPhant/Shokunin/Ceiling frame on or off", false, 3)]
    public static void ToggleCeilingFrame()
    {
        if (!NotWhilePlaying("Ceiling frame on or off")) return;

        // Looked up through the stage root rather than with GameObject.Find,
        // which only ever returns active objects. The frame is built switched
        // off, so Find would report it missing and there would be no way back
        // to switching it on.
        var stage = GameObject.Find(RootName);
        var found = stage != null ? stage.transform.Find(CeilingFrameName) : null;
        var box = found != null ? found.gameObject : null;
        if (box == null)
        {
            Debug.LogWarning("Shokunin: there is no ceiling frame in the scene. "
                           + "Run Build kitchen stage first.");
            return;
        }

        Undo.RecordObject(box, "Ceiling frame on or off");
        box.SetActive(!box.activeSelf);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Shokunin: the ceiling frame is now "
                + (box.activeSelf ? "on." : "off."));
    }

    static void BuildRoom(Transform parent, Material light, Material darkTile,
                          Material wall, Material tile, Material skirting, Material wainscot)
    {
        var room = Group("Room", parent, Vector3.zero);

        // Plank floor. The boards run towards the camera, in two close
        // shades, the way a wooden floor in a sushi bar does.
        var floor = Group("Floor", room.transform, Vector3.zero);
        const int columns = 40;
        const float plankWidth = 1f;
        const float plankLength = 30f;
        for (int x = 0; x < columns; x++)
        {
            var px = (x - (columns - 1) * 0.5f) * plankWidth;
            var material = (x % 3 == 0) ? darkTile : light;
            // The top of each plank sits 10cm above the savannah ground
            // plane. Any closer and the two surfaces fight for the same
            // pixels, and the floor flickers as the camera moves.
            Box($"Plank {x}", floor.transform, new Vector3(px, 0.05f, 1.5f),
                new Vector3(plankWidth * 0.96f, 0.1f, plankLength), material);
        }

        Box("Back Wall", room.transform, new Vector3(0f, 5.0f, 10.4f), new Vector3(24f, 10f, 0.3f), wall);
        Box("Side Wall Left", room.transform, new Vector3(-12f, 5.0f, 1.5f), new Vector3(0.3f, 10f, 26f), wall);
        Box("Side Wall Right", room.transform, new Vector3(12f, 5.0f, 1.5f), new Vector3(0.3f, 10f, 26f), wall);

        // The lower part of every wall is panelled in pale boards and the
        // upper part is left as bare plaster. Splitting a wall at about chest
        // height is the plainest thing a Japanese room does, and it stops a
        // big flat wall reading as a blank screen. The capping rail along the
        // top of the panelling is what makes the split deliberate.
        const float DadoTop = 2.3f;

        Box("Dado Back", room.transform, new Vector3(0f, DadoTop * 0.5f, 10.18f),
            new Vector3(23.8f, DadoTop, 0.12f), wainscot);
        Box("Dado Left", room.transform, new Vector3(-11.78f, DadoTop * 0.5f, 1.5f),
            new Vector3(0.12f, DadoTop, 25.8f), wainscot);
        Box("Dado Right", room.transform, new Vector3(11.78f, DadoTop * 0.5f, 1.5f),
            new Vector3(0.12f, DadoTop, 25.8f), wainscot);

        Box("Rail Back", room.transform, new Vector3(0f, DadoTop, 10.14f), new Vector3(23.8f, 0.12f, 0.2f), tile);
        Box("Rail Left", room.transform, new Vector3(-11.74f, DadoTop, 1.5f), new Vector3(0.2f, 0.12f, 25.8f), tile);
        Box("Rail Right", room.transform, new Vector3(11.74f, DadoTop, 1.5f), new Vector3(0.2f, 0.12f, 25.8f), tile);

        // The joints between the boards, as fine shadow lines.
        var joints = Group("Dado Joints", room.transform, Vector3.zero);
        for (int i = 0; i < 24; i++)
        {
            Box($"Joint {i}", joints.transform,
                new Vector3(-11.5f + i * 1f, DadoTop * 0.5f, 10.11f),
                new Vector3(0.04f, DadoTop, 0.06f), tile);
        }

        // A short curtain hanging across the top of the back wall, the way a
        // noren hangs in a doorway.
        var noren = Group("Noren", room.transform, new Vector3(0f, 0f, 10.1f));
        for (int i = 0; i < 5; i++)
        {
            Box($"Noren Panel {i}", noren.transform,
                new Vector3(-4.4f + i * 2.2f, 8.2f, 0f),
                new Vector3(2.1f, 2.2f, 0.08f), skirting);
        }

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
        // Sushi colours. They are made here because only the counter uses them.
        // The two foods that are looked at closely carry a generated picture
        // rather than a flat colour. A cut face of tuna is given a wetter
        // surface than pressed rice, because fish catches the light and rice
        // does not.
        var tuna = Textured("Sushi Tuna", ShokuninFood.Tuna(), 0.52f);
        var rice = Textured("Sushi Rice", ShokuninFood.Rice(), 0.22f);
        var nori = Material("Sushi Dark Wood", new Color(0.13f, 0.22f, 0.18f));
        var wasabi = Material("Sushi Wasabi", new Color(0.56f, 0.76f, 0.33f));
        var bamboo = Material("Sushi Bamboo", new Color(0.88f, 0.78f, 0.50f));

        var counter = Group("Counter", parent, new Vector3(0f, 0f, 3.2f));
        // The counter reaches twice as far towards the camera as it used to.
        // The back edge stays where it was, so the stations and the elephant do
        // not move; the extra depth is all in front of the food, which is the
        // ground the mice have to crawl across to reach it. On the floor they
        // were almost invisible from where the players are standing.
        // Longer than the three stations need, so it runs off both sides of
        // the frame instead of stopping in mid air.
        Box("Counter Body", counter.transform, new Vector3(0f, 0.9f, -1.0f), new Vector3(17f, 1.8f, 4.0f), woodDark);
        Box("Counter Top", counter.transform, new Vector3(0f, 1.85f, -1.1f), new Vector3(17.4f, 0.12f, 4.4f), wood);

        // The three stations sit at these x positions, and the elephant stops
        // in front of each one in this order.
        const float chopX = -3.7f;
        const float rollX = 0f;
        const float plateX = 3.7f;

        // A coloured strip under each station, so a player can tell at a
        // glance which station the elephant is standing at.
        // On the front panel of the counter, which is further forward now.
        var strips = Group("Station Strips", counter.transform, new Vector3(0f, 0.9f, -3.02f));
        var indigo = Material("Sushi Indigo", new Color(0.13f, 0.22f, 0.40f));
        var cloth = Material("Sushi Cloth", new Color(0.33f, 0.45f, 0.52f));
        Box("Strip Chop", strips.transform, new Vector3(chopX, 0f, 0f), new Vector3(3.0f, 1.3f, 0.08f), indigo);
        Box("Strip Roll", strips.transform, new Vector3(rollX, 0f, 0f), new Vector3(3.0f, 1.3f, 0.08f), cloth);
        Box("Strip Plate", strips.transform, new Vector3(plateX, 0f, 0f), new Vector3(3.0f, 1.3f, 0.08f), indigo);

        // Station 1, chop. A block of tuna, a board and a sushi knife.
        var chop = Group("Station Chop", counter.transform, new Vector3(chopX, 1.91f, 0f));
        // Its own grain, a shade deeper than the geta, so the two pieces of
        // wood on the counter do not read as the same plank.
        var boardWood = Textured("Kitchen Board", ShokuninFood.Board(), 0.14f);
        Box("Cutting Board", chop.transform, new Vector3(0f, 0.06f, 0f), new Vector3(2.2f, 0.12f, 1.3f), boardWood);
        Box("Tuna Block", chop.transform, new Vector3(-0.45f, 0.26f, 0.05f), new Vector3(0.9f, 0.28f, 0.6f), tuna);
        // No slices are laid out here any more. The board starts empty, and
        // every slice on it is one the players cut during the round.
        // A yanagiba, the long thin knife used for slicing fish.
        //
        // Two things make this read as a knife rather than as a stick.
        //
        // The blade stands up, spine at the top and cutting edge on the board.
        // The first version lay flat, and a blade lying flat shows the camera
        // nothing but its thickness, so no amount of shaping could have helped
        // it. Standing up, the whole profile faces the camera.
        //
        // The blade is a plate, not a bar: thirteen millimetres thick and a
        // hundred and fifteen tall, so nine times taller than it is thick. It
        // is built as three slabs stacked from the edge up, each thicker than
        // the one below it, which gives the wedge cross section a ground blade
        // has.
        //
        // The last fifth of the length is the tip, cut into six pieces whose
        // tops step down along a quarter circle. Stepping down in a straight
        // line would give the triangular point of a western knife; the curve
        // is what makes the spine sweep down to meet the edge.
        var knife = Group("Knife", chop.transform, new Vector3(0.12f, 0.12f, 0.1f));

        // Turned so the wooden handle is on the elephant's side of the board
        // and the blade points towards the camera.
        knife.transform.localRotation = Quaternion.Euler(0f, 12f, 0f);

        var edge = Material("Kitchen Blade Edge", new Color(0.93f, 0.94f, 0.96f), 0.85f, 0.88f);

        const float BladeHeight = 0.115f;   // spine to edge
        const float StraightEnd = -0.58f;   // where the tip starts
        const float TipEnd = -0.80f;        // the point itself
        const float Heel = 0.22f;           // where the blade meets the collar

        float straightLength = Heel - StraightEnd;
        float straightMiddle = (Heel + StraightEnd) * 0.5f;

        // The three slabs, from the board upwards. Everything is measured from
        // y = 0, which is the surface of the board, so the edge rests on it.
        Box("Blade Edge", knife.transform, new Vector3(0f, 0.011f, straightMiddle),
            new Vector3(0.004f, 0.022f, straightLength), edge);
        Box("Blade Middle", knife.transform, new Vector3(0f, 0.0445f, straightMiddle),
            new Vector3(0.010f, 0.045f, straightLength), metal);
        Box("Blade Spine", knife.transform, new Vector3(0f, 0.091f, straightMiddle),
            new Vector3(0.014f, 0.048f, straightLength), metal);

        // The tip. Each piece keeps its edge on the board and loses height.
        const int TipPieces = 6;
        float tipLength = StraightEnd - TipEnd;
        float tipStep = tipLength / TipPieces;

        for (int i = 0; i < TipPieces; i++)
        {
            // A quarter circle, so the spine falls away slowly at first and
            // steeply at the point.
            float along = (i + 1f) / TipPieces;
            float height = Mathf.Max(0.012f,
                                     BladeHeight * Mathf.Sqrt(1f - along * along));

            float thickness = Mathf.Lerp(0.012f, 0.005f, along);
            float middle = StraightEnd - tipStep * (i + 0.5f);

            // Overlapped slightly, so no gap opens between two pieces.
            Box("Blade Tip " + (i + 1), knife.transform,
                new Vector3(0f, height * 0.5f, middle),
                new Vector3(thickness, height, tipStep * 1.3f), metal);
        }

        // Both laid on their side, because a cylinder stands up by default and
        // the handle runs along the blade.
        var collar = Cylinder("Knife Collar", knife.transform, new Vector3(0f, 0.052f, 0.252f),
                              new Vector3(0.095f, 0.028f, 0.095f), dark);
        collar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // Forty centimetres of handle against a metre of blade. A blade two
        // and a half times the length of its handle is most of what separates
        // a Japanese knife from a western one.
        var grip = Cylinder("Knife Handle", knife.transform, new Vector3(0f, 0.052f, 0.49f),
                            new Vector3(0.085f, 0.20f, 0.085f), woodDark);
        grip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Group("Waste Chop", chop.transform, new Vector3(0f, 0.08f, -0.85f));

        // Station 2, roll. A tub of rice, five pressed rice beds, and wasabi.
        var roll = Group("Station Roll", counter.transform, new Vector3(rollX, 1.91f, 0f));
        // There is no rice tub. The rice is simply always there, as five beds
        // on the counter, and a tub only stood in front of the first one.

        // This is nigiri, not rolls. Five hand pressed fingers of rice stand
        // ready on the counter, and the tuna is laid on top of them one by one.
        var beds = Group("Rice Beds", roll.transform, new Vector3(0.1f, 0.06f, -0.1f));
        for (int i = 0; i < 5; i++)
        {
            var bed = Sphere("Rice Bed " + (i + 1), beds.transform,
                             new Vector3(-0.9f + i * 0.45f, 0.08f, 0f),
                             new Vector3(0.26f, 0.14f, 0.42f), rice);
            bed.transform.localRotation = Quaternion.Euler(0f, 6f, 0f);
        }

        // A Japanese grater: a metal plate tilted up out of a shallow dish,
        // with the ground wasabi collecting at the bottom of it.
        var grater = Group("Grater", roll.transform, new Vector3(1.35f, 0.05f, 0.55f));
        grater.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);
        Box("Grater Dish", grater.transform, new Vector3(0f, 0.05f, -0.28f), new Vector3(0.7f, 0.1f, 0.5f), metal);
        // The grating face carries the teeth, so it reads as something that
        // could actually shred a root rather than a sloped metal tile.
        var teeth = Textured("Kitchen Grater", ShokuninFood.Grater(), 0.45f);
        var plate2 = Box("Grater Plate", grater.transform, new Vector3(0f, 0.26f, 0.2f), new Vector3(0.66f, 0.05f, 0.8f), teeth);
        plate2.transform.localRotation = Quaternion.Euler(-34f, 0f, 0f);
        Box("Grater Handle", grater.transform, new Vector3(0f, 0.5f, 0.52f), new Vector3(0.66f, 0.12f, 0.1f), woodDark);
        Sphere("Ground Wasabi", grater.transform, new Vector3(0f, 0.11f, -0.28f), new Vector3(0.3f, 0.08f, 0.26f), wasabi);
        Group("Waste Roll", roll.transform, new Vector3(0f, 0.08f, -0.85f));

        // Station 3, plate. Plates, a wooden serving tray and soy sauce.
        var plate = Group("Station Plate", counter.transform, new Vector3(plateX, 1.91f, 0f));
        var tray = Group("Serving Tray", plate.transform, new Vector3(0f, 0.06f, 0.05f));
        // Pale blond hinoki. The geta in the reference photographs is almost
        // white; this one was dark brown, which is why it looked like a slab
        // of something rather than a serving board.
        var getaWood = Textured("Kitchen Geta", ShokuninFood.Hinoki(), 0.18f);
        Box("Tray Board", tray.transform, new Vector3(0f, 0.16f, 0f), new Vector3(2.1f, 0.1f, 1.04f), getaWood);
        Box("Tray Foot Left", tray.transform, new Vector3(-0.82f, 0.06f, 0f), new Vector3(0.18f, 0.12f, 0.96f), getaWood);
        Box("Tray Foot Right", tray.transform, new Vector3(0.82f, 0.06f, 0f), new Vector3(0.18f, 0.12f, 0.96f), getaWood);
        Group("Waste Plate", plate.transform, new Vector3(0f, 0.08f, -0.85f));

        // Where the elephant stands for each station. The rules move it from
        // one marker to the next, so nothing here is decoration.
        var stops = Group("Elephant Stops", parent, new Vector3(0f, 0f, 7.4f));
        Marker("Stop Chop", stops.transform, new Vector3(chopX, 0f, 0f));
        Marker("Stop Roll", stops.transform, new Vector3(rollX, 0f, 0f));
        Marker("Stop Plate", stops.transform, new Vector3(plateX, 0f, 0f));
    }

    // ---------------------------------------------------------- side props

    /// <summary>
    /// Everything that is not the counter: sink, shelf, hanging pots, crates
    /// of vegetables, bin, lamps and the fire extinguisher.
    /// </summary>
    /// <summary>
    /// The room behind the sushi counter. Everything a Western kitchen would
    /// have, the sink unit, the hob, the blackboard menu, the clock and the
    /// extinguisher, is gone. What stands here instead is what stands behind
    /// a small Japanese sushi bar: a glass case of fish, a back counter of
    /// plain wood, shoji panels, sake barrels and paper menu strips.
    /// </summary>
    static void BuildSideProps(Transform parent, Material wood, Material woodDark, Material metal,
                               Material dark, Material red, Material yellow, Material green,
                               Material blue, Material top, Material glow)
    {
        var paper = Material("Sushi Paper", new Color(0.97f, 0.95f, 0.88f));
        var indigo = Material("Sushi Indigo", new Color(0.13f, 0.22f, 0.40f));
        var glass = Material("Sushi Glass", new Color(0.86f, 0.93f, 0.95f), 0.1f, 0.85f);
        var fish = Material("Sushi Fish", new Color(0.86f, 0.47f, 0.45f));

        // The glass case of fish that stands on the counter in every sushi
        // bar, set to the far left so it never covers a station.
        var showcase = Group("Neta Case", parent, new Vector3(-7.6f, 0f, 3.2f));
        Box("Case Base", showcase.transform, new Vector3(0f, 0.9f, 0f), new Vector3(4.2f, 1.8f, 2.0f), woodDark);
        Box("Case Bed", showcase.transform, new Vector3(0f, 1.9f, 0f), new Vector3(4.0f, 0.1f, 1.8f), top);
        Box("Case Glass Front", showcase.transform, new Vector3(0f, 2.3f, -0.85f), new Vector3(4.0f, 0.9f, 0.05f), glass);
        Box("Case Glass Back", showcase.transform, new Vector3(0f, 2.3f, 0.85f), new Vector3(4.0f, 0.9f, 0.05f), glass);
        Box("Case Glass Left", showcase.transform, new Vector3(-1.98f, 2.3f, 0f), new Vector3(0.05f, 0.9f, 1.75f), glass);
        Box("Case Glass Right", showcase.transform, new Vector3(1.98f, 2.3f, 0f), new Vector3(0.05f, 0.9f, 1.75f), glass);
        Box("Case Top", showcase.transform, new Vector3(0f, 2.76f, 0f), new Vector3(4.1f, 0.06f, 1.85f), woodDark);
        for (int i = 0; i < 4; i++)
        {
            Box("Block " + (i + 1), showcase.transform,
                new Vector3(-1.4f + i * 0.95f, 2.08f, 0f),
                new Vector3(0.7f, 0.26f, 0.5f), i % 2 == 0 ? fish : top);
        }

        // Plain wooden back counter where the work that is not on show gets
        // done, with a tub and a cloth on it.
        var back = Group("Back Counter", parent, new Vector3(2.5f, 0f, 9.2f));
        Box("Back Counter Body", back.transform, new Vector3(0f, 0.85f, 0f), new Vector3(9f, 1.7f, 1.4f), wood);
        Box("Back Counter Top", back.transform, new Vector3(0f, 1.74f, 0f), new Vector3(9.2f, 0.1f, 1.6f), top);
        Cylinder("Hangiri", back.transform, new Vector3(-3.2f, 1.95f, 0f), new Vector3(1.5f, 0.2f, 1.5f), woodDark);
        Cylinder("Hangiri Rice", back.transform, new Vector3(-3.2f, 2.14f, 0f), new Vector3(1.3f, 0.03f, 1.3f), top);
        Box("Cloth", back.transform, new Vector3(1.2f, 1.82f, 0f), new Vector3(1.1f, 0.06f, 0.8f), paper);
        Cylinder("Soy Pot", back.transform, new Vector3(3.0f, 1.95f, 0f), new Vector3(0.5f, 0.2f, 0.5f), dark);

        // Shoji panels on the back wall: white paper in a wooden grid.
        var shoji = Group("Shoji", parent, new Vector3(0f, 0f, 10.05f));
        for (int panel = 0; panel < 4; panel++)
        {
            float px = -5.4f + panel * 3.6f;
            // Glowing, not merely pale. A shoji is a window: unlit it is just
            // a grid of sticks on a wall.
            Box("Shoji Paper " + panel, shoji.transform, new Vector3(px, 5.4f, 0.1f), new Vector3(3.4f, 4.2f, 0.06f), glow);
            Box("Shoji Frame " + panel, shoji.transform, new Vector3(px, 5.4f, 0.04f), new Vector3(3.6f, 4.4f, 0.05f), woodDark);
            for (int bar = 0; bar < 4; bar++)
            {
                Box("Shoji Bar H " + panel + "_" + bar, shoji.transform,
                    new Vector3(px, 3.6f + bar * 1.2f, 0.02f), new Vector3(3.4f, 0.07f, 0.04f), woodDark);
            }
            for (int bar = 0; bar < 3; bar++)
            {
                Box("Shoji Bar V " + panel + "_" + bar, shoji.transform,
                    new Vector3(px - 1.1f + bar * 1.1f, 5.4f, 0.02f), new Vector3(0.07f, 4.2f, 0.04f), woodDark);
            }
        }

        // Paper menu strips, the kind that are stuck to the wall in rows.
        var strips = Group("Menu Strips", parent, new Vector3(-9.6f, 0f, 10.0f));
        for (int i = 0; i < 6; i++)
        {
            Box("Strip " + i, strips.transform,
                new Vector3((i % 3) * 0.8f, 5.6f - (i / 3) * 2.0f, 0f),
                new Vector3(0.6f, 1.8f, 0.04f), paper);
        }

        // Sake barrels stacked against the right wall.
        var barrels = Group("Sake Barrels", parent, new Vector3(9.6f, 0f, 8.6f));
        for (int i = 0; i < 3; i++)
        {
            float bx = -1.3f + i * 1.3f;
            Cylinder("Barrel " + i, barrels.transform, new Vector3(bx, 0.62f, 0f), new Vector3(1.2f, 0.62f, 1.2f), paper);
            Cylinder("Barrel Rope " + i, barrels.transform, new Vector3(bx, 0.62f, 0f), new Vector3(1.25f, 0.1f, 1.25f), indigo);
            Cylinder("Barrel Lid " + i, barrels.transform, new Vector3(bx, 1.26f, 0f), new Vector3(1.1f, 0.04f, 1.1f), woodDark);
        }
        Cylinder("Barrel Top", barrels.transform, new Vector3(-0.65f, 1.9f, 0f), new Vector3(1.2f, 0.62f, 1.2f), paper);
        Cylinder("Barrel Top Rope", barrels.transform, new Vector3(-0.65f, 1.9f, 0f), new Vector3(1.25f, 0.1f, 1.25f), indigo);

        // A shelf of sake bottles over the back counter.
        // A niche cut into the wall with the bottles standing in it, lit from
        // behind, in place of the heavy dark shelf that used to hang here.
        // The shelf was filling the top of the frame with brown; a niche puts
        // the same bottles in the one bright spot on the wall instead.
        var niche = Group("Sake Niche", parent, new Vector3(3.6f, 4.35f, 10.0f));
        Box("Niche Back", niche.transform, new Vector3(0f, 0f, 0.1f), new Vector3(5.6f, 2.0f, 0.1f), glow);
        Box("Niche Shelf", niche.transform, new Vector3(0f, -1.0f, -0.2f), new Vector3(5.8f, 0.14f, 0.7f), wood);
        Box("Niche Head", niche.transform, new Vector3(0f, 1.0f, -0.2f), new Vector3(5.8f, 0.14f, 0.7f), wood);
        Box("Niche Jamb Left", niche.transform, new Vector3(-2.86f, 0f, -0.2f), new Vector3(0.14f, 2.1f, 0.7f), wood);
        Box("Niche Jamb Right", niche.transform, new Vector3(2.86f, 0f, -0.2f), new Vector3(0.14f, 2.1f, 0.7f), wood);

        SakeBottle("Sake A", niche.transform, new Vector3(-1.9f, -0.93f, -0.1f), green, top);
        SakeBottle("Sake B", niche.transform, new Vector3(-0.95f, -0.93f, -0.1f), dark, top);
        SakeBottle("Sake C", niche.transform, new Vector3(0.1f, -0.93f, -0.1f), woodDark, top);
        SakeBottle("Sake D", niche.transform, new Vector3(1.05f, -0.93f, -0.1f), green, top);
        SakeBottle("Sake E", niche.transform, new Vector3(2.0f, -0.93f, -0.1f), dark, top);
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

        // No mice are placed in the scene any more. The only mice are the live
        // ones the game spawns, because a mouse standing still on the counter
        // looks like a mouse the player has failed to deal with.

        // No spawn markers any more. A mouse climbs on directly in front of
        // whichever station the elephant is at, worked out from that station,
        // so its path never crosses another station's food.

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

    /// <summary>A paper lantern on a cord, hung above the counter.</summary>
    static void Lantern(string name, Transform parent, Vector3 localPosition, Material cord, Material paper)
    {
        var lantern = Group(name, parent, localPosition);
        Box("Cord", lantern.transform, new Vector3(0f, 5.2f, 0f), new Vector3(0.05f, 2.2f, 0.05f), cord);
        Cylinder("Body", lantern.transform, new Vector3(0f, 3.75f, 0f), new Vector3(0.95f, 0.5f, 0.95f), paper);
        Cylinder("Rim Top", lantern.transform, new Vector3(0f, 4.26f, 0f), new Vector3(0.6f, 0.05f, 0.6f), cord);
        Cylinder("Rim Bottom", lantern.transform, new Vector3(0f, 3.24f, 0f), new Vector3(0.6f, 0.05f, 0.6f), cord);
    }

    /// <summary>
    /// A one sho bottle, which is the tall dark bottle sake is sold in.
    ///
    /// The shape is what makes it a bottle rather than a coloured stick: a
    /// straight body for most of its height, a shoulder that steps in, a long
    /// narrow neck well above the body, a small cap on top, and a paper label
    /// that wraps the lower half. The old one was a fat cylinder with a stub
    /// on it and no shoulder at all.
    /// </summary>
    static void SakeBottle(string name, Transform parent, Vector3 localPosition,
                           Material glass, Material paper)
    {
        var bottle = Group(name, parent, localPosition);

        Cylinder("Body", bottle.transform, new Vector3(0f, 0.46f, 0f),
                 new Vector3(0.30f, 0.46f, 0.30f), glass);

        // The shoulder, as two short rings of falling width.
        Cylinder("Shoulder Low", bottle.transform, new Vector3(0f, 0.95f, 0f),
                 new Vector3(0.26f, 0.05f, 0.26f), glass);
        Cylinder("Shoulder High", bottle.transform, new Vector3(0f, 1.03f, 0f),
                 new Vector3(0.18f, 0.05f, 0.18f), glass);

        Cylinder("Neck", bottle.transform, new Vector3(0f, 1.26f, 0f),
                 new Vector3(0.115f, 0.19f, 0.115f), glass);
        Cylinder("Cap", bottle.transform, new Vector3(0f, 1.47f, 0f),
                 new Vector3(0.135f, 0.035f, 0.135f), paper);

        // The label sits on the lower half and stands a hair proud of the
        // glass, so it does not z fight with the body underneath it.
        Cylinder("Label", bottle.transform, new Vector3(0f, 0.42f, 0f),
                 new Vector3(0.308f, 0.26f, 0.308f), paper);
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
    /// <summary>
    /// A material carrying one of the generated food pictures. The picture is
    /// written out as a real image file next to the materials, because a
    /// material saved in the project cannot point at a picture that only exists
    /// in memory while the editor is running.
    /// </summary>
    static Material Textured(string name, Texture2D generated, float smoothness)
    {
        Directory.CreateDirectory(TextureFolder);
        var imagePath = $"{TextureFolder}/{name}.png";

        File.WriteAllBytes(imagePath, generated.EncodeToPNG());
        AssetDatabase.ImportAsset(imagePath, ImportAssetOptions.ForceSynchronousImport);
        var saved = AssetDatabase.LoadAssetAtPath<Texture2D>(imagePath);

        var material = Material(name, Color.white, 0f, smoothness);
        ShokuninFood.Dress(material, saved, smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>
    /// A material that gives off its own light, for paper and plaster with a
    /// lamp behind them. Without emission a lit panel is just a pale rectangle.
    /// </summary>
    static Material Glowing(string name, Color colour, float strength)
    {
        var material = Material(name, colour, 0f, 0.1f);

        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (material.HasProperty("_EmissionColor"))
            material.SetColor("_EmissionColor", colour * strength);

        EditorUtility.SetDirty(material);
        return material;
    }

    static Material Material(string name, Color colour, float metallic = 0f, float smoothness = 0.2f)
    {
        Directory.CreateDirectory(MaterialFolder);
        var path = $"{MaterialFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = material == null;

        if (isNew)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = name };
        }

        // Written every time, not only when the file is created. A material
        // asset that already exists used to be handed back untouched, so a
        // colour changed in this file never reached the screen and the kitchen
        // kept the colours it was first built with.
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
        if (material.HasProperty("_Color")) material.SetColor("_Color", colour);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);

        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }
}
