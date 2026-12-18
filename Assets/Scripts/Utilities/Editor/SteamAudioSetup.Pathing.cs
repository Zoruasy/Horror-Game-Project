using System.Collections.Generic;
using System.IO;
using SteamAudio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Steam Audio pathing: probes placed in the map and paths baked between them (see SteamAudioSetup)
public static partial class SteamAudioSetup
{
    const string ProbeBatchName = "Steam Audio Probe Batch";

    // probes on every floor (catwalks included) of the level, then the paths between them, through the exported walls.
    // Doors are dynamic objects, not in the bake: paths go through doorways, a closed door cuts them at runtime
    static void BakePathing(UnityEngine.SceneManagement.Scene scene)
    {
        SteamAudioStaticMesh staticMesh = Object.FindAnyObjectByType<SteamAudioStaticMesh>(FindObjectsInactive.Include);
        if (staticMesh == null || staticMesh.asset == null || staticMesh.asset.data == null || staticMesh.asset.data.Length == 0)
        {
            Debug.LogError($"Steam Audio: walls of {scene.name} not exported, no pathing baked. Run Tools/Steam Audio/Export Geometry first.");
            return;
        }

        SteamAudioProbeBatch batch = Object.FindAnyObjectByType<SteamAudioProbeBatch>(FindObjectsInactive.Include);
        if (batch == null)
            batch = new GameObject(ProbeBatchName).AddComponent<SteamAudioProbeBatch>();
        if (batch.asset == null)
            batch.asset = GetOrCreateData(Path.ChangeExtension(scene.path, null), scene.name + "_SteamAudioProbes");

        //the probe box is a unit cube scaled by the transform: make it cover the whole level
        Bounds level = new Bounds();
        bool first = true;
        foreach (SteamAudioGeometry geometry in Object.FindObjectsByType<SteamAudioGeometry>(FindObjectsSortMode.None))
            if (geometry.TryGetComponent(out Renderer renderer))
            {
                if (first) level = renderer.bounds; else level.Encapsulate(renderer.bounds);
                first = false;
            }
        batch.transform.SetPositionAndRotation(level.center, Quaternion.identity);
        batch.transform.localScale = level.size + UnityEngine.Vector3.one * 2f;

        //not Steam Audio's "Uniform Floor": it also puts probes on the roofs (outside the map) and at 1.5 m in vents
        //(above their ceiling), so no path through them. Placed here instead, see PlaceProbes
        List<Sphere> spheres = PlaceProbes(level);
        UnityEditor.SerializedObject serializedBatch = new UnityEditor.SerializedObject(batch);
        SerializedProperty probeSpheres = serializedBatch.FindProperty("mProbeSpheres"); //shown as gizmos, select the batch
        probeSpheres.arraySize = spheres.Count;
        for (int i = 0; i < spheres.Count; i++)
        {
            SerializedProperty sphere = probeSpheres.GetArrayElementAtIndex(i);
            sphere.FindPropertyRelative("center.x").floatValue = spheres[i].center.x;
            sphere.FindPropertyRelative("center.y").floatValue = spheres[i].center.y;
            sphere.FindPropertyRelative("center.z").floatValue = spheres[i].center.z;
            sphere.FindPropertyRelative("radius").floatValue = spheres[i].radius;
        }
        serializedBatch.ApplyModifiedPropertiesWithoutUndo();
        batch.ResetLayers();

        //probes 0.5 m apart in vents: Steam Audio's default 1 m visibility radius would sample mostly inside the vent walls
        //and find no path between them. Also used at runtime by path validation
        SteamAudioSettings.Singleton.bakingVisibilityRadius = 0.25f;
        //default 1000 m = every probe pair of the level: bake time and data grow with the square of the probe count.
        //Sounds are not heard past ~50 m of path anyway
        SteamAudioSettings.Singleton.bakingVisibilityRange = 50f;
        SteamAudioSettings.Singleton.bakingPathRange = 50f;
        EditorUtility.SetDirty(SteamAudioSettings.Singleton);

        SteamAudioManager.Initialize(ManagerInitReason.Baking);
        try
        {
            //same as Steam Audio's Baker, but synchronous so the scenes can be baked one after the other
            SteamAudioManager.LoadScene(scene, SteamAudioManager.Context, false);
            StaticMesh walls = new StaticMesh(SteamAudioManager.Context, SteamAudioManager.CurrentScene, staticMesh.asset);
            walls.AddToScene(SteamAudioManager.CurrentScene);
            SteamAudioManager.CurrentScene.Commit();
            walls.Release();

            ProbeBatch probes = new ProbeBatch(SteamAudioManager.Context);
            foreach (Sphere sphere in spheres)
                probes.AddProbe(sphere);
            probes.Commit();
            BakedDataIdentifier pathingId = new BakedDataIdentifier { type = BakedDataType.Pathing, variation = BakedDataVariation.Dynamic };
            SteamAudioSettings settings = SteamAudioSettings.Singleton;
            PathBakeParams bake = new PathBakeParams
            {
                scene = SteamAudioManager.CurrentScene.Get(),
                probeBatch = probes.Get(),
                identifier = pathingId,
                numSamples = settings.bakingVisibilitySamples,
                radius = settings.bakingVisibilityRadius,
                threshold = settings.bakingVisibilityThreshold,
                visRange = settings.bakingVisibilityRange,
                pathRange = settings.bakingPathRange,
                numThreads = SteamAudioManager.Singleton.NumThreadsForCPUCorePercentage(settings.bakedPathingCPUCoresPercentage),
            };
            //never null: Steam Audio calls it without checking (null = native crash)
            ProgressCallback progress = (value, userData) => { };
            API.iplPathBakerBake(SteamAudioManager.Context.Get(), ref bake, progress, System.IntPtr.Zero);
            System.GC.KeepAlive(progress);

            batch.probeDataSize = probes.Save(batch.asset);
            batch.AddOrUpdateLayer(batch.gameObject, pathingId, (int)probes.GetDataSize(pathingId));
            probes.Release();
            EditorUtility.SetDirty(batch.asset);
            Debug.Log($"Steam Audio: pathing baked for {scene.name} ({batch.GetNumProbes()} probes).");
        }
        finally
        {
            SteamAudioManager.ShutDown();
            Object.DestroyImmediate(SteamAudioManager.Singleton.gameObject);
        }
    }

