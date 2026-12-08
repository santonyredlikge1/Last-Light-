using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastLight
{
    /// <summary>
    /// Zone (collider en trigger) qui charge une scène quand le joueur y entre.
    /// Détecte le CharacterController du XR Origin comme celui du joueur clavier/souris (pas besoin de tag).
    /// Ex. : le seuil de la villa dans le village → scène du manoir.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SceneTrigger : MonoBehaviour
    {
        [SerializeField] private string sceneToLoad = "Manor_GroundFloor";
        [SerializeField] private SceneLoader sceneLoader;

        private bool triggered;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (triggered || other.GetComponentInParent<CharacterController>() == null) return;
            triggered = true;
            if (sceneLoader != null) sceneLoader.LoadScene(sceneToLoad);
            else SceneManager.LoadScene(sceneToLoad);
        }
    }
}
