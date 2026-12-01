using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using DigiPhant;

/// <summary>
/// Team Shokunin: attaches the sideways movement component to the elephant.
/// </summary>
public static class ShokuninStrafeSetup
{
    [MenuItem("DigiPhant/Shokunin/Use sideways movement", false, 80)]
    public static void Add()
    {
        var locomotion = Object.FindFirstObjectByType<DigiPhantLocomotion>();
        if (locomotion == null)
        {
            Debug.LogError("Shokunin: the elephant's locomotion component was not found in the scene.");
            return;
        }
        var existing = locomotion.GetComponent<ShokuninStrafe>();
        if (existing != null)
        {
            Debug.Log("Shokunin: sideways movement is already on the elephant.");
            Selection.activeGameObject = locomotion.gameObject;
            return;
        }
        Undo.AddComponent<ShokuninStrafe>(locomotion.gameObject);
        Selection.activeGameObject = locomotion.gameObject;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Shokunin: sideways movement added. Leaning now slides the elephant instead of turning it. " +
                  "If it slides the wrong way, tick Invert in the Inspector.");
    }
}
