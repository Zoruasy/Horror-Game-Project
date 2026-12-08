using System.Collections.Generic;
using System.IO;
using SteamAudio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;

// Steam Audio materials on the walls and doors, door leaves as Dynamic Objects, export of all that (see SteamAudioSetup)
public static partial class SteamAudioSetup
{
    const string MaterialsFolder = "Assets/Plugins/SteamAudio/Resources/Materials/";
    const string DoorFolder = "Assets/Scripts/Environment/Door";
    const string DoorDataFolder = "Assets/Scripts/Environment/Door/SteamAudio";

    static readonly string[] WallFolders =
    {
        "Assets/Scripts/Environment/LevelPrefabs/RoomPrefabs",
        "Assets/Scripts/Environment/LevelPrefabs/WholePrefabs",
    };

    static void AssignMaterials()
    {
        foreach (string path in FindPrefabs(WallFolders))
            EditPrefab(path, root => AddGeometry(root, null));
        foreach (string path in FindPrefabs(DoorFolder))
            EditPrefab(path, root => SetupDoors(root, path));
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
            //catwalk: open metal grating, sound from below must reach the player on it
            if (fakeRenderers.Contains(meshRenderer) || meshRenderer.name.ToLowerInvariant().Contains("catwalk"))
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

    static void ExportDoors()
    {
        AssetDatabase.SaveAssets(); //the door prefabs, before loading them
        List<string> doorPrefabs = FindPrefabs(DoorFolder);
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
    static void ExportScene(UnityEngine.SceneManagement.Scene scene)
    {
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
            staticMesh.asset = GetOrCreateData(Path.ChangeExtension(scene.path, null), scene.name + "_SteamAudio");
        staticMesh.sceneNameWhenExported = scene.name;

        SteamAudioManager.ExportScene(scene, false);
        EditorUtility.SetDirty(staticMesh.asset);
        if (staticMesh.asset.data == null || staticMesh.asset.data.Length == 0)
            Debug.LogError($"Steam Audio: no walls exported for {scene.path}, Play will crash. Remove its Steam Audio Static Mesh object.");
    }
}
