using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// <summary>
/// Team Shokunin: the settings that decide how the game looks, set from one
/// menu command so that every member's copy looks the same.
///
/// Two separate things happen here.
///
/// The display is wired up. UI Toolkit needs a panel settings asset to know how
/// to scale itself and a theme to inherit from, and neither can be made by
/// hand in a way that survives being pulled by somebody else. Both are created
/// here if they are missing, and the elephant's game object is given the
/// document that draws the display.
///
/// The camera is turned on properly. Until now the game rendered with no
/// anti aliasing and with post processing switched off, which is most of why
/// the picture looked flat and the edges looked stepped. The grade set here is
/// warm, slightly contrasty and darkened at the corners, so the light pools on
/// the counter the way it does in a small restaurant.
/// </summary>
public static class ShokuninLook
{
    const string UiFolder = "Assets/StudentWork/UI";
    const string LayoutPath = UiFolder + "/ShokuninHud.uxml";
    const string PanelPath = UiFolder + "/ShokuninPanelSettings.asset";
    const string ProfilePath = UiFolder + "/ShokuninGrade.asset";
    const string ThemeFolder = "Assets/UI Toolkit/UnityThemes";
    const string ThemePath = ThemeFolder + "/UnityDefaultRuntimeTheme.tss";

    [MenuItem("DigiPhant/Shokunin/Polish the look", false, 21)]
    public static void Polish()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Shokunin: Polish the look cannot be run while the game "
                           + "is playing. Press Play to stop first.");
            return;
        }

        var panel = EnsurePanelSettings();
        AttachDocument(panel);
        EnsureEventSystem();
        GradeTheCamera();
        SharpenThePicture();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("Shokunin: the display is wired up and the camera is graded. "
                + "Save the scene, then press Play.");
    }

    /// <summary>
    /// The thing that turns a mouse click into a button press.
    ///
    /// A UI Toolkit document draws without one, which is why nothing seemed to
    /// be missing: every number, star and bar on the display appeared exactly
    /// as it should. Only the parts that are clicked need this, and until the
    /// title screen there was nothing on the display to click. Without it the
    /// start button would have drawn, lit up under the pointer and done
    /// nothing at all, leaving no way into the game.
    ///
    /// This project is set to the newer input package, so the module that goes
    /// with that package is the one added here.
    /// </summary>
    static void EnsureEventSystem()
    {
        var existing = Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
        if (existing != null)
        {
            // Here, but with no way of reading the mouse, which happens in a
            // scene carried over from the older input settings.
            if (existing.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
            {
                Undo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(
                    existing.gameObject);
                Debug.Log("Shokunin: the event system had no input module, so one was added. "
                        + "Buttons on the display can be clicked now.");
            }
            return;
        }

        var holder = new GameObject("Event System");
        Undo.RegisterCreatedObjectUndo(holder, "Add event system");
        Undo.AddComponent<UnityEngine.EventSystems.EventSystem>(holder);
        Undo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(holder);
        Debug.Log("Shokunin: an event system was added, because the display had no way "
                + "of receiving a click. The start button needs it.");
    }

    // ------------------------------------------------------------ the display

    /// <summary>
    /// The asset that tells UI Toolkit how big the display is. Sizes in the
    /// stylesheet are written against 1920 by 1080 and scaled from there, so
    /// the display keeps its proportions whatever size the window is. This is
    /// what replaces working every position out as a fraction of the screen.
    /// </summary>
    static PanelSettings EnsurePanelSettings()
    {
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
        bool isNew = panel == null;
        if (isNew) panel = ScriptableObject.CreateInstance<PanelSettings>();

        panel.themeStyleSheet = EnsureTheme();
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = 0.5f;
        panel.sortingOrder = 100f;
        panel.clearColor = false;

        if (isNew) AssetDatabase.CreateAsset(panel, PanelPath);
        else EditorUtility.SetDirty(panel);

        return panel;
    }

    /// <summary>
    /// A runtime theme for the panel to inherit from. Unity normally writes
    /// this file the first time somebody makes a panel in the editor, so it
    /// cannot be relied on to exist in a fresh checkout.
    /// </summary>
    static ThemeStyleSheet EnsureTheme()
    {
        var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
        if (theme != null) return theme;

        if (!AssetDatabase.IsValidFolder("Assets/UI Toolkit"))
            AssetDatabase.CreateFolder("Assets", "UI Toolkit");
        if (!AssetDatabase.IsValidFolder(ThemeFolder))
            AssetDatabase.CreateFolder("Assets/UI Toolkit", "UnityThemes");

        System.IO.File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
        AssetDatabase.ImportAsset(ThemePath);
        return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
    }

    static void AttachDocument(PanelSettings panel)
    {
        var game = Object.FindFirstObjectByType<ShokuninGame>();
        if (game == null)
        {
            Debug.LogWarning("Shokunin: no game in the scene. Run Add game rules first.");
            return;
        }

        var document = game.GetComponent<UIDocument>();
        if (document == null) document = Undo.AddComponent<UIDocument>(game.gameObject);

        Undo.RecordObject(document, "Wire up the display");
        document.panelSettings = panel;
        document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LayoutPath);
        document.sortingOrder = 0f;
        EditorUtility.SetDirty(document);

        if (document.visualTreeAsset == null)
            Debug.LogWarning("Shokunin: could not find " + LayoutPath);
    }

    // ------------------------------------------------------------- the camera

    /// <summary>
    /// The colour grade. Bloom, a film style tone curve, a warm and slightly
    /// contrasty adjustment, and a vignette. This is the part that does most of
    /// the work: the same kitchen built out of the same plain boxes reads
    /// completely differently once the light is allowed to bloom and the
    /// corners of the frame are allowed to fall away.
    /// </summary>
    static void GradeTheCamera()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        bool isNew = profile == null;
        if (isNew)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        // Written every time rather than only when the file is created, because
        // a profile that already exists on disk used to be handed back
        // untouched, and then nothing changed on screen.
        var bloom = Get<Bloom>(profile);
        // Higher threshold and less of it, so the counter stops glowing. A
        // bright surface that blooms spreads over whatever is drawn on top of
        // it, which here is every word the players have to read.
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.3f);
        bloom.scatter.Override(0.68f);
        // Near enough to white. A tinted bloom puts the warmth on every bright
        // edge in the frame, which is half of what made the picture read as a
        // photograph somebody had filtered rather than as a warm room.
        bloom.tint.Override(new Color(1f, 0.97f, 0.94f));

        // Neutral, not ACES. ACES has a strong S curve built into it: it
        // crushes the dark end and rolls the bright end off hard, which on a
        // pale counter under lamps is exactly the white blowout that was
        // swallowing the rice and the text. It is also most of what read as
        // sepia, because that curve shifts colour as it compresses. Neutral
        // leaves the picture alone.
        var tone = Get<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.Neutral);

        var colour = Get<ColorAdjustments>(profile);
        // Was 0.35, which lifted the whole picture and took the night out of
        // the room. The light in this kitchen is supposed to come from four
        // lamps over the counter, not from the exposure.
        colour.postExposure.Override(-0.15f);
        // Was 22. The room is dark because the walls are dark, so the grade
        // does not have to force it, and forcing it is what made the counter
        // and the display fight each other.
        colour.contrast.Override(6f);
        colour.saturation.Override(4f);
        // Was 0.92 on blue, which yellows everything in the frame equally,
        // including the parts no lamp is anywhere near. The warmth belongs to
        // the lamps, not to the film.
        colour.colorFilter.Override(Color.white);

        var balance = Get<WhiteBalance>(profile);
        // Was 10, which is a visible shift towards amber across the whole
        // picture. Two is a nudge.
        balance.temperature.Override(2f);
        balance.tint.Override(0f);

        // No vignette. Darkening the corners is the most obvious sign in the
        // list that something was added to the picture afterwards, and with
        // the warm grade it read as sepia. The room is dark at the edges
        // because the lamps do not reach there, which is the honest way to get
        // the same thing.
        var vignette = Get<Vignette>(profile);
        vignette.intensity.Override(0f);

        // Only a little cool in the shadows, which keeps the dark parts of the
        // room from going brown. The highlights are left alone: tinting those
        // warm is what put a yellow cast on the counter, the one surface the
        // players actually have to look at.
        var curves = Get<ShadowsMidtonesHighlights>(profile);
        curves.shadows.Override(new Vector4(0.96f, 0.98f, 1.05f, 0f));
        curves.highlights.Override(new Vector4(1f, 1f, 1f, 0f));

        EditorUtility.SetDirty(profile);

        // One global volume in the scene, so the grade applies everywhere.
        var holder = GameObject.Find("Shokunin Grade");
        if (holder == null)
        {
            holder = new GameObject("Shokunin Grade");
            Undo.RegisterCreatedObjectUndo(holder, "Add the grade");
        }

        var volume = holder.GetComponent<Volume>();
        if (volume == null) volume = Undo.AddComponent<Volume>(holder);
        Undo.RecordObject(volume, "Set the grade");
        volume.isGlobal = true;
        volume.priority = 0f;
        volume.sharedProfile = profile;
        EditorUtility.SetDirty(volume);
    }

    static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        return profile.TryGet<T>(out T found) ? found : profile.Add<T>(true);
    }

    /// <summary>
    /// Anti aliasing, which was switched off everywhere. Four samples in the
    /// pipeline smooths the edges of the geometry, and the camera's own pass
    /// catches what is left. Both were off, which is why every edge in the
    /// picture was stepped.
    /// </summary>
    static void SharpenThePicture()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null) continue;

            Undo.RecordObject(asset, "Sharpen the picture");
            asset.msaaSampleCount = 4;
            asset.supportsHDR = true;
            asset.renderScale = 1f;
            EditorUtility.SetDirty(asset);
        }

        foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null) continue;

            Undo.RecordObject(data, "Turn on post processing");
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.dithering = true;
            EditorUtility.SetDirty(data);
        }
    }
}
