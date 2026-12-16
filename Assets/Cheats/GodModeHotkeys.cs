using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(GodMode))]
public sealed class GodModeHotkeys : MonoBehaviour
{
    GodMode godMode;

    void Awake()
    {
        godMode = GetComponent<GodMode>();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.f8Key.wasPressedThisFrame)
            godMode.Toggle();

        if (keyboard.f9Key.wasPressedThisFrame)
            GodModePuzzles.SolveLoadedPuzzles();
    }

    void OnGUI()
    {
        if (godMode.IsEnabled)
            GUI.Box(new Rect(12f, Screen.height - 42f, 160f, 30f), "GOD MODE ON · F8");
    }
}
