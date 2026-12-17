using UnityEngine;

[RequireComponent(typeof(Collider))]
public class SetActiveTrigger : MonoBehaviour
{
    [SerializeField] GameObject objectToSetActive;

    void OnTriggerEnter(Collider other)
    {
        objectToSetActive.SetActive(true);
    }
}