using UnityEngine;

namespace LastLight
{
    /// Small helper to show a message on the scene's MessageUI (if there is one).
    public static class Messages
    {
        private static MessageUI s_ui;

        public static void Show(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (s_ui == null) s_ui = Object.FindAnyObjectByType<MessageUI>(FindObjectsInactive.Exclude);
            if (s_ui != null) s_ui.Show(text);
        }
    }
}
