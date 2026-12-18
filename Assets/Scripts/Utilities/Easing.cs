using UnityEngine;

public static class Easing
{
    public static float Ease(float current, float target, float speed)
    {
        return speed <= 0f ? target : Mathf.Lerp(current, target, Factor(speed));
    }

    public static Vector3 Ease(Vector3 current, Vector3 target, float speed)
    {
        return speed <= 0f ? target : Vector3.Lerp(current, target, Factor(speed));
    }

    public static Quaternion Ease(Quaternion current, Quaternion target, float speed)
    {
        return speed <= 0f ? target : Quaternion.Slerp(current, target, Factor(speed));
    }

    static float Factor(float speed) => 1f - Mathf.Exp(-speed * Time.deltaTime);
}