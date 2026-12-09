using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Speed multipliers of the monsters (test menu): one for all monsters and one per monster.
    /// Real speed = normal speed x All x the monster's own multiplier.
    /// Not applied to the Xenomorph's phase 2 (after the radio has no battery left).
    /// Kept between floors (static) until the game is closed.
    /// </summary>
    public static class MonsterSpeed
    {
        public const float Min = 0f, Max = 3f;

        /// <summary>Monsters that can be set one by one (names shown in the menu).</summary>
        public static readonly string[] Names = { "Spider", "Gollum", "Shadow", "Xenomorph" };

        private static float s_all = 1f;
        // default multipliers (playtest): the shadow is very slow, it must be frozen with the light, not outrun
        private static readonly Dictionary<string, float> s_each = new Dictionary<string, float> { { "Shadow", 0.35f } };

        public static float All
        {
            get => s_all;
            set => s_all = Mathf.Clamp(value, Min, Max);
        }

        public static float Get(string name) => s_each.TryGetValue(name, out float v) ? v : 1f;

        public static void Set(string name, float value) => s_each[name] = Mathf.Clamp(value, Min, Max);

        /// <summary>Name of a monster in the menu (Araignée, Gollum...).</summary>
        public static string NameOf(MonsterBase monster)
        {
            switch (monster)
            {
                case SpiderMonster _: return "Spider";
                case GollumMonster _: return "Gollum";
                case ShadowMonster _: return "Shadow";
                case ScaryCreatureMonster _: return "Xenomorph";
                default: return monster.GetType().Name;
            }
        }

        /// <summary>Multiplier to apply to this monster (all x its own).</summary>
        public static float For(MonsterBase monster) => s_all * Get(NameOf(monster));
    }
}
