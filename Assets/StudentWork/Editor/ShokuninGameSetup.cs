using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Team Shokunin: puts the rule component in the scene, and checks the rules
/// without anybody having to stand in front of the camera.
/// </summary>
public static class ShokuninGameSetup
{
    const string ObjectName = "Shokunin Game";

    [MenuItem("DigiPhant/Shokunin/Add game rules", false, 20)]
    public static void AddRules()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Shokunin: Add game rules cannot be run while the game is "
                           + "playing. Press Play to stop first, then run it again.");
            return;
        }

        var existing = Object.FindFirstObjectByType<ShokuninGame>();
        if (existing != null)
        {
            // Already here, so only the pieces that are missing are added.
            AddIfMissing<ShokuninMeter>(existing.gameObject);
            AddIfMissing<ShokuninMice>(existing.gameObject);
            AddIfMissing<ShokuninDropper>(existing.gameObject);
            AddIfMissing<ShokuninCameraRig>(existing.gameObject);
            AddIfMissing<ShokuninKitchenVisuals>(existing.gameObject);
            AddIfMissing<ShokuninHud>(existing.gameObject);
            AddIfMissing<ShokuninConfetti>(existing.gameObject);
            AddIfMissing<ShokuninStationMover>(existing.gameObject);
            AddIfMissing<ShokuninStationLights>(existing.gameObject);
            AddIfMissing<ShokuninAudio>(existing.gameObject);
            AddIfMissing<ShokuninChairClimb>(existing.gameObject);
            // The prop camera requires the prop input, so the input goes on
            // first; added the other way round Unity adds a second copy of
            // the input to satisfy the requirement.
            AddIfMissing<ShokuninPropInput>(existing.gameObject);
            AddIfMissing<ShokuninPropCamera>(existing.gameObject);
            AddIfMissing<ShokuninTestPanel>(existing.gameObject);
            TurnOffHandSliding();
            ShokuninLook.Polish();
            Selection.activeGameObject = existing.gameObject;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("Shokunin: the game object was already here, so anything missing was added to it.");
            return;
        }

        var holder = new GameObject(ObjectName);
        Undo.RegisterCreatedObjectUndo(holder, "Add game rules");
        Undo.AddComponent<ShokuninGame>(holder);
        Undo.AddComponent<ShokuninMeter>(holder);
        Undo.AddComponent<ShokuninMice>(holder);
        Undo.AddComponent<ShokuninDropper>(holder);
        Undo.AddComponent<ShokuninCameraRig>(holder);
        Undo.AddComponent<ShokuninKitchenVisuals>(holder);
        Undo.AddComponent<ShokuninHud>(holder);
        Undo.AddComponent<ShokuninConfetti>(holder);
        Undo.AddComponent<ShokuninStationMover>(holder);
        Undo.AddComponent<ShokuninStationLights>(holder);
        Undo.AddComponent<ShokuninAudio>(holder);
        Undo.AddComponent<ShokuninChairClimb>(holder);
        Undo.AddComponent<ShokuninPropInput>(holder);
        Undo.AddComponent<ShokuninPropCamera>(holder);
        Undo.AddComponent<ShokuninTestPanel>(holder);

        TurnOffHandSliding();

        // The display is a UI Toolkit document, so it needs its panel settings
        // and its layout file pointed at it before it draws anything.
        ShokuninLook.Polish();

        Selection.activeGameObject = holder;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Shokunin: the game rules are in the scene, with the test panel. "
                + "Press Play and use the buttons on the left of the Game view.");
    }

    static void AddIfMissing<T>(GameObject target) where T : Component
    {
        if (target.GetComponent<T>() == null) Undo.AddComponent<T>(target);
    }

    static void TurnOffHandSliding()
    {
        var strafe = Object.FindFirstObjectByType<ShokuninStrafe>();
        if (strafe == null || !strafe.enabled) return;
        Undo.RecordObject(strafe, "Turn off hand sliding");
        strafe.enabled = false;
        Debug.Log("Shokunin: the hand driven sliding was turned off, because "
                + "the elephant now moves between the stations by itself.");
    }

    [MenuItem("DigiPhant/Shokunin/Check the game rules", false, 22)]
    public static void CheckRules()
    {
        var holder = new GameObject("Shokunin Rules Check") { hideFlags = HideFlags.HideAndDontSave };
        var game = holder.AddComponent<ShokuninGame>();

        // A round now opens at the title screen and waits to be started, so
        // the check has to press start before anything it does will register.
        game.Begin();

        var log = new System.Text.StringBuilder("Shokunin rules check\n");
        game.Shout += line => log.AppendLine("  " + line);

        void Line(string text) => log.AppendLine(text);

        // P3 has to be holding the right prop before anything can happen, so
        // the check holds it up by itself.
        //
        // It also still calls Advance by hand. In a real round the game does
        // that itself after a pause, counted down in Update, and nothing here
        // is running Update: this walks a whole round in one frame with no
        // clock at all. Without these two calls the check would stop dead at
        // the end of the first station.
        void Hit(bool perfect = false)
        {
            if (game.Waiting != ShokuninGame.Pending.None) { game.Advance(); return; }
            game.HoldProp(game.NeededProp);
            game.Hit(perfect);
        }
        void Miss()
        {
            if (game.Waiting != ShokuninGame.Pending.None) { game.Advance(); return; }
            game.HoldProp(game.NeededProp);
            game.Miss();
        }
        string Where() => $"  at {game.CurrentStep}, in hand {game.Stock}, made here {game.MadeHere}"
                        + $", stars {game.Stars}, plates {game.PlatesServed}";

        Line("Five clean hits at chop, then five at roll, then five at plate:");
        for (int i = 0; i < 26; i++) Hit(true);
        Line(Where());
        Line("  the roll station needs two hits a piece, wasabi then tuna");

        Line("Losing every piece at roll sends the elephant back to chop:");
        for (int i = 0; i < 6; i++) Hit();   // fill the stock at chop and move on
        for (int i = 0; i < 12; i++) Miss();  // lose everything at roll
        Line(Where());
        Line("  expected to be at Chop with nothing in hand");

        Line("One survivor is enough to carry on:");
        for (int i = 0; i < 5; i++) Hit();   // chop five again
        Hit(); Hit();                             // wasabi and tuna on one piece
        for (int i = 0; i < 10; i++) Miss();  // lose the other four
        Line(Where());
        Line("  expected to be at Plate with one piece in hand");

        Line("A mouse takes a star and the whole plate:");
        int before = game.Stars;
        game.MouseReachedFood();
        Line($"  stars {before} then {game.Stars}");
        Line(Where());

        Line("While the elephant is on the chair nothing can be done:");
        game.RaiseChair();
        int madeBefore = game.MadeHere;
        Hit();
        Line($"  made here {madeBefore} then {game.MadeHere}");

        var second = new GameObject("Shokunin Rules Check 2") { hideFlags = HideFlags.HideAndDontSave };
        var fresh = second.AddComponent<ShokuninGame>();
        for (int i = 0; i < 5; i++) fresh.MouseReachedFood();
        Line($"Five mice: stars {fresh.Stars}, phase {fresh.CurrentPhase}, expected Closed");

        Object.DestroyImmediate(second);
        Object.DestroyImmediate(holder);
        Debug.Log(log.ToString());
    }
}
