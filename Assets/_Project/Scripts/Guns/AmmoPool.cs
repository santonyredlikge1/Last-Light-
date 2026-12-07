using System;
using UnityEngine;

namespace LastLight
{
    /// Shared bullet counter for every pistol the player holds.
    public static class AmmoPool
    {
        public static int Bullets { get; private set; } = 6;
        public static event Action<int> Changed;

        public static void Reset(int amount)
        {
            Bullets = Mathf.Max(0, amount);
            Changed?.Invoke(Bullets);
        }

        public static void Add(int amount)
        {
            Bullets = Mathf.Max(0, Bullets + amount);
            Changed?.Invoke(Bullets);
        }

        /// IF there is a bullet THEN it is consumed and true is returned, ELSE false (empty click).
        public static bool TryUse()
        {
            if (Bullets > 0)
            {
                Bullets--;
                Changed?.Invoke(Bullets);
                return true;
            }
            return false;
        }
    }
}
