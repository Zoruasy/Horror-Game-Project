using Ami.BroAudio;
using UnityEngine;

[RequireComponent(typeof(Collider), typeof(SaveableEntity))]
public class NarrativeTrigger : MonoBehaviour
{
    [Tooltip("Played one after the other")]
    [SerializeField] SoundID[] lines;
    [Tooltip("Walking in only arms it: the lines play when the HUD comes back online after the player turned it off (Eye)")]
    [SerializeField] bool waitForHudReboot;
    [SerializeField] string playerTag = "Player";

    static SoundID speaking;
    static int sayCount;

    EyeController eye;

    void Awake() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (eye || !other.CompareTag(playerTag)) return;
        if (waitForHudReboot) eye = FindFirstObjectByType<EyeController>();
        if (eye) eye.OnEyeToggled += OnEyeToggled;
        else Fire();
    }

    void OnEyeToggled(bool hudOn)
    {
        if (hudOn) Fire();
    }

    void Fire()
    {
        if (eye) eye.OnEyeToggled -= OnEyeToggled;
        Debug.Log($"[Narrative] {name}", this);
        Say(lines);
        gameObject.SetActive(false);
    }

    public static void Say(params SoundID[] lines)
    {
        int say = ++sayCount;
        BroAudio.Stop(speaking);
        PlayFrom(lines, 0, say);
    }

    static void PlayFrom(SoundID[] lines, int index, int say)
    {
        if (say != sayCount || index >= lines.Length) return;
        speaking = lines[index];
        BroAudio.Play(speaking).OnEnd(_ => PlayFrom(lines, index + 1, say));
    }
}
