using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight
{
    /// <summary>
    /// Relic hidden in a cabinet: it can only be taken once one of the cabinet's doors is open
    /// (IF a door is open THEN the relic can be grabbed / touched, ELSE nothing: no taking it through a closed door).
    /// Put it on the relic, next to Collectible, and fill "doors" with the Openable doors of the cabinet.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class HiddenUntilOpened : MonoBehaviour
    {
        [SerializeField] private Openable[] doors;

        private Collectible _collectible;
        private XRBaseInteractable _grab;
        private bool _open = true;

        public void Setup(Openable[] cabinetDoors) => doors = cabinetDoors;

        private void Awake()
        {
            _collectible = GetComponent<Collectible>();
            _grab = GetComponent<XRBaseInteractable>();
        }

        private void Start() => Apply(AnyOpen());

        private void Update()
        {
            bool open = AnyOpen();
            if (open != _open) Apply(open);
        }

        private bool AnyOpen()
        {
            if (doors == null || doors.Length == 0) return true;
            foreach (var d in doors) if (d != null && d.IsOpen) return true;
            return false;
        }

        private void Apply(bool open)
        {
            _open = open;
            if (_collectible != null) _collectible.enabled = open;
            if (_grab != null) _grab.enabled = open;
        }
    }
}
