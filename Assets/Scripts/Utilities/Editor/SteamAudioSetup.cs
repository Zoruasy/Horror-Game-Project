using System.Collections.Generic;
using System.IO;
using SteamAudio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Steam Audio setup of the game, one menu per step (Tools/Steam Audio), so one part can be redone alone:
/// 1. Setup Audio Player: every BroAudio sound plays on the pooled AudioPlayer, its Steam Audio Source settings
///    (occlusion, transmission, pathing) apply to all sounds. Redo after changing them in SteamAudioSetup.cs
/// 2. Assign Materials: a Steam Audio Geometry + material on the walls of the room prefabs and on the door leaves
///    (fake objects excluded), and a Dynamic Object on each door leaf. See SteamAudioSetup.Geometry.cs
/// 3. Export Geometry: the doors and the walls of each game scene to Steam Audio data. Needed after Assign Materials
///    or after moving walls in a scene: Steam Audio only uses what was exported
/// 4. Bake Pathing: probes and paths of each game scene (sound around corners, through doors and vents).
///    Needed after Export Geometry when walls moved (not for a material change). See SteamAudioSetup.Pathing.cs
/// Setup All runs the 4 steps in order.
/// </summary>
public static partial class SteamAudioSetup
{
    const string AudioPlayerPrefab = "Assets/BroAudio/Resources/AudioPlayer.prefab";

    static readonly string[] Scenes =
    {
        "Assets/Scenes/Game/Section 1.unity",
        "Assets/Scenes/Game/Section 2.unity",
        "Assets/Scenes/Game/Section 3.unity",
    };

    [MenuItem("Tools/Steam Audio/Setup All", priority = 0)]
    static void SetupAll() => Run("Steam Audio set up", () =>
    {
        SetupAudioPlayer();
        AssignMaterials();
        ExportDoors();
        ForEachScene("Exporting and baking pathing (can take minutes)", scene =>
        {
            ExportScene(scene);
            BakePathing(scene);
        });
    });

    [MenuItem("Tools/Steam Audio/1. Setup Audio Player", priority = 20)]
    static void SetupAudioPlayerMenu() => Run("Steam Audio Source of the AudioPlayer set up", SetupAudioPlayer);

    [MenuItem("Tools/Steam Audio/2. Assign Materials", priority = 21)]
    static void AssignMaterialsMenu() =>
        Run("Steam Audio materials assigned. Run Export Geometry for them to be used", AssignMaterials);

    [MenuItem("Tools/Steam Audio/3. Export Geometry", priority = 22)]
    static void ExportGeometryMenu() => Run("Steam Audio geometry exported. Run Bake Pathing if walls moved", () =>
    {
        ExportDoors();
        ForEachScene("Exporting", ExportScene);
    });

    [MenuItem("Tools/Steam Audio/4. Bake Pathing (All Scenes)", priority = 23)]
    static void BakePathingMenu() =>
        Run("Steam Audio pathing baked", () => ForEachScene("Baking pathing (can take minutes)", BakePathing));

    [MenuItem("Tools/Steam Audio/4. Bake Pathing (Open Scene)", priority = 24)]
    static void BakePathingOpenSceneMenu() => Run("Steam Audio pathing baked", () =>
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        BakePathing(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    });

    // every BroAudio sound plays on a pooled AudioPlayer: occlusion on it covers all sounds of the game
    static void SetupAudioPlayer()
    {
        EditPrefab(AudioPlayerPrefab, root =>
        {
            SteamAudioSource source = root.GetComponent<SteamAudioSource>();
            if (source == null)
                source = root.AddComponent<SteamAudioSource>();

            //unchecked, the Steam Audio spatializer swallows Unity's distance attenuation: BroAudio's rolloff/min/max
            //distance were ignored and sounds were heard from anywhere. Curve Driven = the AudioSource curve BroAudio sets
            source.distanceAttenuation = true;
            source.distanceAttenuationInput = DistanceAttenuationInput.CurveDriven;
            source.occlusion = true;
            //Raycast = one ray, all or nothing: the sound cut off at once when a corner hid the source.
            //Volumetric treats the source as a sphere and occludes it gradually as walls cover it
            source.occlusionType = OcclusionType.Volumetric;
            //about a body: bigger, the sphere still poked out past a corner, the direct sound stayed half on and the
            //enemy was heard through the wall at its real position. Pathing fills in the rest, from the corner
            source.occlusionRadius = 0.5f;
            source.occlusionSamples = 16; //max allowed by SteamAudioSettings.maxOcclusionSamples
            source.transmission = true; //a bit of muffled sound still goes through walls/doors (set by the Steam Audio Material)
            source.transmissionType = TransmissionType.FrequencyDependent;
            source.maxTransmissionSurfaces = 8; //default 1 = only the closest wall counts: 5 walls sounded like 1
            //on in the prefab so Steam Audio builds the distance curve model for pathing in Awake;
            //SteamAudioPathingBinder gives it the scene's probe batch (or turns it off when the scene has none)
            source.pathing = true;
            source.pathValidation = true;     //a closed door (dynamic object) cuts the baked paths going through it
            source.findAlternatePaths = true; //...and another way around is searched
            source.applyHRTFToPathing = true; //hear which opening the sound comes from

            //pathing direction resolution (1 = blurry, hard to tell the sound comes from the corner). Not more: CPU per source
            SteamAudioSettings.Singleton.realTimeAmbisonicOrder = 2;
            EditorUtility.SetDirty(SteamAudioSettings.Singleton);

            if (root.GetComponent<SteamAudioPathingBinder>() == null)
                root.AddComponent<SteamAudioPathingBinder>();
            return true;
        });
    }

    // saves the open scenes first (if the user wants), puts them back after
    static void Run(string doneMessage, System.Action task)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        SceneSetup[] openScenes = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            task();
            AssetDatabase.SaveAssets();
            Debug.Log(doneMessage + ".");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (openScenes.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(openScenes);
        }
    }

    static void ForEachScene(string what, System.Action<UnityEngine.SceneManagement.Scene> action)
    {
        for (int i = 0; i < Scenes.Length; i++)
        {
            EditorUtility.DisplayProgressBar("Steam Audio", $"{what}: {Scenes[i]}", (float)i / Scenes.Length);
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(Scenes[i], OpenSceneMode.Single);
            action(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    // false for objects that come from a nested prefab: that prefab sets them up itself
    static bool OwnedBy(GameObject go) => !PrefabUtility.IsPartOfPrefabInstance(go);

    static void EditPrefab(string path, System.Func<GameObject, bool> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (edit(root))
                PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static List<string> FindPrefabs(params string[] folders)
    {
        List<string> paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", folders))
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.Sort();
        return paths;
    }

    static SerializedData GetOrCreateData(string folder, string name)
    {
        EnsureFolder(folder);
        string path = $"{folder}/{name}.asset";
        SerializedData data = AssetDatabase.LoadAssetAtPath<SerializedData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<SerializedData>();
            AssetDatabase.CreateAsset(data, path);
        }
        return data;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
