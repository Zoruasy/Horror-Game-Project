using System.Collections.Generic;
using System.IO;
using SteamAudio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;

/// <summary>
/// Sets up Steam Audio occlusion, so walls and closed doors block sound and open doors let it through:
/// - every BroAudio sound gets a Steam Audio Source (occlusion + transmission) through the AudioPlayer prefab
/// - the room prefabs get a Steam Audio Geometry on each mesh (the walls), except fake objects
///   (RealityObject "VisibleNormally": fake walls hiding a door, fake doors): sound goes through them
/// - each door leaf (hinge) gets a Steam Audio Dynamic Object, so the geometry follows it when it opens
/// - the walls of each game scene and the door leaves are exported to Steam Audio data assets
/// Safe to run again: run it after changing the walls, the doors or the game scenes (the export is not automatic).
/// </summary>
public static class SteamAudioOcclusionSetup
{
    const string AudioPlayerPrefab = "Assets/BroAudio/Resources/AudioPlayer.prefab";
    const string MaterialsFolder = "Assets/Plugins/SteamAudio/Resources/Materials/";
    const string DoorFolder = "Assets/Scripts/Environment/Door";
    const string DoorDataFolder = "Assets/Scripts/Environment/Door/SteamAudio";

    static readonly string[] WallFolders =
    {
        "Assets/Scripts/Environment/LevelPrefabs/RoomPrefabs",
        "Assets/Scripts/Environment/LevelPrefabs/WholePrefabs",
    };

    static readonly string[] Scenes =
    {
        "Assets/Scenes/Game/Section 1.unity",
        "Assets/Scenes/Game/Section 2.unity",
        "Assets/Scenes/Game/Section 3.unity",
    };

    [MenuItem("Tools/Steam Audio/Setup Occlusion")]
    static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        SceneSetup[] openScenes = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            SetupAudioPlayer();

            foreach (string path in FindPrefabs(WallFolders))
                EditPrefab(path, root => AddGeometry(root, null));

            List<string> doorPrefabs = FindPrefabs(DoorFolder);
            foreach (string path in doorPrefabs)
                EditPrefab(path, root => SetupDoors(root, path));
            AssetDatabase.SaveAssets();
            ExportDoors(doorPrefabs);

