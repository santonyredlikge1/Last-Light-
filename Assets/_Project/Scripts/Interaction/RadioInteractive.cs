using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Radio : 1 appui = marche/arrêt, 2 appuis rapides = source suivante.
/// Avec un LureObject sur le même objet (sous-sol) : 1 appui l'allume pour la durée de sa batterie (minuteur),
/// elle ne peut pas être éteinte avant ; le Xénomorphe va vers elle. Batterie finie = radio éteinte pour de bon,
/// le Xénomorphe passe en phase 2.
/// VR : grip (XRSimpleInteractable, branché automatiquement). Clavier : touche E (DesktopPlayer).
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class RadioInteractive : MonoBehaviour
{
    [SerializeField] private AudioSource[] sources;
    [SerializeField] private float delaiDoubleClic = 0.35f;

    [Header("Fenêtre d'aide")]
    [Tooltip("Distance (m) à partir de laquelle la fenêtre s'affiche et E fonctionne.")]
    [SerializeField] private float distanceAide = 3f;
    [Tooltip("Tolérance de visée (degrés) autour de la radio.")]
    [SerializeField] private float angleAide = 18f;
    [SerializeField, TextArea] private string texteClavier = "<b>[E]</b>  Radio on / off\n<b>[E] x2</b>  Next track";
    [SerializeField, TextArea] private string texteVR = "<b>[Grip]</b>  Radio on / off\n<b>[Grip] x2</b>  Next track";

    private static readonly List<RadioInteractive> actives = new List<RadioInteractive>();

    private Collider zone;
    private GameObject fenetre;
    private TextMeshProUGUI texte;
    private int index = -1; // -1 = jamais allumée
    private Coroutine attente;
    private XRSimpleInteractable interactable;
    private LastLight.LureObject lure;

    // Remplit la liste avec les sons enfants quand on ajoute le composant
    private void Reset()
    {
        sources = GetComponentsInChildren<AudioSource>(true);
    }

    private void Awake()
    {
        if (sources == null || sources.Length == 0)
            sources = GetComponentsInChildren<AudioSource>(true);
        interactable = GetComponent<XRSimpleInteractable>();
        interactable.selectEntered.AddListener(OnSelected);
        zone = GetComponentInChildren<Collider>();
        lure = GetComponent<LastLight.LureObject>();
        CreerFenetre();
    }

    private void OnDestroy()
    {
        if (interactable != null) interactable.selectEntered.RemoveListener(OnSelected);
        if (fenetre != null) Destroy(fenetre);
    }

    private void OnSelected(SelectEnterEventArgs args) => Appuyer();

    private void Start()
    {
        ToutArreter();
    }

    private void OnEnable()
    {
        actives.Add(this);
        LastLight.LureObject.Ended += OnLureEnded;
    }

    // the radio's battery is over: it goes silent for good
    private void OnLureEnded(LastLight.LureObject l)
    {
        if (l == lure) ToutArreter();
    }

    private void OnDisable()
    {
        actives.Remove(this);
        LastLight.LureObject.Ended -= OnLureEnded;
        attente = null;
        if (fenetre != null) fenetre.SetActive(false);
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        bool visible = cam != null && EstAPortee(cam.transform);
        if (fenetre.activeSelf != visible) fenetre.SetActive(visible);
        if (!visible) return;

        string voulu = XRSettings.isDeviceActive ? texteVR : texteClavier;
        if (lure != null) voulu = TexteMinuteur(XRSettings.isDeviceActive);
        if (texte.text != voulu) texte.text = voulu;

        // au-dessus de la radio, tournée vers le joueur
        Bounds b = Limites();
        fenetre.transform.position = new Vector3(b.center.x, b.max.y + 0.18f, b.center.z);
        fenetre.transform.rotation = Quaternion.LookRotation(fenetre.transform.position - cam.transform.position);
    }

    // help text of the basement radio (timer)
    private string TexteMinuteur(bool vr)
    {
        string bouton = vr ? "<b>[Grip]</b>" : "<b>[E]</b>";
        if (lure.Spent) return "<color=#ff6050>Radio : plus de batterie</color>";
        if (lure.IsActive)
        {
            int s = Mathf.CeilToInt(lure.SecondsLeft);
            return $"Batterie radio  {s / 60}:{s % 60:00}\n{bouton} x2  Next track";
        }
        return $"{bouton}  Radio on ({Mathf.CeilToInt(lure.Lifetime)} s de batterie)\n<size=70%>Le monstre ira vers elle</size>";
    }

    /// <summary>Clavier : appuie sur la radio dont la fenêtre d'aide est affichée. Renvoie false s'il n'y en a pas.</summary>
    public static bool EssayerInteraction(Transform regard)
    {
        foreach (RadioInteractive radio in actives)
        {
            if (!radio.EstAPortee(regard)) continue;
            radio.Appuyer();
            return true;
        }
        return false;
    }

    private Bounds Limites() => zone != null ? zone.bounds : new Bounds(transform.position, Vector3.one * 0.2f);

    private bool EstAPortee(Transform regard)
    {
        Vector3 versRadio = Limites().center - regard.position;
        float distance = versRadio.magnitude;
        if (distance > distanceAide || Vector3.Angle(regard.forward, versRadio) > angleAide) return false;

        // un mur entre le joueur et la radio bloque ; un meuble collé à la radio ne bloque pas
        if (Physics.Raycast(regard.position, versRadio, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(transform) && hit.distance < distance - 0.5f) return false;
        return true;
    }

    private void CreerFenetre()
    {
        fenetre = new GameObject("Radio_FenetreAide", typeof(Canvas));
        fenetre.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)fenetre.transform;
        rect.sizeDelta = new Vector2(420f, 130f);
        rect.localScale = Vector3.one * 0.0014f;

        AjouterFond("Bord", new Color(0.75f, 0.55f, 0.3f, 0.9f), 0f);
        AjouterFond("Fond", new Color(0.04f, 0.03f, 0.03f, 0.95f), 3f);

        var go = new GameObject("Texte", typeof(RectTransform));
        Etirer(go, 12f);
        texte = go.AddComponent<TextMeshProUGUI>();
        texte.fontSize = 36f;
        texte.alignment = TextAlignmentOptions.Center;
        texte.color = new Color(0.95f, 0.9f, 0.8f);
        texte.raycastTarget = false;
        texte.text = texteClavier;

        fenetre.SetActive(false);
    }

    private void AjouterFond(string nom, Color couleur, float marge)
    {
        var go = new GameObject(nom, typeof(RectTransform));
        Etirer(go, marge);
        var image = go.AddComponent<Image>();
        image.color = couleur;
        image.raycastTarget = false;
    }

    private void Etirer(GameObject go, float marge)
    {
        var rect = (RectTransform)go.transform;
        rect.SetParent(fenetre.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * marge;
        rect.offsetMax = Vector2.one * -marge;
    }

    // À appeler à chaque appui sur la radio
    [ContextMenu("Tester un appui (en mode Play)")]
    public void Appuyer()
    {
        if (sources.Length == 0) return;
        if (lure != null && lure.Spent) return; // plus de batterie

        if (attente != null)
        {
            // Deuxième appui rapide = double clic
            StopCoroutine(attente);
            attente = null;
            if (lure != null && !lure.IsActive) { Jouer(Mathf.Max(index, 0)); lure.Activate(); }
            else Jouer((index + 1) % sources.Length);
        }
        else
        {
            attente = StartCoroutine(AttendreSimpleClic());
        }
    }

    private IEnumerator AttendreSimpleClic()
    {
        yield return new WaitForSecondsRealtime(delaiDoubleClic);
        attente = null;

        if (lure != null)
        {
            // IF the radio is off THEN turn it on and start its battery timer (the Xenomorph comes),
            // ELSE nothing: it stays on until its battery is over
            if (!lure.IsActive)
            {
                Jouer(Mathf.Max(index, 0));
                lure.Activate();
            }
        }
        else if (index >= 0 && sources[index].isPlaying)
            ToutArreter();
        else
            Jouer(Mathf.Max(index, 0));
    }

    private void Jouer(int nouvelIndex)
    {
        ToutArreter();
        index = nouvelIndex;
        if (lure != null) sources[index].loop = true; // keeps playing until the battery is over
        sources[index].Play();
    }

    private void ToutArreter()
    {
        foreach (AudioSource s in sources)
            s.Stop();
    }
}
