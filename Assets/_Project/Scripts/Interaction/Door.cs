using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// Porte à charnière animée par code : s'ouvre / se ferme en tournant autour de « hinge » (axe Y).
    /// VR : un XRSimpleInteractable (ou XRGrabInteractable) sur le battant ; sélection (grip / gâchette en rayon) = ouvrir/fermer.
    /// Clavier/souris : DesktopPlayer appelle Toggle(position du joueur) avec la touche E.
    /// La porte s'ouvre toujours du côté opposé au joueur. Si « sceneToLoad » est rempli, ouvrir la porte charge cette scène.
    /// </summary>
    public class Door : MonoBehaviour
    {
        [Tooltip("Pivot qui tourne (charnière). Vide = ce GameObject.")]
        [SerializeField] private Transform hinge;
        [SerializeField] private float openAngle = 100f;
        [SerializeField] private float duration = 0.9f;
        [SerializeField] private AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Verrou")]
        [SerializeField] private bool locked = false;
        [SerializeField] private string lockedMessage = "It's locked.";
        [SerializeField] private MessageUI messageUI;

        [Header("Sons (optionnels)")]
        [SerializeField] private AudioSource openSound;
        [SerializeField] private AudioSource closeSound;
        [SerializeField] private AudioSource lockedSound;

        [Header("Changement de scène (optionnel)")]
        [Tooltip("Si rempli, ouvrir la porte charge cette scène (doit être dans la liste des scènes du build).")]
        [SerializeField] private string sceneToLoad = "";
        [SerializeField] private SceneLoader sceneLoader;

        public UnityEvent onOpened;
        public UnityEvent onClosed;
        public UnityEvent onLockedAttempt;

        public bool IsOpen { get; private set; }
        public bool IsLocked => locked;

        private Quaternion closedRotation;
        private Coroutine anim;
        private XRBaseInteractable interactable;

        private void Awake()
        {
            if (hinge == null) hinge = transform;
            closedRotation = hinge.localRotation;
            interactable = GetComponentInChildren<XRBaseInteractable>();
            if (interactable != null) interactable.selectEntered.AddListener(OnSelected);
        }

        private void OnDestroy()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelected);
        }

        private void OnSelected(SelectEnterEventArgs args) => Toggle(args.interactorObject.transform.position);

        /// <summary>Pour un UnityEvent (bouton poke, etc.) : ouvre vers l'avant de la porte.</summary>
        public void Toggle() => Toggle(hinge.position - ClosedForward());

        /// <summary>Ouvre (loin de « from ») ou ferme la porte.</summary>
        public void Toggle(Vector3 from)
        {
            if (locked)
            {
                // porte verrouillée : son + message, pas d'animation
                if (lockedSound != null) lockedSound.Play();
                if (messageUI != null) messageUI.Show(lockedMessage);
                onLockedAttempt?.Invoke();
                return;
            }
            if (IsOpen) Close();
            else Open(from);
        }

        public void Open(Vector3 from)
        {
            if (IsOpen) return;
            // +angle pousse le battant vers -forward : on l'ouvre du côté où le joueur n'est pas
            float side = Vector3.Dot(from - hinge.position, ClosedForward()) >= 0f ? 1f : -1f;
            IsOpen = true;
            if (openSound != null) openSound.Play();
            Animate(closedRotation * Quaternion.Euler(0f, side * openAngle, 0f));
            onOpened?.Invoke();
            if (!string.IsNullOrEmpty(sceneToLoad)) StartCoroutine(LoadAfterOpening());
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (closeSound != null) closeSound.Play();
            Animate(closedRotation);
            onClosed?.Invoke();
        }

        public void Unlock() => locked = false;
        public void Lock() { locked = true; if (IsOpen) Close(); }

        private Vector3 ClosedForward()
        {
            var parentRot = hinge.parent != null ? hinge.parent.rotation : Quaternion.identity;
            return parentRot * closedRotation * Vector3.forward;
        }

        private void Animate(Quaternion target)
        {
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(RotateTo(target));
        }

        private IEnumerator RotateTo(Quaternion target)
        {
            Quaternion start = hinge.localRotation;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                hinge.localRotation = Quaternion.Slerp(start, target, curve.Evaluate(t / duration));
                yield return null;
            }
            hinge.localRotation = target;
            anim = null;
        }

        private IEnumerator LoadAfterOpening()
        {
            yield return new WaitForSeconds(duration * 0.6f);
            if (sceneLoader != null) sceneLoader.LoadScene(sceneToLoad);
            else SceneManager.LoadScene(sceneToLoad);
        }
    }
}
