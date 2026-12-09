using UnityEngine;
using UnityEngine.AI;

namespace LastLight
{
    /// <summary>
    /// Loads the NavMesh (where monsters can walk) of a manor floor. The NavMesh itself is computed in the editor
    /// by "Last Light > Intégration > Placer monstres, radio et tableaux" (doors are ignored so monsters can go
    /// through open doorways) and saved as an asset: nothing is computed on the headset.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class BakedNavMesh : MonoBehaviour
    {
        [SerializeField] private NavMeshData data;

        private NavMeshDataInstance _instance;

        public NavMeshData Data { get => data; set => data = value; }

        private void OnEnable()
        {
            if (data != null && !_instance.valid) _instance = NavMesh.AddNavMeshData(data);
        }

        private void OnDisable()
        {
            if (_instance.valid) _instance.Remove();
        }
    }
}
