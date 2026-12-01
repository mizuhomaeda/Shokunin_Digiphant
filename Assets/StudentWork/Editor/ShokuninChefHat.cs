using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

/// <summary>
/// Team Shokunin: puts a chef hat on the elephant.
///
/// The hat is parented to the head bone of the rig, so it follows the head
/// when the head turn control moves. Scale is taken from the width of the
/// elephant's renderer, so it does not depend on the units of the model.
/// If the head bone cannot be found, the menu prints every bone name to the
/// console so the right one can be chosen by hand.
/// </summary>
public static class ShokuninChefHat
{
    const string HatName = "Chef Hat";
    const string MaterialFolder = "Assets/StudentWork/Materials";

    [MenuItem("DigiPhant/Shokunin/Add chef hat", false, 60)]
    public static void AddHat()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            Debug.LogError("Shokunin: no scene is open.");
            return;
        }

        var renderer = FindElephantRenderer();
        if (renderer == null)
        {
            Debug.LogError("Shokunin: no skinned mesh was found in the scene, so the elephant could not be located.");
            return;
        }

        var head = FindHead(renderer);
        if (head == null)
        {
            Debug.LogError("Shokunin: no bone with 'head' in its name was found. " +
                           "The bone names are printed below; tell Claude which one is the head.");
            foreach (var bone in renderer.bones) if (bone != null) Debug.Log("Bone: " + bone.name);
            return;
        }

        var old = head.Find(HatName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        // The hat is sized from the elephant's own bounds, so it works whatever
        // units the model was exported in.
        var size = renderer.bounds.size;
        // Roughly the width of the head without the ears. The renderer bounds
        // cover the whole animal, so this is a small fraction of them. Scale
        // the Chef Hat object in the Inspector to fine tune it.
        var unit = Mathf.Max(size.x, size.z) * 0.11f;

        var white = Material("Chef Hat White", new Color(0.97f, 0.97f, 0.95f));
        var band = Material("Chef Hat Band", new Color(0.92f, 0.92f, 0.90f));

        var hat = new GameObject(HatName);
        Undo.RegisterCreatedObjectUndo(hat, "Add chef hat");
        hat.transform.SetParent(head, false);
        hat.transform.localPosition = Vector3.zero;
        hat.transform.localRotation = Quaternion.identity;

        // Cancel out whatever scale the bone carries, so the hat is built in
        // world-sized units and does not come out stretched.
        var lossy = head.lossyScale;
        hat.transform.localScale = new Vector3(
            lossy.x == 0 ? 1 : 1 / lossy.x,
            lossy.y == 0 ? 1 : 1 / lossy.y,
            lossy.z == 0 ? 1 : 1 / lossy.z);

        // Sit the hat on top of the head, in world units.
        // bounds.max.y is the highest point of the whole animal, which can be
        // the back or a raised trunk, so the hat is dropped from there until it
        // sits on the skull instead of hovering above it.
        var top = renderer.bounds.max.y - unit * 1.2f;
        hat.transform.position = new Vector3(head.position.x, top, head.position.z);

        Cylinder("Hat Band", hat.transform, new Vector3(0f, unit * 0.12f, 0f),
                 new Vector3(unit * 1.5f, unit * 0.12f, unit * 1.5f), band);
        Cylinder("Hat Body", hat.transform, new Vector3(0f, unit * 0.55f, 0f),
                 new Vector3(unit * 1.35f, unit * 0.45f, unit * 1.35f), white);
        Sphere("Puff Top", hat.transform, new Vector3(0f, unit * 1.15f, 0f),
               new Vector3(unit * 1.7f, unit * 1.1f, unit * 1.7f), white);
        Sphere("Puff Left", hat.transform, new Vector3(-unit * 0.55f, unit * 1.0f, 0f),
               new Vector3(unit * 1.0f, unit * 0.9f, unit * 1.0f), white);
        Sphere("Puff Right", hat.transform, new Vector3(unit * 0.55f, unit * 1.0f, 0f),
               new Vector3(unit * 1.0f, unit * 0.9f, unit * 1.0f), white);
        Sphere("Puff Front", hat.transform, new Vector3(0f, unit * 1.0f, unit * 0.55f),
               new Vector3(unit * 0.95f, unit * 0.85f, unit * 0.95f), white);
        Sphere("Puff Back", hat.transform, new Vector3(0f, unit * 1.0f, -unit * 0.55f),
               new Vector3(unit * 0.95f, unit * 0.85f, unit * 0.95f), white);

        Selection.activeGameObject = hat;
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Shokunin: chef hat added to the bone '{head.name}'. " +
                  "If it floats or sinks, move the Chef Hat object in the Scene view and save the scene.");
    }

    [MenuItem("DigiPhant/Shokunin/Remove chef hat", false, 61)]
    public static void RemoveHat()
    {
        var found = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t != null && t.name == HatName) { Undo.DestroyObjectImmediate(t.gameObject); found++; }
        }
        Debug.Log(found == 0 ? "Shokunin: no chef hat was in the scene." : "Shokunin: chef hat removed.");
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    /// <summary>Largest skinned mesh in the scene, which is the elephant.</summary>
    static SkinnedMeshRenderer FindElephantRenderer()
    {
        SkinnedMeshRenderer best = null;
        var bestSize = 0f;
        foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            var size = r.bounds.size.magnitude;
            if (size > bestSize) { bestSize = size; best = r; }
        }
        return best;
    }

    /// <summary>
    /// Looks for a bone called something like head. Ears and eyes are skipped,
    /// because their names often contain 'head' as well in exported rigs.
    /// </summary>
    static Transform FindHead(SkinnedMeshRenderer renderer)
    {
        var candidates = new List<Transform>();
        foreach (var bone in renderer.bones)
        {
            if (bone == null) continue;
            var name = bone.name.ToLowerInvariant();
            if (!name.Contains("head")) continue;
            if (name.Contains("ear") || name.Contains("eye") || name.Contains("end")) continue;
            candidates.Add(bone);
        }
        if (candidates.Count == 0) return null;

        // The shortest name is the head itself rather than one of its children.
        var best = candidates[0];
        foreach (var c in candidates) if (c.name.Length < best.name.Length) best = c;
        return best;
    }

    static GameObject Primitive(PrimitiveType type, string name, Transform parent,
                                Vector3 localPosition, Vector3 localScale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        var r = go.GetComponent<Renderer>();
        if (r != null && material != null) r.sharedMaterial = material;
        return go;
    }

    static GameObject Sphere(string n, Transform p, Vector3 pos, Vector3 s, Material m)
        => Primitive(PrimitiveType.Sphere, n, p, pos, s, m);

    static GameObject Cylinder(string n, Transform p, Vector3 pos, Vector3 s, Material m)
        => Primitive(PrimitiveType.Cylinder, n, p, pos, s, m);

    static Material Material(string name, Color colour)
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
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.15f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.15f);
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
}
