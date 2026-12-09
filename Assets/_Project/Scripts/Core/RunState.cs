using System.Collections.Generic;

namespace LastLight
{
    /// <summary>
    /// What the player keeps when going from one floor (scene) to another:
    /// where to appear, the flashlight (battery, on/off, which hand) and the relics already taken.
    /// Reset when a new game starts (village).
    /// </summary>
    public static class RunState
    {
        /// <summary>Name of the spawn point to use in the next scene (empty = default position).</summary>
        public static string NextSpawn = "";

        public static bool HasLamp;
        public static float LampSeconds;
        public static bool LampOn;
        /// <summary>0 = PC player, 1 = left hand, 2 = right hand.</summary>
        public static int LampHand;

        private static readonly HashSet<string> s_relics = new HashSet<string>();

        public static bool IsRelicTaken(string id) => s_relics.Contains(id);
        public static void MarkRelicTaken(string id) => s_relics.Add(id);

        // floors (scene names) whose relics are all found: the basement opens once the attic is cleared
        private static readonly HashSet<string> s_clearedFloors = new HashSet<string>();
        public static bool IsFloorCleared(string scene) => s_clearedFloors.Contains(scene);
        public static void MarkFloorCleared(string scene) => s_clearedFloors.Add(scene);

        public static void Reset()
        {
            NextSpawn = "";
            HasLamp = false;
            LampSeconds = 0f;
            LampOn = false;
            LampHand = 0;
            s_relics.Clear();
            s_clearedFloors.Clear();
        }
    }
}
