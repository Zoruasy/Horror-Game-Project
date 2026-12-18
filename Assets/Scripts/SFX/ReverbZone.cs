using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// Trigger volume: while the player is inside, MainAudioMixer blends to this zone's reverb snapshot.
// Overlapping zones: the last one entered wins. Leaving every zone goes back to the "Outdoor" snapshot.
[RequireComponent(typeof(Collider))]
public class ReverbZone : MonoBehaviour
{
    const string OutsideSnapshot = "Outdoor";

    [Tooltip("Snapshot of MainAudioMixer (Assets/Resources) used inside this zone.")]
    [SerializeField] AudioMixerSnapshot snapshot;
    [Tooltip("Seconds to blend into / out of the zone's reverb.")]
    [SerializeField] float transitionTime = 1f;

    static readonly List<ReverbZone> zonesWithPlayer = new();

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (!snapshot || !other.CompareTag("Player")) return;
        zonesWithPlayer.Remove(this);
        zonesWithPlayer.Add(this);
        snapshot.TransitionTo(transitionTime);
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) Leave();
    }

    void OnDisable() => Leave();

    void Leave()
    {
        if (!zonesWithPlayer.Remove(this)) return;
        AudioMixerSnapshot next = zonesWithPlayer.Count > 0
            ? zonesWithPlayer[^1].snapshot
            : snapshot.audioMixer.FindSnapshot(OutsideSnapshot);
        if (next) next.TransitionTo(transitionTime);
    }
}
