using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class TacticalPauseMenu2D : MonoBehaviour
{
    public static TacticalPauseMenu2D Instance { get; private set; }

    [Serializable]
    public struct ZoneWarpPoint
    {
        public string label;
        public Vector3 worldPosition;
        public string objectiveHint;
    }

    [Header("Menú de Pausa y Comodidad ([P] / [Tab] / [ESC])")]
    [SerializeField] private int pauseSortingOrder = 140;
    [SerializeField] private string sectorDisplayTitle = "SECTOR 02: LAS CALDERAS TÉRMICAS";

    public bool IsPaused { get; private set; }

    [SerializeField] private List<ZoneWarpPoint> warpPoints = new List<ZoneWarpPoint>();
    private GameObject pauseCanvasRoot;
    private Transform warpContainer;
    private Text comfortModeButtonText;
    private Text pixelFilterButtonText;
    private Text shakeButtonText;
    private Text audioButtonText;

    private int shakeStepIndex; // 0 = 100%, 1 = 50%, 2 = 0%
    private int audioStepIndex; // 0 = 100%, 1 = 50%, 2 = 0%
    private bool dialogueWasOpenThisFrame;
    private bool isDestroyed;
    private bool isQuitting;

    private readonly Color thermalOrange = new Color(1f, 0.44f, 0.08f, 1f);
    private readonly Color electricCyan = new Color(0.22f, 0.94f, 1f, 1f);
    private readonly Color darkCard = new Color(0.06f, 0.07f, 0.10f, 0.96f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject.GetComponents<Component>().Length <= 2 ? (UnityEngine.Object)gameObject : this);
            return;
        }
        isDestroyed = false;
        isQuitting = false;
        Instance = this;
        BuildPauseUI();
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDisable()
    {
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }
        pauseCanvasRoot = null;
        warpContainer = null;
        comfortModeButtonText = null;
        pixelFilterButtonText = null;
        shakeButtonText = null;
        audioButtonText = null;
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (isDestroyed || isQuitting) return;
        dialogueWasOpenThisFrame = DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen;
    }

    private void Update()
    {
        if (isDestroyed || isQuitting) return;
        if (PixelTitleScreen2D.IsTitleVisible) return;

        if (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsOutroPlaying)
        {
            return;
        }

        if (PlayerStats2D.Instance != null && PlayerStats2D.Instance.IsMissionCompleted)
        {
            return;
        }

        var kb = Keyboard.current;
        var pad = Gamepad.current;

        bool dedicatedPauseKey =
            (kb != null && (kb.pKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) ||
            (pad != null && pad.startButton.wasPressedThisFrame);

        bool escPressedWhenFree =
            kb != null &&
            kb.escapeKey.wasPressedThisFrame &&
            !dialogueWasOpenThisFrame &&
            (DialogueManagerZZZ.Instance == null || !DialogueManagerZZZ.Instance.IsDialogueOpen);

        if (dedicatedPauseKey || escPressedWhenFree)
        {
            TogglePause();
        }
    }

    public void RegisterZoneWarpPoints(ZoneWarpPoint[] points)
    {
        warpPoints.Clear();
        if (points != null)
        {
            warpPoints.AddRange(points);
        }
        RebuildWarpButtons();
    }

    public void TogglePause()
    {
        SetPaused(!IsPaused);
    }

    public void SetPaused(bool pauseState)
    {
        if (IsPaused == pauseState) return;
        IsPaused = pauseState;

        Time.timeScale = IsPaused ? 0f : 1f;
        if (pauseCanvasRoot != null)
        {
            pauseCanvasRoot.SetActive(IsPaused);
        }

        if (IsPaused)
        {
            RefreshToggleLabels();
        }
    }

    private void ToggleComfortMode()
    {
        if (PlayerStats2D.Instance != null)
        {
            PlayerStats2D.Instance.ComfortAssistMode = !PlayerStats2D.Instance.ComfortAssistMode;
        }
        RefreshToggleLabels();
    }

    private void CyclePixelFilterFromPause()
    {
        if (PixelRetroCamera2D.Instance != null)
        {
            PixelRetroCamera2D.Instance.CyclePixelMode();
        }
        RefreshToggleLabels();
    }

    private void CycleScreenShake()
    {
        shakeStepIndex = (shakeStepIndex + 1) % 3;
        float scale = shakeStepIndex == 0 ? 1f : (shakeStepIndex == 1 ? 0.5f : 0f);
        ScreenFeedback2D.SetShakeScale(scale);
        RefreshToggleLabels();
    }

    private void CycleMasterAudio()
    {
        audioStepIndex = (audioStepIndex + 1) % 3;
        AudioListener.volume = audioStepIndex == 0 ? 1f : (audioStepIndex == 1 ? 0.5f : 0f);
        RefreshToggleLabels();
    }

    private void WarpPlayerToZone(ZoneWarpPoint wp)
    {
        SetPaused(false);

        if (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene)
        {
            CutsceneDirector2D.Instance.SetFadeAlpha(0f);
            CutsceneDirector2D.Instance.SetLetterbox(false, 0.2f);
            CutsceneDirector2D.Instance.ForceReleaseCameraControl();
            CutsceneDirector2D.Instance.ForceUnlockPlayerControl();
        }

        PlayerMovement2D player = FindFirstObjectByType<PlayerMovement2D>();
        if (player != null)
        {
            player.transform.position = wp.worldPosition;
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(wp.worldPosition.x, wp.worldPosition.y + 2.2f, cam.transform.position.z);
            }
        }

        if (PlayerStats2D.Instance != null)
        {
            PlayerStats2D.Instance.SetCheckpoint(wp.worldPosition, $"SALTO TÁCTICO // {wp.label}");
            if (!string.IsNullOrEmpty(wp.objectiveHint))
            {
                PlayerStats2D.Instance.SetObjective(wp.objectiveHint);
            }
        }
    }

    private void RestartCurrentScene()
    {
        Time.timeScale = 1f;
        IsPaused = false;
        ThermalPostProcess2D.NotifySceneTransitionStarting();
        Scene active = SceneManager.GetActiveScene();
        if (active.buildIndex >= 0)
        {
            SceneManager.LoadScene(active.buildIndex);
        }
        else if (!string.IsNullOrEmpty(active.path))
        {
            SceneManager.LoadScene(active.path);
        }
        else
        {
            SceneManager.LoadScene(active.name);
        }
    }

    private void RefreshToggleLabels()
    {
        if (comfortModeButtonText != null)
        {
            bool on = PlayerStats2D.Instance != null && PlayerStats2D.Instance.ComfortAssistMode;
            comfortModeButtonText.text = on
                ? "ASISTENCIA TÉRMICA (MODO CÓMODO): ACTIVADA"
                : "ASISTENCIA TÉRMICA (MODO CÓMODO): ESTÁNDAR";
            comfortModeButtonText.color = on ? electricCyan : Color.white;
        }

        if (pixelFilterButtonText != null)
        {
            pixelFilterButtonText.text = PixelRetroCamera2D.Instance != null
                ? $"FILTRO [F2]: {PixelRetroCamera2D.Instance.GetModeDisplayName()}"
                : "FILTRO [F2]: HD NATIVO";
        }

        if (shakeButtonText != null)
        {
            string label = shakeStepIndex == 0 ? "100%" : (shakeStepIndex == 1 ? "50%" : "DESACTIVADO");
            shakeButtonText.text = $"TEMBLOR DE CÁMARA: {label}";
        }

        if (audioButtonText != null)
        {
            string label = audioStepIndex == 0 ? "100%" : (audioStepIndex == 1 ? "50%" : "SILENCIO");
            audioButtonText.text = $"VOLUMEN GENERAL: {label}";
        }
    }

    private void BuildPauseUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        pauseCanvasRoot = new GameObject("TacticalPause_Canvas");
        pauseCanvasRoot.transform.SetParent(transform, false);

        Canvas canvas = pauseCanvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = pauseSortingOrder;

        CanvasScaler scaler = pauseCanvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        pauseCanvasRoot.AddComponent<GraphicRaycaster>();

        CreateBlock(pauseCanvasRoot.transform, Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.04f, 0.78f));

        RectTransform card = CreateBlock(pauseCanvasRoot.transform, new Vector2(0.17f, 0.13f), new Vector2(0.83f, 0.87f), darkCard);
        CreateBlock(card, new Vector2(0f, 0.985f), new Vector2(1f, 1f), thermalOrange);
        CreateBlock(card, new Vector2(0f, 0f), new Vector2(1f, 0.015f), electricCyan);

        Text header = CreateLabel(card, "TR-OS // PAUSA TÁCTICA Y CONTROL DE DEMO", font, 18, FontStyle.Bold, TextAnchor.MiddleLeft, thermalOrange);
        SetAnchors(header.rectTransform, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.96f));

        Text title = CreateLabel(card, sectorDisplayTitle, font, 36, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        SetAnchors(title.rectTransform, new Vector2(0.04f, 0.80f), new Vector2(0.96f, 0.89f));

        Text leftHeader = CreateLabel(card, "OPCIONES Y ACCESIBILIDAD", font, 17, FontStyle.Bold, TextAnchor.MiddleLeft, electricCyan);
        SetAnchors(leftHeader.rectTransform, new Vector2(0.04f, 0.71f), new Vector2(0.48f, 0.77f));

        CreateButton(card, font, "[ESC / P] REANUDAR INCURSIÓN", new Vector2(0.04f, 0.60f), new Vector2(0.47f, 0.69f), thermalOrange, () => SetPaused(false));
        pixelFilterButtonText = CreateButton(card, font, "FILTRO [F2]: PIXEL-ART NÍTIDO (360p)", new Vector2(0.04f, 0.495f), new Vector2(0.47f, 0.58f), new Color(0.13f, 0.17f, 0.23f, 1f), CyclePixelFilterFromPause);
        comfortModeButtonText = CreateButton(card, font, "ASISTENCIA TÉRMICA: ESTÁNDAR", new Vector2(0.04f, 0.39f), new Vector2(0.47f, 0.475f), new Color(0.13f, 0.17f, 0.23f, 1f), ToggleComfortMode);
        shakeButtonText = CreateButton(card, font, "TEMBLOR DE CÁMARA: 100%", new Vector2(0.04f, 0.285f), new Vector2(0.47f, 0.37f), new Color(0.13f, 0.17f, 0.23f, 1f), CycleScreenShake);
        audioButtonText = CreateButton(card, font, "VOLUMEN GENERAL: 100%", new Vector2(0.04f, 0.18f), new Vector2(0.47f, 0.265f), new Color(0.13f, 0.17f, 0.23f, 1f), CycleMasterAudio);
        CreateButton(card, font, "REINICIAR SECTOR DESDE CERO", new Vector2(0.04f, 0.07f), new Vector2(0.47f, 0.16f), new Color(0.32f, 0.13f, 0.13f, 1f), RestartCurrentScene);

        Text rightHeader = CreateLabel(card, "SALTO RÁPIDO DE ZONA (SHOWCASE DEMO)", font, 17, FontStyle.Bold, TextAnchor.MiddleLeft, electricCyan);
        SetAnchors(rightHeader.rectTransform, new Vector2(0.53f, 0.71f), new Vector2(0.96f, 0.77f));

        GameObject warpRoot = new GameObject("WarpButtonsContainer");
        warpRoot.transform.SetParent(card, false);
        RectTransform wRect = warpRoot.AddComponent<RectTransform>();
        SetAnchors(wRect, new Vector2(0.53f, 0.08f), new Vector2(0.96f, 0.69f));
        warpContainer = warpRoot.transform;

        RebuildWarpButtons();
        pauseCanvasRoot.SetActive(false);
    }

    private void RebuildWarpButtons()
    {
        if (warpContainer == null) return;

        for (int i = warpContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(warpContainer.GetChild(i).gameObject);
        }

        if (warpPoints.Count == 0) return;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        float slotHeight = 1f / Mathf.Max(5, warpPoints.Count);

        for (int i = 0; i < warpPoints.Count; i++)
        {
            ZoneWarpPoint wp = warpPoints[i];
            float top = 1f - i * slotHeight;
            float bottom = top - slotHeight + 0.025f;

            CreateButton(
                warpContainer,
                font,
                $"▸ {wp.label.ToUpper()}",
                new Vector2(0f, Mathf.Clamp01(bottom)),
                new Vector2(1f, Mathf.Clamp01(top)),
                new Color(0.12f, 0.15f, 0.20f, 1f),
                () => WarpPlayerToZone(wp));
        }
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

        Text label = CreateLabel(rect, text, font, 17, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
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
