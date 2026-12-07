using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace LastLight
{
    /// <summary>
    /// Blocks / frees the player (cutscenes: demon intro, death sequence).
    /// XR locomotion (move, turn, teleport) is disabled; the PC test player stops and looks at "focus".
    /// In VR the head itself is never locked (motion sickness).
    /// </summary>
    public static class PlayerLock
    {
        /// <summary>Raised with (locked, what to look at).</summary>
        public static event Action<bool, Transform> Changed;

        public static bool IsLocked { get; private set; }

        private static readonly List<Behaviour> Disabled = new List<Behaviour>();

        public static void Set(bool locked, Transform focus = null)
        {
            if (locked && !IsLocked)
            {
                Disabled.Clear();
                foreach (var provider in UnityEngine.Object.FindObjectsByType<LocomotionProvider>(FindObjectsSortMode.None))
                {
                    if (!provider.enabled) continue;
                    provider.enabled = false;
                    Disabled.Add(provider);
                }
            }
            else if (!locked && IsLocked)
            {
                foreach (var b in Disabled)
                    if (b != null) b.enabled = true;
                Disabled.Clear();
            }
            IsLocked = locked;
            Changed?.Invoke(locked, locked ? focus : null);
        }
    }
}
