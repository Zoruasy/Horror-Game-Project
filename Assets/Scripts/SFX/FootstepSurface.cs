using Ami.BroAudio;
using UnityEngine;

public class FootstepSurface : MonoBehaviour
{
    public SoundID footstep;
    [Tooltip("Leave empty to keep the player's default landing sound.")]
    public SoundID landing;
}