            for (int i = 0; i < Scenes.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Steam Audio", "Exporting " + Scenes[i], (float)i / Scenes.Length);
                ExportScene(Scenes[i]);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Steam Audio occlusion set up. Run Tools/Steam Audio/Setup Occlusion again after changing walls, doors or scenes.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (openScenes.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(openScenes);
        }
    }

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
            source.occlusionType = OcclusionType.Raycast;
            source.transmission = true; //a bit of muffled sound still goes through walls/doors (set by the Steam Audio Material)
            source.transmissionType = TransmissionType.FrequencyDependent;
            source.maxTransmissionSurfaces = 8; //default 1 = only the closest wall counts: 5 walls sounded like 1
            return true;
        });
    }

    // a Steam Audio Geometry on each mesh this prefab owns (meshes of nested prefabs are set up by their own prefab)
    // fake objects (fake walls, passage walls: RealityObject "VisibleNormally") get none, so they don't block sound
    static bool AddGeometry(GameObject root, SteamAudioMaterial forcedMaterial)
    {
        bool changed = false;
        HashSet<Renderer> fakeRenderers = FakeRenderers(root);
        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            GameObject go = meshRenderer.gameObject;
            if (!OwnedBy(go) || go.GetComponent<MeshFilter>() == null)
                continue;

            SteamAudioGeometry geometry = go.GetComponent<SteamAudioGeometry>();
            if (fakeRenderers.Contains(meshRenderer))
            {
                if (geometry != null) //added by an older run of this script
                {
                    Object.DestroyImmediate(geometry);
                    changed = true;
                }
                continue;
            }

            SteamAudioMaterial material = forcedMaterial != null ? forcedMaterial : MaterialFor(root, meshRenderer);
            if (geometry == null)
                geometry = go.AddComponent<SteamAudioGeometry>();
            else if (geometry.material == material)
                continue;

            geometry.material = material; //also fixes the material set by an older run
            changed = true;
        }
        return changed;
    }

    // renderers that are not part of reality: shown normally, hidden during the flash
    static HashSet<Renderer> FakeRenderers(GameObject root)
    {
        HashSet<Renderer> fake = new HashSet<Renderer>();
        foreach (RealityObject realityObject in root.GetComponentsInChildren<RealityObject>(true))
        {
            UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(realityObject);
            if (serialized.FindProperty("mode").intValue != (int)RevealMode.VisibleNormally)
                continue;

            SerializedProperty renderers = serialized.FindProperty("realObjectRenderers");
            for (int i = 0; i < renderers.arraySize; i++)
                if (renderers.GetArrayElementAtIndex(i).objectReferenceValue is Renderer fakeRenderer)
                    fake.Add(fakeRenderer);
        }
        return fake;
    }

    // a moving leaf must be a Dynamic Object, otherwise its geometry stays where it was exported (closed)
    static bool SetupDoors(GameObject root, string prefabPath)
    {
        bool changed = AddGeometry(root, Load("Wood")); //first, so fake door leaves are known (no geometry)
        int leafIndex = 0;
        foreach (MonoBehaviour door in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!(door is Door || door is DoorSlide) || !OwnedBy(door.gameObject))
                continue;

            foreach (Transform hinge in Hinges(door))
            {
                string folder = Path.GetFileName(Path.GetDirectoryName(prefabPath));
                string prefab = Path.GetFileNameWithoutExtension(prefabPath);
                string assetName = $"{folder}_{prefab}_{leafIndex}"; //unique: Steam Audio shares dynamic objects by asset name
                leafIndex++;

                SteamAudioDynamicObject dynamicObject = hinge.GetComponent<SteamAudioDynamicObject>();

                //fake door (not part of reality): nothing to block sound, and an empty dynamic object crashes Play
                if (hinge.GetComponentsInChildren<SteamAudioGeometry>(true).Length == 0)
                {
                    if (dynamicObject != null)
                    {
                        Object.DestroyImmediate(dynamicObject);
                        AssetDatabase.DeleteAsset($"{DoorDataFolder}/{assetName}.asset");
                        changed = true;
                    }
                    continue;
                }

                if (dynamicObject == null)
                {
                    dynamicObject = hinge.gameObject.AddComponent<SteamAudioDynamicObject>();
                    changed = true;
                }

                if (dynamicObject.asset == null)
                {
                    dynamicObject.asset = GetOrCreateData(DoorDataFolder, assetName);
                    changed = true;
                }
            }
        }

        return changed;
    }

    // same rule as Door/DoorSlide: no leaves set = the door itself moves
    static IEnumerable<Transform> Hinges(MonoBehaviour door)
    {
        SerializedProperty leaves = new UnityEditor.SerializedObject(door) /*SteamAudio also has a SerializedObject*/.FindProperty("leaves");
        if (leaves == null || leaves.arraySize == 0)
        {
            yield return door.transform;
            yield break;
        }

        for (int i = 0; i < leaves.arraySize; i++)
        {
            Transform hinge = leaves.GetArrayElementAtIndex(i).FindPropertyRelative("hinge").objectReferenceValue as Transform;
            yield return hinge != null ? hinge : door.transform;
        }
    }

    static void ExportDoors(List<string> doorPrefabs)
    {
        HashSet<SerializedData> exported = new HashSet<SerializedData>(); //nested doors share the asset of their base door
        foreach (string path in doorPrefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                //ProBuilder meshes are not saved in the prefab (rebuilt on load): build them, or the export finds no triangles
                foreach (ProBuilderMesh proBuilderMesh in root.GetComponentsInChildren<ProBuilderMesh>(true))
                {
                    proBuilderMesh.ToMesh();
                    proBuilderMesh.Refresh();
                }

                foreach (SteamAudioDynamicObject dynamicObject in root.GetComponentsInChildren<SteamAudioDynamicObject>(true))
                {
                    if (dynamicObject.asset == null || !exported.Add(dynamicObject.asset))
                        continue;

                    SteamAudioManager.ExportDynamicObject(dynamicObject, false);
                    EditorUtility.SetDirty(dynamicObject.asset);

                    //Steam Audio crashes Unity (native segfault) on Play when it loads an empty dynamic object asset
                    if (dynamicObject.asset.data == null || dynamicObject.asset.data.Length == 0)
                        Debug.LogError($"Steam Audio: nothing exported for {path} ({dynamicObject.name}), Play will crash. " +
                                       "Give the door leaf a visible mesh or remove its Steam Audio Dynamic Object.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root); //not saved: the built meshes must not end up in the prefab
            }
        }
    }

    // the static geometry (walls) of a scene goes in one asset, next to the scene (like its NavMesh)
    static void ExportScene(string scenePath)
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        SteamAudioStaticMesh staticMesh = null;
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            staticMesh = rootObject.GetComponentInChildren<SteamAudioStaticMesh>(true);
            if (staticMesh != null)
                break;
        }
        if (staticMesh == null)
            staticMesh = new GameObject("Steam Audio Static Mesh").AddComponent<SteamAudioStaticMesh>();

        if (staticMesh.asset == null)
            staticMesh.asset = GetOrCreateData(Path.ChangeExtension(scenePath, null), scene.name + "_SteamAudio");
        staticMesh.sceneNameWhenExported = scene.name;

        SteamAudioManager.ExportScene(scene, false);
        EditorUtility.SetDirty(staticMesh.asset);
        if (staticMesh.asset.data == null || staticMesh.asset.data.Length == 0)
            Debug.LogError($"Steam Audio: no walls exported for {scenePath}, Play will crash. Remove its Steam Audio Static Mesh object.");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static SteamAudioMaterial MaterialFor(GameObject root, MeshRenderer meshRenderer)
    {
        string names = (root.name + " " + meshRenderer.name + " " +
                        (meshRenderer.sharedMaterial != null ? meshRenderer.sharedMaterial.name : "")).ToLowerInvariant();

        //everything else is concrete, even the "Wood Floor": floors/walls lead to the outside of the map, sound must not pass
        return Load(names.Contains("glass") ? "Glass" : "Concrete");
    }

    static SteamAudioMaterial Load(string material) =>
        AssetDatabase.LoadAssetAtPath<SteamAudioMaterial>(MaterialsFolder + material + ".asset");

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
