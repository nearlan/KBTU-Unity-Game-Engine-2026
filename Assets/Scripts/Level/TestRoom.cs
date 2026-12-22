using UnityEngine;

namespace RUSH.Level
{
    public class TestRoom : MonoBehaviour
    {
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private Vector2 size = new(24f, 24f);
        [SerializeField, Min(0f)] private float entryDepth = 1.5f;
        [SerializeField, Min(0f)] private float exitMargin = 1f;

        private Transform player;
        private GameObject encounter;

        private void Start()
        {
            GameObject found = GameObject.FindGameObjectWithTag(targetTag);
            if (found != null)
                player = found.transform;
        }

        private void Update()
        {
            if (player == null)
                return;

            if (encounter == null)
            {
                if (Contains(player.position, -entryDepth))
                    Begin();
            }
            else if (!Contains(player.position, exitMargin))
            {
                Destroy(encounter);
                encounter = null;
            }
        }

        private void Begin()
        {
            encounter = new GameObject("Encounter");
            encounter.transform.SetParent(transform, false);
            Instantiate(enemyPrefab, spawnPoint.position, spawnPoint.rotation, encounter.transform);
        }

        private bool Contains(Vector3 point, float margin)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            return Mathf.Abs(local.x) <= size.x * 0.5f + margin && Mathf.Abs(local.z) <= size.y * 0.5f + margin;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Vector3.up, new Vector3(size.x, 2f, size.y));
        }
    }
}
