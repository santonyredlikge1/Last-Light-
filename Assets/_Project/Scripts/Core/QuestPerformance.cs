using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace LastLight
{
    /// <summary>
    /// Makes the scene lighter for the Quest headset (more FPS):
    /// shorter view distance (hidden by the fog anyway), foveated rendering (sharp in the middle, lighter on the edges)
    /// and optionally no post-processing on the headset. Put it on the GameManager of a scene.
    /// </summary>
    public class QuestPerformance : MonoBehaviour
    {
        [Tooltip("Max view distance of the camera (m). The fog hides what is farther.")]
        [SerializeField] private float viewDistance = 100f;
        [Tooltip("Foveated rendering on the headset (0 = off, 1 = strongest).")]
        [Range(0f, 1f)] [SerializeField] private float foveation = 1f;
        [Tooltip("Turn post-processing (bloom, grain...) off on the headset only: it costs a lot of FPS on Quest.")]
        [SerializeField] private bool noPostProcessingOnHeadset = true;

        private IEnumerator Start()
        {
            // wait until the active player (VR or PC) has been chosen
            yield return null;
            yield return null;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.farClipPlane = Mathf.Max(cam.nearClipPlane + 1f, viewDistance);
                // IF we run on the headset THEN remove the expensive full-screen effects, ELSE keep them
                if (noPostProcessingOnHeadset && Application.platform == RuntimePlatform.Android)
                {
                    var data = cam.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null) data.renderPostProcessing = false;
                }
            }

            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            foreach (var d in displays)
                if (d.running) d.foveatedRenderingLevel = foveation;
        }
    }
}
