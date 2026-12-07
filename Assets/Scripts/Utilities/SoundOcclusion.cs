using UnityEngine;

/// <summary>
/// Mutes a sound source when there is no walkable route between it and the listener.
/// Sound may travel around walls (any open path on the navmesh), but a closed door carves the
/// navmesh shut (see DoorNavBlocker), so a source behind a closed door gives no path and goes silent.
/// Read <see cref="Volume"/> and multiply it into the AudioSource volumes you control.
/// </summary>
public class SoundOcclusion : MonoBehaviour
{
    [Tooltip("Seconds between path checks.")]
    [SerializeField] float checkInterval = 0.15f;
    [Tooltip("Seconds to fade out when a door closes / fade back in when it opens.")]
    [SerializeField] float fadeTime = 0.2f;
    [Tooltip("How many checks in a row must find no path before the sound is muted. Stops one bad check from making the sound flicker.")]
    [SerializeField] int blockedChecksToMute = 2;
    [Tooltip("Beyond this distance (straight line) the sound is inaudible anyway, so no path is calculated.")]
    [SerializeField] float maxCheckDistance = 30f;
    [Tooltip("How far the source and the listener's feet may be from the navmesh.")]
    [SerializeField] float navMeshSearchRadius = 1f;
    [Tooltip("Draws the path in the Scene view: green = audible, red = blocked.")]
    [SerializeField] bool debugDraw;

    /// <summary>0 = blocked by a closed door, 1 = audible.</summary>
    public float Volume { get; private set; } = 1f;

    Transform listener;
    UnityEngine.CharacterController listenerBody; // the player's body, so we can sample from the feet instead of the head
    float targetVolume = 1f;
    float nextCheck;
    int blockedChecks;

    void Update()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + checkInterval;
            UpdateTarget();
        }

        Volume = Mathf.MoveTowards(Volume, targetVolume, Time.deltaTime / Mathf.Max(fadeTime, 0.01f));
    }

    void UpdateTarget()
    {
        if (!listener)
        {
            AudioListener found = FindFirstObjectByType<AudioListener>();
            if (!found) return;
            listener = found.transform;
            listenerBody = found.GetComponentInParent<UnityEngine.CharacterController>();
        }

        Vector3 from = transform.position;
        Vector3 to = ListenerFeet();
        if ((to - from).sqrMagnitude > maxCheckDistance * maxCheckDistance)
            return;

        SoundRoute route = SoundPropagation.Check(from, to, navMeshSearchRadius);
        // listener in the air (jumping) or off the navmesh: keep the last result instead of guessing
        if (route == SoundRoute.Unknown)
            return;

        bool open = route == SoundRoute.Open;

        blockedChecks = open ? 0 : blockedChecks + 1;
        if (open)
            targetVolume = 1f;
        else if (blockedChecks >= blockedChecksToMute)
            targetVolume = 0f;

        if (debugDraw)
            DrawPath(from, to, open);
    }

    // the listener sits on the camera at head height; sampling from there can snap to a table top or
    // another navmesh island close to the head, which gives a false "no path"
    Vector3 ListenerFeet()
    {
        if (!listenerBody)
            return listener.position;

        Bounds body = listenerBody.bounds;
        return new Vector3(body.center.x, body.min.y, body.center.z);
    }

    void DrawPath(Vector3 from, Vector3 to, bool open)
    {
        Color color = open ? Color.green : Color.red;
        Vector3[] corners = SoundPropagation.LastPath.corners;
        for (int i = 1; i < corners.Length; i++)
            Debug.DrawLine(corners[i - 1], corners[i], color, checkInterval);

        // markers on the start/end points
        Debug.DrawLine(from, from + Vector3.up * 2f, color, checkInterval);
        Debug.DrawLine(to, to + Vector3.up * 2f, color, checkInterval);
    }
}
