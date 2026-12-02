using UnityEngine;

public class AutoRefresh : MonoBehaviour
{
    [SerializeField] private Vector3 dimensions;
    //public LayerMask targetLayer;
    [SerializeField] private int pegCount;
    [SerializeField] private int refreshTreshold = 15;

    [SerializeField] private GameObject pegPrefab;
    [SerializeField] private int refreshNumber;
    [SerializeField] private bool playerRefresh;

    public void DoAutoRefresh(Component sender)
    {
        CountPegs();

        if (pegCount <= refreshTreshold)
        {
            for (int i = 0; i < refreshNumber; i++)
            {
                Vector3 spawnArea = new Vector3(
                    Random.Range(-dimensions.x, dimensions.x),
                    Random.Range(-dimensions.y, dimensions.y),
                    15);

                var instance = Instantiate(pegPrefab, spawnArea, Quaternion.identity);
                var fb = instance.GetComponent<FeedbackBalls>();
                if (fb != null) fb.HoldForSpawnPop();
                fb.PlayerPeg = playerRefresh;
            }
        }
    }

    private int CountPegs()
    {
        pegCount = 0;
        Collider[] hitColliders = Physics.OverlapBox(transform.position, dimensions/*, targetLayer*/);

        foreach (Collider hit in hitColliders)
        {
            if (hit.TryGetComponent<FeedbackBalls>(out _))
            {
                pegCount++;
            }
        }

        return pegCount;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        Gizmos.DrawWireCube(transform.position, dimensions);
    }
}
