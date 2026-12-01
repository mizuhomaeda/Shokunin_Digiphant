using System.IO;
using System.Linq;
using DigiPhant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Team Shokunin: drive the elephant's travel with hand gestures instead of a
/// raised arm, so the performer can steer the obstacle course without fatigue.
///
/// One hand does the driving: closed = stop, open = walk, open and shaken = run.
/// Steering stays on body lean.
///
/// The original reference scene is left untouched; this works on a copy under
/// Assets/StudentWork/Scenes.
/// </summary>
public static class ShokuninSetup
{
    const string SourceScene = "Assets/DigiPhant/Scenes/DigiPhant.unity";
    const string TeamScene = "Assets/StudentWork/Scenes/Shokunin.unity";
    const string SceneFolder = "Assets/StudentWork/Scenes";

    [MenuItem("DigiPhant/Shokunin/Apply hand driving", false, 81)]
    public static void ApplyHandDriving()
    {
        if (!File.Exists(SourceScene))
        {
            Debug.LogError($"Shokunin: reference scene not found at {SourceScene}");
            return;
        }

        Directory.CreateDirectory(SceneFolder);
        if (!File.Exists(TeamScene))
        {
            if (!AssetDatabase.CopyAsset(SourceScene, TeamScene))
            {
                Debug.LogError($"Shokunin: could not copy {SourceScene} to {TeamScene}");
                return;
            }
            AssetDatabase.Refresh();
            Debug.Log($"Shokunin: created team scene {TeamScene} from the reference scene");
        }

        var scene = EditorSceneManager.OpenScene(TeamScene, OpenSceneMode.Single);
        var locomotion = Object.FindAnyObjectByType<DigiPhantLocomotion>();
        if (locomotion == null)
        {
            Debug.LogError("Shokunin: no DigiPhantLocomotion component in the team scene");
            return;
        }

        // A single source, so one hand in frame is enough to drive.
        locomotion.forward = new MovementDriver
        {
            combination = SignalCombination.Average,
            sources = new[]
            {
                new MovementSource { performer = 1, movement = Movement.HandDrive, weight = 1 },
            },
            sensitivity = 1,
            deadZone = .12f,
        };
        locomotion.steering = new MovementDriver
        {
            combination = SignalCombination.Average,
            sources = new[]
            {
                new MovementSource { performer = 1, movement = Movement.Lean, weight = 1 },
            },
            sensitivity = 1,
            deadZone = .12f,
        };

        // The injected Savannah course is 144 units long inside a 60 x 60 stage, so
        // the default travel radius of 15 cannot reach the finish. The course tool
        // reported this and left it alone; 32 clears the whole layout.
        if (locomotion.stageRadius < 32) locomotion.stageRadius = 32;

        var controller = Object.FindAnyObjectByType<DigiPhantController>();
        if (controller != null)
        {
            // Hands and shoulders are what this mapping reads, so the performer
            // can stay seated and does not need hips or feet in frame.
            controller.upperBodyOnly = true;
            // Start ready to drive: camera input and a single performer, so neither has
            // to be picked by hand on every Play.
            controller.inputMode = InputMode.Camera;
            controller.performerCount = 1;

            // Calibration refuses to complete unless EVERY mapped bone control is
            // currently visible. The reference scene maps both wrists, both feet and
            // arm spread, and a seated performer driving with one hand cannot supply
            // those, so calibration failed and the elephant never moved. Keep only the
            // controls this setup can actually feed.
            var usable = new[] { Movement.Lean, Movement.HandDrive, Movement.HandShake };
            int before = controller.controls.Length;
            controller.controls = controller.controls
                .Where(c => c != null && usable.Contains(c.movement)).ToArray();
            Debug.Log($"Shokunin: kept {controller.controls.Length} of {before} bone controls "
                      + "(dropped the ones needing both wrists, the feet or arm spread)");
            EditorUtility.SetDirty(controller);
        }

        EditorUtility.SetDirty(locomotion);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Shokunin: hand driving applied and saved to {TeamScene}");
    }
}
