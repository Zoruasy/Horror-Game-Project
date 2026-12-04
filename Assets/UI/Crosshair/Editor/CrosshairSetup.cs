using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu: Tools > UI
/// Adds CrosshairUI to the crosshair ("pointer") and assigns the sprites.
/// If the pointer is part of a prefab (e.g. "HUD Canvas"), the prefab asset itself is updated,
/// so every scene that uses that prefab gets the hand crosshair.
/// </summary>
public static class CrosshairSetup
{
    const string DotPath = "Assets/UI/Crosshair/Crosshair_Dot.png";
    const string HandPath = "Assets/UI/Crosshair/Crosshair_Hand.png";
    const string HudPrefabPath = "Assets/UI/HUD Canvas.prefab";
    const string PointerName = "pointer";

    static readonly Vector2 DotSize = new Vector2(10f, 10f);
    static readonly Vector2 HandSize = new Vector2(64f, 64f); // the hand art has thin lines, so it needs some size to stay visible

    [MenuItem("Tools/UI/Setup Crosshair Hand (current scene)")]
    static void SetupCurrentScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        Image pointer = FindPointer(scene);
        if (pointer == null)
        {
            EditorUtility.DisplayDialog("Crosshair",
                $"No Image named '{PointerName}' found in '{scene.name}'.\n" +
                "Select your crosshair Image and use Tools > UI > Setup Crosshair Hand (selected Image).", "OK");
            return;
        }
        SetupImage(pointer);
    }

    [MenuItem("Tools/UI/Setup Crosshair Hand (selected Image)")]
    static void SetupSelected()
    {
        var img = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<Image>() : null;
        if (img == null) { EditorUtility.DisplayDialog("Crosshair", "Select a GameObject with an Image component.", "OK"); return; }
        SetupImage(img);
    }

    [MenuItem("Tools/UI/Setup Crosshair Hand (HUD Canvas prefab)")]
    static void SetupHudPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath) == null)
        {
            EditorUtility.DisplayDialog("Crosshair", $"Prefab not found: {HudPrefabPath}", "OK");
            return;
        }
        if (SetupPrefabAsset(HudPrefabPath))
            Debug.Log($"[Crosshair] Hand crosshair set up in prefab {HudPrefabPath}.");
    }

    // ------------------------------------------------------------------

    static void SetupImage(Image pointer)
    {
        // Pointer comes from a prefab: change the prefab asset, not just this scene
        if (PrefabUtility.IsPartOfPrefabInstance(pointer))
        {
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(pointer);
            if (SetupPrefabAsset(prefabPath))
                Debug.Log($"[Crosshair] The crosshair is part of prefab '{prefabPath}', so the prefab was updated. Every scene using it now has the hand crosshair.");
            return;
        }

        Scene scene = pointer.gameObject.scene;
        if (!LoadSprites(out Sprite dot, out Sprite hand)) return;

        PlayerInteractor interactor = null;
        foreach (var pi in Object.FindObjectsByType<PlayerInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (pi.gameObject.scene == scene) { interactor = pi; break; }
        if (interactor == null)
            Debug.LogWarning("[Crosshair] No PlayerInteractor found in the scene; it will search for one itself in Play mode.");

        Configure(pointer, dot, hand, interactor, useUndo: true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = pointer.gameObject;
        Debug.Log($"[Crosshair] Hand crosshair set up on '{GetPath(pointer.transform)}' in {scene.name}. Scene saved.");
    }

    static bool SetupPrefabAsset(string prefabPath)
    {
        if (!LoadSprites(out Sprite dot, out Sprite hand)) return false;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Image pointer = null;
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
                if (img.name == PointerName) { pointer = img; break; }
            if (pointer == null)
            {
                EditorUtility.DisplayDialog("Crosshair", $"No Image named '{PointerName}' found in prefab '{prefabPath}'.", "OK");
                return false;
            }

            // A prefab can't reference the player in a scene; CrosshairUI finds the PlayerInteractor itself in Play mode.
            Configure(pointer, dot, hand, null, useUndo: false);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void Configure(Image pointer, Sprite dot, Sprite hand, PlayerInteractor interactor, bool useUndo)
    {
        var rect = (RectTransform)pointer.transform;
        if (useUndo)
        {
            Undo.RecordObject(pointer, "Setup Crosshair");
            Undo.RecordObject(rect, "Setup Crosshair");
        }
        pointer.sprite = dot;
        pointer.raycastTarget = false;
        pointer.preserveAspect = true;
        rect.sizeDelta = DotSize;

        var ui = pointer.GetComponent<CrosshairUI>();
        if (ui == null) ui = useUndo ? Undo.AddComponent<CrosshairUI>(pointer.gameObject) : pointer.gameObject.AddComponent<CrosshairUI>();

        var so = new SerializedObject(ui);
        so.FindProperty("interactor").objectReferenceValue = interactor;
        so.FindProperty("image").objectReferenceValue = pointer;
        so.FindProperty("defaultSprite").objectReferenceValue = dot;
        so.FindProperty("interactSprite").objectReferenceValue = hand;
        so.FindProperty("defaultSize").vector2Value = DotSize;
        so.FindProperty("interactSize").vector2Value = HandSize;
        if (useUndo) so.ApplyModifiedProperties(); else so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ui);
    }

    static bool LoadSprites(out Sprite dot, out Sprite hand)
    {
        EnsureSpriteImport(DotPath);
        EnsureSpriteImport(HandPath);
        dot = AssetDatabase.LoadAssetAtPath<Sprite>(DotPath);
        hand = AssetDatabase.LoadAssetAtPath<Sprite>(HandPath);
        if (dot != null && hand != null) return true;

        EditorUtility.DisplayDialog("Crosshair", $"Could not load the sprites:\n{DotPath}\n{HandPath}", "OK");
        return false;
    }

    static Image FindPointer(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
                if (img.name == PointerName) return img;
        return null;
    }

    // Makes sure the PNGs are imported as UI sprites (with mipmaps, so a big image still looks smooth when shown small)
    static void EnsureSpriteImport(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        bool changed = false;
        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
        if (changed) ti.SaveAndReimport();
    }

    static string GetPath(Transform t) => t.parent ? GetPath(t.parent) + "/" + t.name : t.name;
}
