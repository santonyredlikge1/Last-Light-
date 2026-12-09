using Unity.AI.Navigation;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Bakes the NavMesh (where monsters can walk) when the scene starts, from the children of this object
    /// (floor + walls). Nothing to bake by hand: move the walls, press Play.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(NavMeshSurface))]
    public class RuntimeNavMesh : MonoBehaviour
    {
        private void Awake() => GetComponent<NavMeshSurface>().BuildNavMesh();
    }
}
