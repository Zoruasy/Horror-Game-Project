using UnityEditor;
using UnityEngine;

// Makes Steam Audio the project's spatializer (Project Settings > Audio), so every 3D sound gets HRTF.
// Runs on each editor load and only writes ProjectSettings/AudioManager.asset when the value is missing.
[InitializeOnLoad]
static class SteamAudioSetup
{
    const string Spatializer = "Steam Audio Spatializer";

    static SteamAudioSetup()
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
        if (assets.Length == 0) return;

        var settings = new SerializedObject(assets[0]);
        SerializedProperty plugin = settings.FindProperty("m_SpatializerPlugin");
        if (plugin == null || plugin.stringValue == Spatializer) return;

        plugin.stringValue = Spatializer;
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        Debug.Log($"SteamAudioSetup: spatializer plugin set to '{Spatializer}'.");
    }
}
