using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Test scenes only: the flashlight never runs out, and on PC the player starts with it in the hand (lit).
    /// F = on/off, E = drop / pick up again. In VR it lies on the floor in front of the player (grab it).
    /// </summary>
    [RequireComponent(typeof(Flashlight))]
    public class TestLampStart : MonoBehaviour
    {
        [SerializeField] private bool startOn = true;

        private IEnumerator Start()
        {
            var lamp = GetComponent<Flashlight>();
            lamp.InfiniteBattery = true;

            // wait until the active player is chosen and PlaceInFrontOfPlayer has run
            for (int i = 0; i < 4; i++) yield return null;

            if (PlayerTracker.IsPcMode)
            {
                var pc = FindAnyObjectByType<DesktopPlayer>();
                var rb = GetComponent<Rigidbody>();
                if (pc != null && rb != null) pc.Hold(rb);
            }
            if (startOn) lamp.SetOn(true);
        }
    }
}
