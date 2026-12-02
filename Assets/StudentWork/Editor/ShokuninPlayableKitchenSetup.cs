using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

static class ShokuninPlayableKitchenSetup
{
    const string MenuPath = "DigiPhant/Shokunin/Set up playable kitchen (keep camera)";
    const string CountertopMenuPath = "DigiPhant/Shokunin/Extend countertop to bottom of view";
    const string StationViewMenuPath = "DigiPhant/Shokunin/Focus camera on active station";
    const string TrunkMenuPath = "DigiPhant/Shokunin/Enable countertop trunk swat";
    const string UndoName = "Set up playable kitchen";
    const string StageName = "Kitchen Stage";

    [MenuItem(MenuPath, false, 3)]
    static void SetUp()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        // The existing setup commands search the loaded scenes by object name.
        var scene = SceneManager.GetActiveScene();
        if (SceneManager.loadedSceneCount != 1 || !scene.isLoaded)
        {
            Debug.LogWarning("Shokunin: open the kitchen scene by itself before setting it up.");
            return;
        }

        var previousStage = GameObject.Find(StageName);
        if (previousStage == null || previousStage.transform.parent != null ||
            Array.FindAll(scene.GetRootGameObjects(), root => root.name == StageName).Length != 1)
        {
            Debug.LogWarning("Shokunin: open the scene with its original Kitchen Stage so its placement can be preserved.");
            return;
        }

        var previousTransform = previousStage.transform;
        var position = previousTransform.localPosition;
        var rotation = previousTransform.localRotation;
        var scale = previousTransform.localScale;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);

        try
        {
            ShokuninKitchenStage.Build();
            var rebuiltStage = GameObject.Find(StageName);
            if (rebuiltStage == null || rebuiltStage == previousStage)
                throw new InvalidOperationException("Shokunin: the kitchen rebuild did not replace the stage.");

            var rebuiltTransform = rebuiltStage.transform;
            Undo.RecordObject(rebuiltTransform, UndoName);
            rebuiltTransform.SetLocalPositionAndRotation(position, rotation);
            rebuiltTransform.localScale = scale;
            ExtendCountertop(rebuiltTransform);

            // This also wires the HUD and post-processing without reframing the camera.
            ShokuninGameSetup.AddRules();
            EnableTrunkSwat();
            Debug.Log("Shokunin: playable kitchen ready. Press Play to preview it in the original framing.");
        }
        finally
        {
            Undo.CollapseUndoOperations(undoGroup);
        }
    }

    [MenuItem(MenuPath, true)]
    static bool CanSetUp() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(StationViewMenuPath, false, 5)]
    static void FocusStationView()
    {
        var camera = Camera.main;
        if (camera == null || UnityEngine.Object.FindAnyObjectByType<ShokuninCameraRig>() == null)
        {
            Debug.LogWarning("Shokunin: set up the playable kitchen before focusing the station camera.");
            return;
        }

        // The station rig uses the scene camera's field of view as its baseline
        // and handles the sideways tracking as the elephant changes stations.
        Undo.RecordObject(camera, "Focus camera on active station");
        camera.fieldOfView = 42f;
    }

    [MenuItem(StationViewMenuPath, true)]
    static bool CanFocusStationView() => CanSetUp();

    [MenuItem(TrunkMenuPath, false, 6)]
    static void EnableTrunkSwat()
    {
        var mice = UnityEngine.Object.FindAnyObjectByType<ShokuninMice>();
        if (mice == null)
        {
            Debug.LogWarning("Shokunin: set up the playable kitchen before enabling the trunk swat.");
            return;
        }

        if (mice.GetComponent<ShokuninTrunkInput>() == null)
            Undo.AddComponent<ShokuninTrunkInput>(mice.gameObject);
    }

    [MenuItem(TrunkMenuPath, true)]
    static bool CanEnableTrunkSwat() => CanSetUp();

    [MenuItem(CountertopMenuPath, false, 4)]
    static void ExtendCurrentCountertop()
    {
        var stage = GameObject.Find(StageName);
        if (stage != null && ExtendCountertop(stage.transform)) return;

        Debug.LogWarning("Shokunin: open a rebuilt kitchen or run Set up playable kitchen (keep camera).");
    }

    [MenuItem(CountertopMenuPath, true)]
    static bool CanExtendCurrentCountertop() => CanSetUp();

    static bool ExtendCountertop(Transform stage)
    {
        var counter = stage.Find("Counter");
        if (counter == null || counter.Find("Station Chop") == null) return false;

        var top = counter.Find("Counter Top");
        if (top == null || !top.TryGetComponent<BoxCollider>(out var collider)) return false;

        // Keep the rear edge and the cooking stations fixed. Extend towards
        // the camera far enough to cover the bottom of the saved wide shot.
        const float worktopDepth = 7.9f;
        var scale = top.localScale;
        float addedDepth = worktopDepth - scale.z;
        if (addedDepth <= 0f) return true;

        Undo.RecordObjects(new UnityEngine.Object[] { top, collider }, "Extend countertop");
        top.localPosition += Vector3.back * (addedDepth * 0.5f);
        top.localScale = new Vector3(scale.x, scale.y, worktopDepth);

        // Preserve the original collision bounds as the visible mesh grows.
        var center = collider.center;
        var size = collider.size;
        center.z = (center.z * scale.z + addedDepth * 0.5f) / worktopDepth;
        size.z *= scale.z / worktopDepth;
        collider.center = center;
        collider.size = size;
        return true;
    }
}
