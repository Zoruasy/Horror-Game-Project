using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public class EnemyPingPlayer : MonoBehaviour
{
    [SerializeField] private KeyCode pingKey = KeyCode.E;
    [Tooltip("Enemies further away dont hear the ping, 0 = infinite.")]
    [SerializeField] private float pingRange = 0f;
    [SerializeField] private float cooldown = 1f;
    [Tooltip("How far the ping can be outside of the navmesh, to put it on the mesh.")]
    [SerializeField] private float navMeshSnapRadius = 2f;

    [Header("Restrictions")]
    [Tooltip("Ping only works in these scenes (exact names). Empty = works in all scenes.")]
    [SerializeField] private string[] allowedScenes;
    [Tooltip("Ping only works if player has nothing but skybox above.")]
    [SerializeField] private bool requireOpenSky = true;
    [Tooltip("What layers count as 'roof'. Take glass, trees or triggers out if they don't count as a roof")]
    [SerializeField] private LayerMask skyBlockMask = ~0;
    [Tooltip("How far up to check")]
    [SerializeField] private float skyCheckDistance = 100f;
    [Tooltip("Height from where the check begins")]
    [SerializeField] private float skyCheckStartHeight = 1.8f;

    private float nextPingTime;
    private readonly RaycastHit[] skyHits = new RaycastHit[16];

    private void Update()
    {
        if (!Input.GetKeyDown(pingKey) || Time.time < nextPingTime)
            return;

        if (!IsInAllowedScene() || (requireOpenSky && !HasOpenSky()))
            return;

        nextPingTime = Time.time + cooldown;
        Ping();
    }

    private bool IsInAllowedScene()
    {
        if (allowedScenes == null || allowedScenes.Length == 0)
            return true;

        string current = SceneManager.GetActiveScene().name;
        foreach (string sceneName in allowedScenes)
        {
            if (sceneName == current)
                return true;
        }
        return false;
    }

    //true if nothing is above the player's head (sky visible)
    private bool HasOpenSky()
    {
        Vector3 origin = transform.position + Vector3.up * skyCheckStartHeight;
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            Vector3.up,
            skyHits,
            skyCheckDistance,
            skyBlockMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            Transform hit = skyHits[i].transform;
            if (hit == transform || hit.IsChildOf(transform))
                continue; //the player's own body doesn't count as a roof

            return false;
        }

        return true;
    }

    private void Ping()
    {
        Vector3 pingPosition = transform.position;
        if (NavMesh.SamplePosition(pingPosition, out NavMeshHit navHit, navMeshSnapRadius, NavMesh.AllAreas))
            pingPosition = navHit.position;

        foreach (enemyChase enemy in FindObjectsByType<enemyChase>(FindObjectsSortMode.None))
        {
            if (pingRange > 0f && Vector3.Distance(enemy.transform.position, pingPosition) > pingRange)
                continue;

            enemy.PingAt(pingPosition);
        }
    }
}