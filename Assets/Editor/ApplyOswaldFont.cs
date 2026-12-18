using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-shot: creates the Oswald TMP font asset and assigns it to every text of the main menu.
// Delete this file once run.
static class ApplyOswaldFont
{
    const string FontPath = "Assets/UI/Fonts/Oswald/Oswald-Regular.ttf";
    const string AssetPath = "Assets/UI/Fonts/Oswald/Oswald-Regular SDF.asset";
    const string ScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Tools/Main Menu/Apply Oswald Font")]
    static void Apply()
    {
        var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
        if (fontAsset == null)
        {
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            EditorApplication.ExecuteMenuItem("Assets/Create/TextMeshPro/Font Asset/SDF");
            fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (fontAsset == null) { Debug.LogError("Oswald font asset creation failed"); return; }
        }

        var scene = EditorSceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        int count = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                Undo.RecordObject(text, "Apply Oswald Font");
                text.font = fontAsset;
                text.fontSharedMaterial = fontAsset.material;
                count++;
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Oswald applied to {count} texts in {ScenePath}");
    }
}
