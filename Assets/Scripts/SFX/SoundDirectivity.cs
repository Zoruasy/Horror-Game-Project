using UnityEngine;

public class SoundDirectivity : MonoBehaviour
{
    [Range(0f, 1f)] public float dipoleWeight = 0.3f;
    [Range(0f, 4f)] public float dipolePower = 1f;
}
