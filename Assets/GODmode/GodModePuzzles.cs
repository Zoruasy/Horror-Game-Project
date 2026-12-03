using UnityEngine;

internal static class GodModePuzzles
{
    internal static void SolveLoadedPuzzles()
    {
        if (!Application.isPlaying || (!Application.isEditor && !Debug.isDebugBuild))
            return;

        foreach (var puzzle in Object.FindObjectsByType<VialPuzzleManager>(FindObjectsSortMode.None))
            puzzle.CompleteForDebug();

        foreach (var breaker in Object.FindObjectsByType<Breaker>(FindObjectsSortMode.None))
            breaker.SetStep(breaker.MaxStep);

        foreach (var puzzle in Object.FindObjectsByType<OscilloscopeController>(FindObjectsSortMode.None))
            puzzle.CompleteForDebug();

        foreach (var keypad in Object.FindObjectsByType<WorldKeypad>(FindObjectsSortMode.None))
            keypad.CompleteForDebug();

        foreach (var codeLock in Object.FindObjectsByType<CodeLock>(FindObjectsSortMode.None))
            codeLock.CompleteForDebug();
    }
}
