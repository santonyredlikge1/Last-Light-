using System.Collections;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Shows a message in the middle of the view when the player arrives in the scene
    /// (e.g. basement: "Find the radio to calm the Xenomorph"). Put it on the GameManager.
    /// </summary>
    public class ArrivalMessage : MonoBehaviour
    {
        [SerializeField, TextArea] private string text = "Find the radio\nto calm the Xenomorph";
        [SerializeField] private Color color = new Color(1f, 0.85f, 0.55f);
        [Tooltip("How long the message stays (seconds).")]
        [SerializeField] private float seconds = 15f;
        [Tooltip("After being caught, wait for the \"Caught!\" message to end before showing this one.")]
        [SerializeField] private float delayAfterCaught = 3.5f;

        private bool _afterCaught;

        // FloorArrival.Awake (earlier execution order) has already said whether the floor was reloaded after a catch
        private void Awake() => _afterCaught = FloorArrival.JustRestarted;

        private IEnumerator Start()
        {
            // wait until the HUD is built (2 frames after the start)
            yield return null; yield return null; yield return null;
            // IF the player was just caught THEN let "Caught!" be read first, ELSE show the message right away
            if (_afterCaught) yield return new WaitForSeconds(delayAfterCaught);
            GameHUD.Flash(text, color, seconds);
        }
    }
}
