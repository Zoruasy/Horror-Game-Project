using UnityEngine;
using UnityEngine.AI;

public enum SoundRoute
{
    Open,    // walkable route between the two points: sound gets through (also around walls)
    Blocked, // no route, e.g. a closed door carved the navmesh shut (see DoorNavBlocker)
    Unknown  // one of the points isn't near the navmesh (e.g. mid-jump), so we can't tell
}

/// <summary>
/// Decides whether sound can travel between two points by following the navmesh.
/// Used by the enemy hearing the player (enemyChase). What the player hears is occluded by Steam Audio (Tools/Steam Audio menus, see SteamAudioSetup).
/// </summary>
public static class SoundPropagation
{
    static NavMeshPath path;

    /// <summary>The path of the last Check, for debug drawing.</summary>
    public static NavMeshPath LastPath => path;

    /// <param name="from">Floor position of one side (feet, not head height: a head can snap to a table top).</param>
    /// <param name="to">Floor position of the other side.</param>
    /// <param name="searchRadius">How far each point may be from the navmesh.</param>
    public static SoundRoute Check(Vector3 from, Vector3 to, float searchRadius = 1f)
    {
        path ??= new NavMeshPath();

        if (!NavMesh.SamplePosition(from, out NavMeshHit fromHit, searchRadius, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(to, out NavMeshHit toHit, searchRadius, NavMesh.AllAreas))
            return SoundRoute.Unknown;

        NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, path);
        return path.status == NavMeshPathStatus.PathComplete ? SoundRoute.Open : SoundRoute.Blocked;
    }
}
