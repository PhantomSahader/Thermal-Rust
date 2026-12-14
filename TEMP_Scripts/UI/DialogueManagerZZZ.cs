using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class DialogueManagerZZZ : MonoBehaviour
{
    public static DialogueManagerZZZ Instance { get; private set; }

    [Header("Ajustes de Transmisión")]
    [SerializeField] private float typingSpeed = 0.024f;

    private GameObject dialoguePanel;
    private CanvasGroup panelCanvasGroup;
    private RectTransform panelRect;
    private RectTransform portraitRect;
    private RectTransform signalMeterFill;
    private Image portraitImage;
    private Text nameText;
    private Text roleTagText;
    private Text bodyText;
    private Text promptText;

    private string[] currentLines;
    private int currentIndex;
    private bool isTyping;
    private Coroutine typingCoroutine;
    private Coroutine transitionCoroutine;

    public bool IsDialogueOpen => dialoguePanel != null && dialoguePanel.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        BuildThermalCommsUI();
        dialoguePanel.SetActive(false);
    }

    private void Update()
    {
        if (!IsDialogueOpen) return;

        // Oscilación de la barra de señal térmica mientras transmite
        if (signalMeterFill != null)
        {
            float targetScaleY = isTyping
                ? Mathf.Lerp(0.35f, 1f, Mathf.PerlinNoise(Time.time * 14f, 0f))
                : 0.2f + Mathf.Sin(Time.time * 3f) * 0.05f;
            signalMeterFill.localScale = new Vector3(1f, targetScaleY, 1f);
        }

        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        if (keyboard == null && gamepad == null) return;

        bool advancePressed =
            (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) ||
            (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonNorth.wasPressedThisFrame));

        bool closePressed =
            (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
            (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);

        if (advancePressed)
        {
            if (isTyping)
            {
                if (typingCoroutine != null) StopCoroutine(typingCoroutine);
                bodyText.text = currentLines[currentIndex];
                isTyping = false;
                promptText.text = currentIndex < currentLines.Length - 1 ? "[E] SIGUIENTE ▸" : "[E] CERRAR ENLACE ▪";
            }
            else
            {
                AdvanceLine();
            }
        }
        else if (closePressed)
        {
            CloseDialogue();
        }
    }

    public void StartDialogue(string speakerName, Sprite portrait, string[] lines)
    {
        if (lines == null || lines.Length == 0) return;

        currentLines = lines;
        currentIndex = 0;
        nameText.text = speakerName.ToUpper();
        roleTagText.text = "TR-COM // FREQ 88.4 MHz";

        if (portrait != null)
        {
            portraitImage.sprite = portrait;
            portraitImage.preserveAspect = true;
            portraitImage.gameObject.SetActive(true);
        }
        else
        {
            portraitImage.gameObject.SetActive(false);
        }

        dialoguePanel.SetActive(true);

        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = StartCoroutine(AnimatePanelOpen());

        DisplayCurrentLine();
    }

    private void AdvanceLine()
    {
        currentIndex++;
        if (currentIndex < currentLines.Length)
        {
            DisplayCurrentLine();
        }
        else
        {
            CloseDialogue();
        }
    }

    private void DisplayCurrentLine()
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        StartCoroutine(PulsePortrait());
        typingCoroutine = StartCoroutine(TypeLine(currentLines[currentIndex]));
    }

    private IEnumerator AnimatePanelOpen()
    {
        float t = 0f;
        float duration = 0.16f;
        Vector2 startMin = new Vector2(0.10f, 0.01f);
        Vector2 endMin = new Vector2(0.10f, 0.045f);
        Vector2 startMax = new Vector2(0.90f, 0.265f);
        Vector2 endMax = new Vector2(0.90f, 0.30f);

        while (t < duration)
        {
            t += Time.deltaTime;
            float p = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 3f);
            panelCanvasGroup.alpha = p;
            panelRect.anchorMin = Vector2.Lerp(startMin, endMin, p);
            panelRect.anchorMax = Vector2.Lerp(startMax, endMax, p);
            yield return null;
        }

        panelCanvasGroup.alpha = 1f;
        panelRect.anchorMin = endMin;
        panelRect.anchorMax = endMax;
    }

    private IEnumerator PulsePortrait()
    {
        if (portraitRect == null) yield break;
        float t = 0f;
        float duration = 0.14f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float bounce = Mathf.Sin((t / duration) * Mathf.PI) * 0.04f;
            portraitRect.localScale = new Vector3(1f + bounce, 1f + bounce, 1f);
            yield return null;
        }
        portraitRect.localScale = Vector3.one;
    }

    private IEnumerator TypeLine(string line)
    {
        isTyping = true;
        bodyText.text = "";
        promptText.text = "[E] OMITIR";

        foreach (char c in line)
        {
            bodyText.text += c;
            yield return new WaitForSeconds(typingSpeed);
        }

        isTyping = false;
        promptText.text = currentIndex < currentLines.Length - 1 ? "[E] SIGUIENTE ▸" : "[E] CERRAR ENLACE ▪";
    }

    public void CloseDialogue()
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        isTyping = false;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    private void BuildThermalCommsUI()
    {
        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color thermalOrange = new Color(1f, 0.44f, 0.08f, 1f);
        Color darkSteel = new Color(0.07f, 0.08f, 0.10f, 0.95f);
        Color monitorBg = new Color(0.11f, 0.13f, 0.16f, 1f);

        GameObject canvasObj = new GameObject("ThermalComms_Canvas");
        canvasObj.transform.SetParent(transform);
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObj.AddComponent<GraphicRaycaster>();

        // Contenedor principal del visor táctico
        dialoguePanel = new GameObject("ThermalVisorPanel");
        dialoguePanel.transform.SetParent(canvasObj.transform, false);
        panelRect = dialoguePanel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.10f, 0.045f);
        panelRect.anchorMax = new Vector2(0.90f, 0.30f);
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        panelCanvasGroup = dialoguePanel.AddComponent<CanvasGroup>();
        dialoguePanel.AddComponent<Image>().color = darkSteel;

        // Marco superior e inferior metálico
        CreateStrip(dialoguePanel.transform, new Vector2(0f, 0.97f), new Vector2(1f, 1f), thermalOrange);
        CreateStrip(dialoguePanel.transform, new Vector2(0f, 0f), new Vector2(0.32f, 0.03f), thermalOrange);

        // --- MÓDULO IZQUIERDO: MONITOR DE RETRATO ENMARCADO ---
        GameObject monitorFrame = new GameObject("PortraitMonitor");
        monitorFrame.transform.SetParent(dialoguePanel.transform, false);
        RectTransform monRect = monitorFrame.AddComponent<RectTransform>();
        monRect.anchorMin = new Vector2(0.018f, 0.08f);
        monRect.anchorMax = new Vector2(0.205f, 0.91f);
        monRect.offsetMin = Vector2.zero;
        monRect.offsetMax = Vector2.zero;
        monitorFrame.AddComponent<Image>().color = monitorBg;
        monitorFrame.AddComponent<RectMask2D>();

        // Encuadre automático de busto/rostro dentro del monitor
        GameObject portraitObj = new GameObject("SpeakerBust");
        portraitObj.transform.SetParent(monitorFrame.transform, false);
        portraitRect = portraitObj.AddComponent<RectTransform>();
        portraitRect.anchorMin = new Vector2(-0.35f, -1.05f);
        portraitRect.anchorMax = new Vector2(1.35f, 1.05f);
        portraitRect.offsetMin = Vector2.zero;
        portraitRect.offsetMax = Vector2.zero;
        portraitImage = portraitObj.AddComponent<Image>();

        // Etiqueta LIVE dentro del monitor
        GameObject liveBadge = new GameObject("LiveIndicator");
        liveBadge.transform.SetParent(monitorFrame.transform, false);
        RectTransform liveRect = liveBadge.AddComponent<RectTransform>();
        liveRect.anchorMin = new Vector2(0.05f, 0.84f);
        liveRect.anchorMax = new Vector2(0.45f, 0.96f);
        liveRect.offsetMin = Vector2.zero;
        liveRect.offsetMax = Vector2.zero;
        liveBadge.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f, 0.85f);

        Text liveText = CreateLabel(liveBadge.transform, "● LIVE", uiFont, 15, FontStyle.Bold, TextAnchor.MiddleCenter, thermalOrange);
        StretchFull(liveText.rectTransform);

        // Barra vertical de señal térmica entre el monitor y el texto
        GameObject meterBg = new GameObject("SignalMeterBg");
        meterBg.transform.SetParent(dialoguePanel.transform, false);
        RectTransform meterBgRect = meterBg.AddComponent<RectTransform>();
        meterBgRect.anchorMin = new Vector2(0.215f, 0.08f);
        meterBgRect.anchorMax = new Vector2(0.224f, 0.91f);
        meterBgRect.offsetMin = Vector2.zero;
        meterBgRect.offsetMax = Vector2.zero;
        meterBg.AddComponent<Image>().color = new Color(0.18f, 0.20f, 0.24f, 1f);

        GameObject meterFillObj = new GameObject("SignalMeterFill");
        meterFillObj.transform.SetParent(meterBg.transform, false);
        signalMeterFill = meterFillObj.AddComponent<RectTransform>();
        signalMeterFill.anchorMin = Vector2.zero;
        signalMeterFill.anchorMax = Vector2.one;
        signalMeterFill.pivot = new Vector2(0.5f, 0f);
        signalMeterFill.offsetMin = Vector2.zero;
        signalMeterFill.offsetMax = Vector2.zero;
        meterFillObj.AddComponent<Image>().color = thermalOrange;

        // --- MÓDULO DERECHO: TERMINAL DE COMUNICACIÓN ---
        // Línea superior de telemetría
        roleTagText = CreateLabel(dialoguePanel.transform, "TR-COM // FREQ 88.4 MHz", uiFont, 16, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.58f, 0.62f, 0.68f, 1f));
        roleTagText.rectTransform.anchorMin = new Vector2(0.245f, 0.80f);
        roleTagText.rectTransform.anchorMax = new Vector2(0.96f, 0.92f);
        roleTagText.rectTransform.offsetMin = Vector2.zero;
        roleTagText.rectTransform.offsetMax = Vector2.zero;

        // Nombre del interlocutor con subrayado térmico
        nameText = CreateLabel(dialoguePanel.transform, "INTERLOCUTOR", uiFont, 26, FontStyle.Bold, TextAnchor.MiddleLeft, thermalOrange);
        nameText.rectTransform.anchorMin = new Vector2(0.245f, 0.65f);
        nameText.rectTransform.anchorMax = new Vector2(0.96f, 0.80f);
        nameText.rectTransform.offsetMin = Vector2.zero;
        nameText.rectTransform.offsetMax = Vector2.zero;

        CreateStrip(dialoguePanel.transform, new Vector2(0.245f, 0.635f), new Vector2(0.96f, 0.645f), new Color(1f, 0.44f, 0.08f, 0.35f));

        // Cuerpo del mensaje
        bodyText = CreateLabel(dialoguePanel.transform, "", uiFont, 27, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.93f, 0.94f, 0.96f, 1f));
        bodyText.rectTransform.anchorMin = new Vector2(0.245f, 0.18f);
        bodyText.rectTransform.anchorMax = new Vector2(0.96f, 0.60f);
        bodyText.rectTransform.offsetMin = Vector2.zero;
        bodyText.rectTransform.offsetMax = Vector2.zero;

        // Indicador de control inferior
        promptText = CreateLabel(dialoguePanel.transform, "[E] SIGUIENTE ▸", uiFont, 19, FontStyle.Bold, TextAnchor.MiddleRight, thermalOrange);
        promptText.rectTransform.anchorMin = new Vector2(0.68f, 0.05f);
        promptText.rectTransform.anchorMax = new Vector2(0.96f, 0.17f);
        promptText.rectTransform.offsetMin = Vector2.zero;
        promptText.rectTransform.offsetMax = Vector2.zero;
    }

    private void CreateStrip(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject strip = new GameObject("Strip");
        strip.transform.SetParent(parent, false);
        RectTransform rect = strip.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        strip.AddComponent<Image>().color = color;
    }

    private Text CreateLabel(Transform parent, string content, Font font, int size, FontStyle style, TextAnchor align, Color color)
    {
        GameObject obj = new GameObject("Label");
        obj.transform.SetParent(parent, false);
        Text txt = obj.AddComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.alignment = align;
        txt.color = color;
        return txt;
    }

    private void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}