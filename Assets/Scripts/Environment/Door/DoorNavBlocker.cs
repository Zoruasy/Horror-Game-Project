using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Door leaves are on the "Navmesh goes through" layer, so the baked navmesh runs through the doorway.
/// This adds a carving NavMeshObstacle to every leaf mesh and only enables it while the door is closed,
/// so enemies can walk through open doors but not through closed ones.
/// </summary>
public class DoorNavBlocker
{
    readonly List<NavMeshObstacle> obstacles = new();

    public DoorNavBlocker(IEnumerable<Transform> leafRoots)
    {
        foreach (Transform root in leafRoots)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (!mesh) continue;

                NavMeshObstacle obstacle = filter.GetComponent<NavMeshObstacle>();
                if (!obstacle)
                {
                    obstacle = filter.gameObject.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.center = mesh.bounds.center;
                    obstacle.size = mesh.bounds.size;
                }
                obstacle.carving = true;
                // don't re-carve every frame while the leaf is swinging/sliding shut
                obstacle.carveOnlyStationary = true;
                // carve quickly once the leaf is shut, so sound behind it cuts out without a noticeable delay (enemy hearing, SoundPropagation)
                obstacle.carvingTimeToStationary = 0.1f;
                obstacles.Add(obstacle);
            }
        }
    }

    public void SetClosed(bool closed)
    {
        foreach (NavMeshObstacle obstacle in obstacles)
            if (obstacle) obstacle.enabled = closed;
    }
}
