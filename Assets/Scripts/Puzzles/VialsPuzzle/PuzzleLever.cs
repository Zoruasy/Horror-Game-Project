using UnityEngine;

/// <summary>
/// Sliding lever for the vial puzzle: each step adds 'amountPerStep' to each vial.
/// E.g. 7 breakpoints = steps 0 to 6. Dragging, handle and events live in Lever.
/// </summary>
public class PuzzleLever : Lever
{
    [Header("Vials")]
    [Tooltip("Per vial: value change per step (e.g. 1 or 0.5). Same order as the vials in VialPuzzleManager. Can be negative.")]
    public float[] amountPerStep = new float[3];

    ElectrocutionPuzzleSequence powerSource;
    VialPuzzleManager puzzleManager;
    bool isLocked;

    public void SetPowerSource(ElectrocutionPuzzleSequence source)
    {
        powerSource = source;
    }

    public void SetPuzzleManager(VialPuzzleManager manager)
    {
        puzzleManager = manager;
        if (puzzleManager != null && puzzleManager.IsSolved)
            Lock();
    }

    public void Lock()
    {
        isLocked = true;
        Release();
    }

    bool IsBlocked => isLocked || (puzzleManager != null && puzzleManager.IsSolved);

    public override void Interact(GameObject interactor)
    {
        if (IsBlocked) return;

        if (powerSource != null && !powerSource.PowerOn)
        {
            powerSource.LogBlockedPuzzleAttempt("blood vials", this);
            return;
        }

        base.Interact(interactor);
    }

    public override void SetStep(int step)
    {
        if (IsBlocked) return;

        int before = CurrentStep;
        base.SetStep(step);

        if (CurrentStep != before)
            Debug.Log($"{name} moved to stand {CurrentStep + 1}/{breakpoints} (internal index {CurrentStep}).", this);
    }

    public float GetContribution(int vialIndex)
    {
        if (vialIndex < 0 || vialIndex >= amountPerStep.Length) return 0f;
        return CurrentStep * amountPerStep[vialIndex];
    }
}