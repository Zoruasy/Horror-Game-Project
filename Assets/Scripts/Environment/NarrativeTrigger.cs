using System.Collections.Generic;
using Ami.BroAudio;
using Ami.BroAudio.Data;
using UnityEngine;
using UnityEngine.Events;

// HUD voice line(s), played once: when the player walks into the collider, or through Play() from an event
// (no collider, e.g. WorldKeypad.onAccepted). Disables itself once played, its SaveableEntity keeps it off in the save.
[RequireComponent(typeof(SaveableEntity))]
public class NarrativeTrigger : MonoBehaviour
{
    [Tooltip("Played one after the other")]
    [SerializeField] SoundID[] lines;
    [Tooltip("Walking in only arms it: the lines play when the HUD comes back online after the player turned it off (Eye)")]
    [SerializeField] bool waitForHudReboot;
    [SerializeField] string playerTag = "Player";
    [Tooltip("Also done when the lines are played (e.g. start a sound)")]
    [SerializeField] UnityEvent onPlay;

    static readonly Queue<SoundID> queue = new();
    static IAudioPlayer speaking;
    static int chain;

    EyeController eye;

    void Awake()
    {
        if (TryGetComponent(out Collider trigger)) trigger.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (eye || !other.CompareTag(playerTag)) return;
        if (waitForHudReboot) eye = FindFirstObjectByType<EyeController>();
        if (eye) eye.OnEyeToggled += OnEyeToggled;
        else Play();
    }

    void OnEyeToggled(bool hudOn)
    {
        if (hudOn) Play();
    }

    public void Play()
    {
        if (!gameObject.activeSelf) return; // already played
        if (eye) eye.OnEyeToggled -= OnEyeToggled;
        Debug.Log($"[Narrative] {name}", this);
        Say(lines);
        onPlay.Invoke();
        gameObject.SetActive(false);
    }

    // One HUD voice at a time: new lines wait for the current one to end, interrupt cuts it (death)
    public static void Say(SoundID[] lines, bool interrupt = false)
    {
        if (interrupt)
        {
            queue.Clear();
            speaking?.Stop();
        }
        foreach (SoundID line in lines) queue.Enqueue(line);
        if (interrupt || speaking == null || !speaking.IsActive) PlayNext(++chain);
    }

    static void PlayNext(int id)
    {
        if (id != chain || queue.Count == 0) return;
        speaking = BroAudio.Play(queue.Dequeue()).OnStart(InHead).OnEnd(_ => PlayNext(id));
    }

    static void InHead(IAudioPlayer player)
    {
        if (!GameSettings.VoiceOutput || !BroAudio.TryGetEntityInfo(player.ID, out IReadOnlyAudioEntity entity)) return;
        player.AudioSource.outputAudioMixerGroup = GameSettings.VoiceOutput;
        player.AudioSource.volume = Mathf.Clamp01(entity.MasterVolume * player.CurrentPlayingClip.Volume);
    }
}
