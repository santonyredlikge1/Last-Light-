namespace LastLight
{
    /// <summary>
    /// Something the PC player (DesktopPlayer) can use with E / left click while aiming at it.
    /// In VR the same object uses an XR interactable (select / poke).
    /// </summary>
    public interface IDesktopInteractable
    {
        /// <summary>Text shown under the crosshair (e.g. "E : activer").</summary>
        string DesktopHint { get; }
        void DesktopInteract();
    }
}
