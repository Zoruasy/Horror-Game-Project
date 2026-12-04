using UnityEngine;

[DisallowMultipleComponent]
public sealed class GodMode : MonoBehaviour
{
    public bool IsEnabled { get; private set; }

    public void Toggle()
    {
        if (Application.isEditor || Debug.isDebugBuild)
            IsEnabled = !IsEnabled;
    }

    public static bool Protects(Component target)
    {
        var mode = target.GetComponentInParent<GodMode>();
        return mode && mode.isActiveAndEnabled && mode.IsEnabled;
    }
}
