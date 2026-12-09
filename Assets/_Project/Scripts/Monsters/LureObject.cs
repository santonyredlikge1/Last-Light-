using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// Object on the floor the player can activate (VR: grab/select it; PC: E or click).
    /// IF it is activated THEN it plays a sound and glows for "lifetime" seconds (monsters like the Scary Creature
    /// go and stay next to it), ELSE (not active) nothing. When its time is over it stops; it can be used again
    /// after "cooldown" seconds.
    /// </summary>
    public class LureObject : MonoBehaviour, IDesktopInteractable
    {
        [SerializeField] private float lifetime = 20f;
        [SerializeField] private float cooldown = 8f;
        [Tooltip("Son en boucle pendant que l'objet est actif (boîte à musique...).")]
        [SerializeField] private AudioSource loopSound;
        [Tooltip("Lumière qui faiblit avec la durée de vie restante.")]
        [SerializeField] private Light glow;
        [Tooltip("Radio du sous-sol : c'est RadioInteractive (sur le même objet) qui allume l'objet, pas un appui direct.")]
        [SerializeField] private bool controlledByRadio;
        [Tooltip("Une seule utilisation : quand le temps est fini, l'objet n'a plus de batterie (le Xénomorphe passe en phase 2).")]
        [SerializeField] private bool singleUse;

        public static LureObject Active { get; private set; }
        public static event Action<LureObject> Started;
        public static event Action<LureObject> Ended;

        public bool IsActive { get; private set; }
        /// <summary>True once a single-use object has run out (radio with no battery left).</summary>
        public bool Spent { get; private set; }
        public bool SingleUse => singleUse;
        /// <summary>How long it stays on (seconds).</summary>
        public float Lifetime => lifetime;
        public float SecondsLeft => IsActive ? Mathf.Max(0f, endTime - Time.time) : 0f;
        public float Remaining01 => IsActive ? Mathf.Clamp01((endTime - Time.time) / lifetime) : 0f;

        private float endTime;
        private float readyTime;
        private float glowIntensity = 1f;
        private XRBaseInteractable interactable;

        public string DesktopHint => Spent ? "plus de batterie" : IsActive ? $"actif ({endTime - Time.time:0} s)"
            : Time.time < readyTime ? "se recharge..." : "E : activer";

        private void Awake()
        {
            if (glow != null) { glowIntensity = glow.intensity; glow.enabled = false; }
            // the radio handles its own grip / E: no direct activation here
            interactable = controlledByRadio ? null : GetComponent<XRBaseInteractable>();
        }

        private void OnEnable()
        {
            if (interactable != null) interactable.selectEntered.AddListener(OnSelected);
        }

        private void OnDisable()
        {
            if (interactable != null) interactable.selectEntered.RemoveListener(OnSelected);
            if (Active == this) Active = null;
        }

        private void OnSelected(SelectEnterEventArgs args) => Activate();

        public void DesktopInteract()
        {
            // IF a radio drives this object THEN press the radio (it turns the object on), ELSE turn it on directly
            var radio = controlledByRadio ? GetComponent<RadioInteractive>() : null;
            if (radio != null) radio.Appuyer();
            else Activate();
        }

        public void Activate()
        {
            if (IsActive || Spent || Time.time < readyTime) return;
            IsActive = true;
            endTime = Time.time + lifetime;
            Active = this;
            if (loopSound != null) loopSound.Play();
            if (glow != null) glow.enabled = true;
            Started?.Invoke(this);
        }

        private void Update()
        {
            if (!IsActive) return;
            float left = Mathf.Clamp01((endTime - Time.time) / lifetime);
            if (glow != null) glow.intensity = glowIntensity * (0.3f + 0.7f * left) * (left < 0.2f && UnityEngine.Random.value < 0.15f ? 0.2f : 1f);
            if (loopSound != null) loopSound.pitch = left < 0.25f ? Mathf.Lerp(0.8f, 1f, left / 0.25f) : 1f; // the music slows down at the end
            if (Time.time >= endTime) Stop();
        }

        private void Stop()
        {
            IsActive = false;
            readyTime = Time.time + cooldown;
            if (singleUse) Spent = true;
            if (Active == this) Active = null;
            if (loopSound != null) loopSound.Stop();
            if (glow != null) glow.enabled = false;
            Ended?.Invoke(this);
        }
    }
}