    // probes inside the map only: above each floor (stacked floors and catwalks too) that has a ceiling over it.
    // No ceiling = roof or outside the map: no probe. Rooms: every 1 m at ear height (1.5 m).
    // Steam Audio renders a path from the direction of the next probe on it: 2 m apart, that probe could sit next to
    // the enemy behind the corner, and the sound seemed to come through the wall. Closer probes = closer to the corner
    // Low spaces (vents): every 0.5 m, halfway up, so the sound can find its way through them
    static List<Sphere> PlaceProbes(Bounds level)
    {
        const float RoomSpacing = 1f, VentSpacing = 0.5f, EarHeight = 1.5f, LowSpace = 2f, MinClearance = 0.3f;
        //a probe must contain the sources around it, also at floor level (enemy feet) 1.5 m below it.
        //Probes behind a wall are skipped by Steam Audio (checked from the source/listener to the probe)
        const float RoomRadius = 1.75f;
        int roomEvery = Mathf.RoundToInt(RoomSpacing / VentSpacing);

        Physics.SyncTransforms();
        List<Sphere> probes = new List<Sphere>();
        float top = level.max.y + 1f;
        int countX = Mathf.CeilToInt(level.size.x / VentSpacing), countZ = Mathf.CeilToInt(level.size.z / VentSpacing);
        for (int x = 0; x <= countX; x++)
        for (int z = 0; z <= countZ; z++)
        {
            UnityEngine.Vector3 column = new UnityEngine.Vector3(level.min.x + x * VentSpacing, top, level.min.z + z * VentSpacing);
            foreach (RaycastHit floor in Hits(column, UnityEngine.Vector3.down, level.size.y + 2f, false))
            {
                if (floor.normal.y < 0.7f)
                    continue; //underside of a slab, wall side

                RaycastHit[] ceiling = Hits(floor.point + UnityEngine.Vector3.up * 0.01f, UnityEngine.Vector3.up, top - floor.point.y, true);
                if (ceiling.Length == 0)
                    continue; //roof: outside the map
                float clearance = ceiling[0].distance;
                if (clearance < MinClearance)
                    continue; //top of a wall under the roof

                bool vent = clearance < LowSpace;
                if (!vent && (x % roomEvery != 0 || z % roomEvery != 0))
                    continue;

                UnityEngine.Vector3 position = floor.point + UnityEngine.Vector3.up * (vent ? clearance / 2f : EarHeight);
                probes.Add(new Sphere { center = Common.ConvertVector(position), radius = vent ? VentSpacing : RoomRadius });
            }
        }
        return probes;
    }

    // nearest first. Never the doors (they open), characters or physics props.
    // wallsOnly: the exported walls/roofs (Steam Audio Geometry); else any static collider (floors, catwalks)
    static RaycastHit[] Hits(UnityEngine.Vector3 origin, UnityEngine.Vector3 direction, float distance, bool wallsOnly)
    {
        List<RaycastHit> hits = new List<RaycastHit>();
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            Collider collider = hit.collider;
            if (collider is UnityEngine.CharacterController || collider.attachedRigidbody != null || collider.GetComponentInParent<SteamAudioDynamicObject>() != null)
                continue;
            if (!wallsOnly || collider.GetComponentInParent<SteamAudioGeometry>() != null)
                hits.Add(hit);
        }
        hits.Sort((a, b) => a.distance.CompareTo(b.distance));
        return hits.ToArray();
    }
}
