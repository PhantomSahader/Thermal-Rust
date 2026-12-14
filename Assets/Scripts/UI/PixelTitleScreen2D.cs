using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class PixelTitleScreen2D : MonoBehaviour
{
    public static bool IsTitleVisible { get; private set; }

    private CanvasGroup rootGroup;
    private RectTransform logoRect;
    private Text pixelModeLabel;
    private Text difficultyLabel;
    private bool launching;
    private bool isDestroyed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsTitleVisible = false;
    }

    private readonly Color thermalOrange = new Color(1f, 0.46f, 0.08f, 1f);
    private readonly Color electricCyan = new Color(0.24f, 0.96f, 1f, 1f);

    private void Awake()
    {
        isDestroyed = false;
        IsTitleVisible = true;
        BuildTitleOverlay();
    }

    private void Start()
    {
        if (CutsceneDirector2D.Instance != null)
        {
            CutsceneDirector2D.Instance.LockPlayerControl();
        }
        RefreshOptionLabels();
    }

    private void OnDisable()
    {
        IsTitleVisible = false;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        IsTitleVisible = false;
        StopAllCoroutines();
        rootGroup = null;
        logoRect = null;
        pixelModeLabel = null;
        difficultyLabel = null;
    }

    private void Update()
    {
        if (isDestroyed || !IsTitleVisible || launching) return;

        if (logoRect != null)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 2.6f) * 0.015f;
            logoRect.localScale = new Vector3(pulse, pulse, 1f);
        }

        RefreshOptionLabels();

        var kb = Keyboard.current;
        var pad = Gamepad.current;

        bool startPressed =
            (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
            (pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame));

        if (startPressed)
        {
            StartMissionFromTitle();
        }
    }

    public void StartMissionFromTitle()
    {
        if (launching) return;
        launching = true;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.95f, 0.02f);
        StartCoroutine(FadeOutAndLaunchIntroRoutine());
    }

    private void CyclePixelFilter()
    {
        if (PixelRetroCamera2D.Instance != null)
        {
            PixelRetroCamera2D.Instance.CyclePixelMode();
        }
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.TerminalInteract, 0.75f, 0.04f);
        RefreshOptionLabels();
    }

    private void ToggleComfortDifficulty()
    {
        if (PlayerStats2D.Instance != null)
        {
            PlayerStats2D.Instance.ComfortAssistMode = !PlayerStats2D.Instance.ComfortAssistMode;
        }
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.TerminalInteract, 0.75f, 0.04f);
        RefreshOptionLabels();
    }

    private void RefreshOptionLabels()
    {
        if (pixelModeLabel != null)
        {
            pixelModeLabel.text = PixelRetroCamera2D.Instance != null
                ? $"ESTILO VISUAL [F2]: {PixelRetroCamera2D.Instance.GetModeDisplayName()}"
                : "ESTILO VISUAL [F2]: HD NATIVO";
        }

        if (difficultyLabel != null)
        {
            bool comfort = PlayerStats2D.Instance != null && PlayerStats2D.Instance.ComfortAssistMode;
            difficultyLabel.text = comfort
                ? "MODO DE JUEGO: CÓMODO (ASISTENCIA TÉRMICA)"
                : "MODO DE JUEGO: ESTÁNDAR TÁCTICO";
            difficultyLabel.color = comfort ? electricCyan : Color.white;
        }
    }

    private IEnumerator FadeOutAndLaunchIntroRoutine()
    {
        float t = 0f;
        const float duration = 0.38f;
        while (t < duration && rootGroup != null && !isDestroyed)
        {
            t += Time.unscaledDeltaTime;
            rootGroup.alpha = 1f - Mathf.Clamp01(t / duration);
            yield return null;
        }

        IsTitleVisible = false;
        if (isDestroyed) yield break;

        if (CutsceneDirector2D.Instance != null)
        {
            CutsceneDirector2D.Instance.UnlockPlayerControl();
            CutsceneDirector2D.Instance.PlayIntro();
        }

        if (this != null && gameObject != null)
        {
            Destroy(gameObject);
        }
    }

    private void BuildTitleOverlay()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        int bestScore = PlayerPrefs.GetInt("ThermalRust_S02_BestScore", 0);

        GameObject canvasObj = new GameObject("PixelTitleScreen_Canvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 145;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        GameObject rootObj = new GameObject("TitleRoot");
        rootObj.transform.SetParent(canvasObj.transform, false);
        RectTransform rootRect = rootObj.AddComponent<RectTransform>();
        SetAnchors(rootRect, Vector2.zero, Vector2.one);
        rootGroup = rootObj.AddComponent<CanvasGroup>();

        CreateBlock(rootObj.transform, Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.05f, 0.72f));

        logoRect = CreateBlock(rootObj.transform, new Vector2(0.20f, 0.54f), new Vector2(0.80f, 0.84f), new Color(0.05f, 0.07f, 0.10f, 0.92f));
        CreateBlock(logoRect, new Vector2(0f, 0.96f), new Vector2(1f, 1f), thermalOrange);
        CreateBlock(logoRect, new Vector2(0f, 0f), new Vector2(1f, 0.03f), electricCyan);

        Text badge = CreateLabel(logoRect, "PROYECTO VIRTROPOLIS // DEMO JUGABLE PIXEL-ART", font, 19, FontStyle.Bold, TextAnchor.MiddleCenter, electricCyan);
        SetAnchors(badge.rectTransform, new Vector2(0.05f, 0.74f), new Vector2(0.95f, 0.92f));

        Text mainLogo = CreateLabel(logoRect, "THERMAL RUST", font, 74, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        SetAnchors(mainLogo.rectTransform, new Vector2(0.04f, 0.30f), new Vector2(0.96f, 0.76f));

        Text subLogo = CreateLabel(logoRect, "SECTOR 02: LAS CALDERAS TÉRMICAS", font, 25, FontStyle.Bold, TextAnchor.MiddleCenter, thermalOrange);
        SetAnchors(subLogo.rectTransform, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.30f));

        RectTransform menuCard = CreateBlock(rootObj.transform, new Vector2(0.29f, 0.14f), new Vector2(0.71f, 0.49f), new Color(0.06f, 0.08f, 0.11f, 0.94f));

        CreateButton(menuCard, font, "▸ INICIAR INCURSIÓN [ENTER / ESPACIO]", new Vector2(0.07f, 0.66f), new Vector2(0.93f, 0.89f), thermalOrange, StartMissionFromTitle);
        pixelModeLabel = CreateButton(menuCard, font, "ESTILO VISUAL [F2]: PIXEL-ART NÍTIDO (360p)", new Vector2(0.07f, 0.40f), new Vector2(0.93f, 0.60f), new Color(0.13f, 0.17f, 0.24f, 1f), CyclePixelFilter);
        difficultyLabel = CreateButton(menuCard, font, "MODO DE JUEGO: ESTÁNDAR TÁCTICO", new Vector2(0.07f, 0.17f), new Vector2(0.93f, 0.36f), new Color(0.13f, 0.17f, 0.24f, 1f), ToggleComfortDifficulty);

        string recordTxt = bestScore > 0
            ? $"RÉCORD GUARDADO DEL SECTOR 02: {bestScore:D6} PUNTOS"
            : "INCLUYE PARRY TÉRMICO, MODO FUSIÓN [Q], FORJA DE MÓDULOS Y DRON CHISPA-02";

        Text footer = CreateLabel(menuCard, recordTxt, font, 15, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.72f, 0.78f, 0.86f, 1f));
        SetAnchors(footer.rectTransform, new Vector2(0.04f, 0.02f), new Vector2(0.96f, 0.15f));
    }

    private static RectTransform CreateBlock(Transform parent, Vector2 min, Vector2 max, Color col)
    {
        GameObject obj = new GameObject("Block");
        obj.transform.SetParent(parent, false);
        RectTransform r = obj.AddComponent<RectTransform>();
        SetAnchors(r, min, max);
        obj.AddComponent<Image>().color = col;
        return r;
    }

    private static Text CreateLabel(Transform parent, string content, Font font, int size, FontStyle style, TextAnchor align, Color col)
    {
        GameObject obj = new GameObject("Label");
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();
        Text t = obj.AddComponent<Text>();
        t.text = content;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = col;
        return t;
    }

    private static Text CreateButton(Transform parent, Font font, string text, Vector2 min, Vector2 max, Color bgCol, UnityAction onClick)
    {
        RectTransform rect = CreateBlock(parent, min, max, bgCol);
        Button btn = rect.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        Text label = CreateLabel(rect, text, font, 19, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        SetAnchors(label.rectTransform, new Vector2(0.03f, 0f), new Vector2(0.97f, 1f));
        return label;
    }

    private static void SetAnchors(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
