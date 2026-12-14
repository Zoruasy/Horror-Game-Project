using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(UnityEngine.CharacterController))]
public sealed class PropStandingBlocker : MonoBehaviour
{
    [SerializeField] Transform[] props;
    [SerializeField, Min(0.1f)] float slideSpeed = 7f;

    readonly Dictionary<Collider, Collider[]> propColliders = new();
    readonly Vector3[] exitDirections = { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
    readonly float[] exitDistances = new float[4];
    UnityEngine.CharacterController controller;
    Collider support;

    void Awake()
    {
        controller = GetComponent<UnityEngine.CharacterController>();
        foreach (Transform prop in props)
        {
            if (!prop) continue;

            Collider[] colliders = prop.GetComponentsInChildren<Collider>(true);
            foreach (Collider collider in colliders)
            {
                if (!collider.isTrigger) propColliders[collider] = colliders;
            }
        }
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.5f && hit.point.y < controller.bounds.center.y &&
            propColliders.ContainsKey(hit.collider))
        {
            support = hit.collider;
        }
    }

    void LateUpdate()
    {
        Collider currentSupport = support;
        support = null;
        if (!currentSupport || !controller.enabled || Time.deltaTime <= 0f) return;

        Bounds propBounds = currentSupport.bounds;
        foreach (Collider collider in propColliders[currentSupport])
        {
            if (collider && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy)
                propBounds.Encapsulate(collider.bounds);
        }

        Vector3 position = transform.position;
        exitDistances[0] = position.x - propBounds.min.x;
        exitDistances[1] = propBounds.max.x - position.x;
        exitDistances[2] = position.z - propBounds.min.z;
        exitDistances[3] = propBounds.max.z - position.z;

        float distance = slideSpeed * Time.deltaTime;
        for (int attempt = 0; attempt < exitDirections.Length; attempt++)
        {
            int closest = 0;
            for (int index = 1; index < exitDistances.Length; index++)
            {
                if (exitDistances[index] < exitDistances[closest]) closest = index;
            }
            exitDistances[closest] = float.PositiveInfinity;

            // Try another edge if a wall blocks the closest exit.
            Vector3 direction = exitDirections[closest];
            Vector3 before = transform.position;
            CollisionFlags flags = controller.Move(direction * distance + Vector3.down * 0.02f);
            if ((flags & CollisionFlags.Below) == 0 ||
                Vector3.Dot(transform.position - before, direction) > distance * 0.25f)
                break;
        }

        support = null;
    }
}
