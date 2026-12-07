using SteamAudio;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// On the pooled BroAudio AudioPlayer (added by Tools/Steam Audio/1. Setup Audio Player).
/// Steam Audio pathing needs the probe batch of the loaded scene, which the prefab can't reference:
/// this hands it over, or turns pathing off when the scene has none (menus).
/// </summary>
[RequireComponent(typeof(SteamAudioSource))]
public class SteamAudioPathingBinder : MonoBehaviour
{
    static SteamAudioProbeBatch sceneBatch;
    static bool searched;

    //Steam Audio pathing has no loss around corners: the sound was as loud as if the enemy was in view.
    //Real sound loses several dB bending around a corner (set on the AudioPlayer prefab)
    [SerializeField, Range(0f, 1f)] float pathingGain = 0.8f;

    SteamAudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ListenSceneLoads()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode) => searched = false;

    void Awake() => source = GetComponent<SteamAudioSource>();

    //not in OnEnable: Steam Audio's Awake must see pathing on (it builds the distance curve model then).
    //Update always runs before Steam Audio's LateUpdate reads it
    void Update()
    {
        if (!searched)
        {
            sceneBatch = FindAnyObjectByType<SteamAudioProbeBatch>();
            searched = true;
        }

        //pathing on with no batch = Steam Audio warning, so off in scenes without probes (menus)
        source.pathingProbeBatch = sceneBatch;
        source.pathing = sceneBatch != null;

        //when the source is in view, Steam Audio pathing also renders the direct path: with the direct sound
        //it played twice as loud. Pathing only fills in what walls block (occlusionValue: 1 = in view, 0 = hidden)
        source.pathingMixLevel = (1f - source.occlusionValue) * pathingGain;
    }
}
