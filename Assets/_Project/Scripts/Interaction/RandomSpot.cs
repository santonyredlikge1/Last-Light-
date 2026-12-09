using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// At the start of the scene, moves this object onto one of the spots, chosen at random
    /// (e.g. the basement radio on a random piece of furniture: the player has to look for it).
    /// Spots = empty objects placed on top of the furniture, their forward = where the object faces.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class RandomSpot : MonoBehaviour
    {
        [Tooltip("Possible places (empty objects on the furniture). One is picked at random each time the scene starts.")]
        [SerializeField] private Transform[] spots;

        public Transform Chosen { get; private set; }

        private void Awake()
        {
            // IF there is at least one spot THEN go to a random one, ELSE stay where the scene puts the object
            if (spots == null || spots.Length == 0) return;
            int start = Random.Range(0, spots.Length);
            for (int i = 0; i < spots.Length; i++)
            {
                var spot = spots[(start + i) % spots.Length];
                if (spot == null) continue;
                Chosen = spot;
                transform.SetPositionAndRotation(spot.position, spot.rotation);
                return;
            }
        }
    }
}
