using UnityEngine;

[RequireComponent(typeof(Collider))]
public class LightTrigger : MonoBehaviour
{
    [Tooltip("Leave empty = all children lights")]
    [SerializeField] Light[] lights;
    [Tooltip("Unlit lamp bulbs, turned black while the lights are off")]
    [SerializeField] Renderer[] bulbs;
    [SerializeField] string playerTag = "Player";
    [SerializeField] string enemyTag = "Enemy";

    int occupants;
    MaterialPropertyBlock bulbOff;

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        if (lights == null || lights.Length == 0)
            lights = GetComponentsInChildren<Light>();

        bulbOff = new MaterialPropertyBlock();
        bulbOff.SetColor("_BaseColor", Color.black);
        SetLights(false);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsValid(other)) return;
        occupants++;
        SetLights(true);
    }

    void OnTriggerExit(Collider other)
    {
        if (!IsValid(other)) return;
        occupants = Mathf.Max(0, occupants - 1);
        if (occupants == 0) SetLights(false);
    }

    bool IsValid(Collider other)
    {
        return other.CompareTag(playerTag) || other.CompareTag(enemyTag);
    }

    void SetLights(bool on)
    {
        foreach (Light l in lights) l.enabled = on;
        if (bulbs == null) return;
        foreach (Renderer r in bulbs) r.SetPropertyBlock(on ? null : bulbOff);
    }
}