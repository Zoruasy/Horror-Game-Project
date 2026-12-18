using Ami.BroAudio.Runtime;
using SteamAudio;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// On the pooled BroAudio AudioPlayer (added by Tools/Steam Audio/1. Setup Audio Player).
/// Steam Audio pathing needs the probe batch of the loaded scene, which the prefab can't reference:
/// this hands it over, or turns pathing off when the scene has none (menus).
/// </summary>
[RequireComponent(typeof(SteamAudioSource))]
[DefaultExecutionOrder(100)] //after BroAudio's SoundManager (0), before SteamAudioSource (200) sends the parameters
public class SteamAudioPathingBinder : MonoBehaviour
{
    static SteamAudioProbeBatch sceneBatch;
    static SteamAudioStaticMesh sceneWalls;
    static float wallsInAt;
    static bool searched;

    //Steam Audio loads the walls in the background when the scene starts, and uses them only after the next scene
    //commit: until then nothing blocks sound and every enemy around was heard. 3D sounds stay silent until then, fade in.
    //(Each source is also silent until Steam Audio simulated it, see PROJECT PATCH in SteamAudioSource)
    const float WallsSettleTime = 0.25f, FadeInTime = 0.5f;
    const float WallsWarningTime = 5f;
    static float sceneStartedAt;
    static bool slowWallsWarned;

    //Steam Audio pathing has no loss around corners: the sound was as loud as if the enemy was in view.
    //Real sound loses several dB bending around a corner (set on the AudioPlayer prefab)
    [SerializeField, Range(0f, 1f)] float pathingGain = 0.8f;

    SteamAudioSource source;
    AudioSource audioSource;
    AudioPlayer player;
    float lastAudible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ListenSceneLoads()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode) => searched = false;

    void Awake()
    {
        source = GetComponent<SteamAudioSource>();
        source.pathingProbeBatchFromScript = true; //batch given in LateUpdate: no "batch not set" warning before
        player = GetComponent<AudioPlayer>();
    }

    //not in OnEnable: Steam Audio's Awake must see pathing on (it builds the distance curve model then).
    //LateUpdate: BroAudio starts its sounds in its LateUpdate. In Update, a sound started this frame was still set up as
    //the idle 2D player (no attenuation): enemies breathing at full volume at the scene start
    void LateUpdate()
    {
        if (!searched)
        {
            sceneBatch = FindAnyObjectByType<SteamAudioProbeBatch>();
            sceneWalls = FindAnyObjectByType<SteamAudioStaticMesh>();
            wallsInAt = -1f;
            sceneStartedAt = Time.unscaledTime;
            slowWallsWarned = false;
            searched = true;
        }

        float audible = 1f; //no walls in this scene (menus): nothing to wait for
        if (sceneWalls != null && sceneWalls.isActiveAndEnabled && sceneWalls.asset != null) //no asset/disabled: never in, don't stay silent
        {
            if (wallsInAt < 0f && sceneWalls.IsInScene)
                wallsInAt = Time.unscaledTime;
            //no "play anyway" after a while: without the walls, every enemy of the map is heard through them
            if (wallsInAt < 0f && !slowWallsWarned && Time.unscaledTime - sceneStartedAt > WallsWarningTime)
            {
                slowWallsWarned = true;
                Debug.LogWarning($"Steam Audio: walls still not used {WallsWarningTime} s after the scene start, 3D sounds silent until then. " +
                                 "Its simulation thread is never idle (pathing too heavy?).");
            }
            audible = wallsInAt < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - wallsInAt - WallsSettleTime) / FadeInTime);
        }
        //2D sounds (HUD voice, player sounds): BroAudio parks them at the world origin, and Steam Audio attenuated,
        //occluded and pathed them as if they were played there (HUD voice inaudible). Its direct effect is for 3D sounds only
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        bool is3D = audioSource.spatialBlend > 0f;
        source.distanceAttenuation = source.airAbsorption = source.occlusion = source.transmission = is3D;

        source.directMixLevel = is3D ? audible : 1f;
        lastAudible = audible;

        //pathing on with no batch = Steam Audio warning, so off in scenes without probes (menus).
        //Only for sounds that can be heard: pathing every enemy of the map kept Steam Audio's simulation thread always
        //busy, and the walls (committed only when it is idle) were never used: sounds went through all walls
        source.pathingProbeBatch = sceneBatch;
        source.pathing = is3D && sceneBatch != null && CanBeHeard();

        //voices are louder in front of the enemy (SoundDirectivity on what the sound follows). BroAudio only moves the
        //player to its target: turned here so Steam Audio knows which way the source faces
        Transform target = player != null ? player.FollowTarget : null;
        SoundDirectivity voice = target != null && target.TryGetComponent(out SoundDirectivity directivity) ? directivity : null;
        if (target != null)
            transform.rotation = target.rotation;
        source.directivity = voice != null;
        if (voice != null)
        {
            source.dipoleWeight = voice.dipoleWeight;
            source.dipolePower = voice.dipolePower;
        }

        //when the source is in view, Steam Audio pathing also renders the direct path: with the direct sound
        //it played twice as loud. Pathing only fills in what walls block (occlusionValue: 1 = in view, 0 = hidden)
        source.pathingMixLevel = (1f - source.occlusionValue) * pathingGain * audible;
    }

    bool CanBeHeard()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        Transform listener = Camera.main != null ? Camera.main.transform : null;
        return audioSource.isPlaying && (listener == null ||
            (listener.position - transform.position).sqrMagnitude < audioSource.maxDistance * audioSource.maxDistance);
    }

#if UNITY_EDITOR
    // debug, Scene view in Play mode (or Game view with Gizmos on): a line from each playing 3D sound to the listener.
    // Green = heard directly (nothing in between), red = blocked by walls (only pathing + a bit through the walls),
    // grey = not simulated by Steam Audio yet: silent (its occlusion value is not its own yet)
    void OnDrawGizmos()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        if (!Application.isPlaying || source == null || listener == null || !audioSource.isPlaying || audioSource.spatialBlend < 0.5f)
            return;

        Gizmos.color = source.IsSimulated ? Color.Lerp(Color.red, Color.green, source.occlusionValue) : Color.grey;
        Gizmos.DrawLine(transform.position, listener.transform.position);

        //what Unity's colliders say on the same line: "clear" while Steam Audio says direct = a real hole in the walls
        //(or a wall without collider); "blocked by X" while Steam Audio says direct = X is missing from the export
        string unity = Physics.Linecast(listener.transform.position, transform.position + UnityEngine.Vector3.up * 0.1f,
            out RaycastHit hit, Physics.AllLayers, QueryTriggerInteraction.Ignore)
            && hit.distance < UnityEngine.Vector3.Distance(listener.transform.position, transform.position) - 1f //not the enemy's own body
            ? "blocked by " + hit.collider.name : "clear";
        UnityEditor.Handles.Label(transform.position + UnityEngine.Vector3.up * 2f,
            $"{(audioSource.clip ? audioSource.clip.name : "?")}{(source.IsSimulated ? "" : "  (not simulated yet: silent)")}\n" +
            $"direct {source.occlusionValue:P0}  pathing {source.RenderedPathingMixLevel:P0}  " +
            $"audible {lastAudible:P0}  walls {(sceneWalls == null ? "none" : sceneWalls.IsInScene ? "in" : "loading")}\n{UnityEngine.Vector3.Distance(transform.position, listener.transform.position):0} m (max {audioSource.maxDistance:0})  unity: {unity}");
    }
#endif
}
