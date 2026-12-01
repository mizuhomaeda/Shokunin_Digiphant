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

    [MenuItem("DigiPhant/Shokunin/Add game rules")]
    public static void AddRules()
    {
        var existing = Object.FindFirstObjectByType<ShokuninGame>();
        if (existing != null)
        {
            // Already here, so only the pieces that are missing are added.
            AddIfMissing<ShokuninMeter>(existing.gameObject);
            AddIfMissing<ShokuninMice>(existing.gameObject);
            AddIfMissing<ShokuninDropper>(existing.gameObject);
            AddIfMissing<ShokuninCameraRig>(existing.gameObject);
            AddIfMissing<ShokuninKitchenVisuals>(existing.gameObject);
            AddIfMissing<ShokuninStationMover>(existing.gameObject);
            AddIfMissing<ShokuninTestPanel>(existing.gameObject);
            TurnOffHandSliding();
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
        Undo.AddComponent<ShokuninStationMover>(holder);
        Undo.AddComponent<ShokuninTestPanel>(holder);

        TurnOffHandSliding();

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

    [MenuItem("DigiPhant/Shokunin/Check the game rules")]
    public static void CheckRules()
    {
        var holder = new GameObject("Shokunin Rules Check") { hideFlags = HideFlags.HideAndDontSave };
        var game = holder.AddComponent<ShokuninGame>();
        var log = new System.Text.StringBuilder("Shokunin rules check\n");
        game.Shout += line => log.AppendLine("  " + line);

        void Line(string text) => log.AppendLine(text);

        // P3 has to be holding the right prop before anything can happen, so
        // the check holds it up by itself.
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
