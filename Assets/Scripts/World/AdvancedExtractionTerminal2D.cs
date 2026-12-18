using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AdvancedExtractionTerminal2D : MonoBehaviour
{
    [Header("Interacción y Seguridad")]
    [SerializeField] private float interactRadius = 6.2f;
    [Tooltip("Enemigos o guardianes que deben ser derrotados antes de desbloquear la terminal.")]
    [SerializeField] private GameObject[] requiredDefeatedGuardians;
    [SerializeField] private bool playExtractionDialogue = true;
    [SerializeField] private string terminalSpeakerName = "CONSOLA CENTRAL // NÚCLEO 02";
    [SerializeField] private Sprite terminalPortrait;
    [TextArea(2, 4)]
    [SerializeField] private string[] extractionDialogueLines = new string[]
    {
        "ENLACE ESTABLECIDO. Llave térmica de Vesper verificada.",
        "Iniciando volcado de datos cifrados de CIBER-SEC y sobrecarga controlada del reactor..."
    };

    [Header("Outro Cinematográfico Opcional (CutsceneDirector2D)")]
    [Tooltip("Si está activo, dispara barras negras, sobrecarga de luz y fundido a negro suave antes de mostrar el panel final.")]
    [SerializeField] private bool playCinematicOutro = true;
    [SerializeField] private CutsceneDirector2D cutsceneDirector;
    [SerializeField] private Light2D[] terminalOverloadLights;
    [SerializeField] private Transform customOutroCameraFocus;

    [Header("Panel Final de Extracción")]
    [Tooltip("Panel UI personalizado opcional. Si se deja vacío se construye el panel táctico de resultados automáticamente.")]
    [SerializeField] private string sectorTitle = "SECTOR 02: LAS CALDERAS TÉRMICAS";
    [SerializeField] private GameObject customFinalPanel;
    [SerializeField] private int finalPanelSortingOrder = 130;
    [SerializeField] private UnityEvent onExtractionStarted;
    [SerializeField] private UnityEvent onFinalPanelShown;

    private Transform playerTransform;
    private PlayerStats2D playerStats;
    private Light2D consoleLight;
    private SpriteRenderer screenRenderer;
    private TextMesh floatingPrompt;

    private GameObject proceduralPanelRoot;
    private CanvasGroup proceduralPanelGroup;
    private Text rankLetterText;
    private Text statsSummaryText;
    private Text scoreTotalText;

    private bool isLockedByGuardians;
    private bool isExtracting;
    private bool finalPanelVisible;

    private readonly Color lockedRed = new Color(1f, 0.18f, 0.14f, 1f);
    private readonly Color readyCyan = new Color(0.22f, 0.95f, 1f, 1f);
    private readonly Color thermalOrange = new Color(1f, 0.44f, 0.08f, 1f);

    private void Awake()
    {
        if (cutsceneDirector == null)
        {
            cutsceneDirector = CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>();
        }

        if (GetComponentInChildren<SpriteRenderer>() == null)
        {
            BuildProceduralTerminalVisual();
        }

        CreateFloatingPrompt();
        if (customFinalPanel != null)
        {
            customFinalPanel.SetActive(false);
        }
    }

    private void Start()
    {
        LocatePlayer();
    }

    private void Update()
    {
        if (finalPanelVisible)
        {
            HandleFinalPanelHotkeys();
            return;
        }

        if (isExtracting) return;

        if (playerTransform == null)
        {
            LocatePlayer();
            if (playerTransform == null) return;
        }

        UpdateGuardianLockStatus();
        AnimateTerminalIdle();

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        bool inRange = dist <= interactRadius;
        bool narrativeBusy =
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen) ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene);

        if (floatingPrompt != null)
        {
            floatingPrompt.gameObject.SetActive(inRange && !narrativeBusy);
            if (inRange && !narrativeBusy)
            {
                float bob = Mathf.Sin(Time.time * 4.8f) * 0.14f;
                floatingPrompt.transform.localPosition = new Vector3(0f, 7.6f + bob, 0f);
                floatingPrompt.text = isLockedByGuardians
                    ? "BLOQUEO CIBER-SEC ACTIVO"
                    : "[E] EXTRAER DATOS Y SOBRECARGAR";
                floatingPrompt.color = isLockedByGuardians ? lockedRed : readyCyan;
            }
        }

        if (!inRange || narrativeBusy || isLockedByGuardians) return;

        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool interactPressed =
            (kb != null && kb.eKey.wasPressedThisFrame) ||
            (pad != null && (pad.buttonNorth.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame));

        if (interactPressed && Time.timeScale > 0.001f)
        {
            StartCoroutine(BeginExtractionSequenceRoutine());
        }
    }

    public void SetRequiredGuardians(GameObject[] guardians)
    {
        requiredDefeatedGuardians = guardians;
        UpdateGuardianLockStatus();
    }

    public void SetOverloadLights(Light2D[] lights)
    {
        terminalOverloadLights = lights;
    }

    private void UpdateGuardianLockStatus()
    {
        bool anyAlive = false;
        if (requiredDefeatedGuardians != null)
        {
            for (int i = 0; i < requiredDefeatedGuardians.Length; i++)
            {
                GameObject g = requiredDefeatedGuardians[i];
                if (g != null && g.activeInHierarchy)
                {
                    anyAlive = true;
                    break;
                }
            }
        }

        if (isLockedByGuardians && !anyAlive)
        {
            ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 7.2f, "TERMINAL DE EXTRACCIÓN DESBLOQUEADA", readyCyan, 1.15f);
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.9f, 0.02f);
            if (playerStats != null)
            {
                playerStats.SetObjective("ACTIVA LA TERMINAL DE EXTRACCIÓN DEL NÚCLEO [E]");
            }
        }

        isLockedByGuardians = anyAlive;
    }

    private void AnimateTerminalIdle()
    {
        Color activeCol = isLockedByGuardians ? lockedRed : readyCyan;
        float pulse = 0.85f + Mathf.Sin(Time.time * 4.2f) * 0.25f;

        if (screenRenderer != null)
        {
            screenRenderer.color = activeCol * pulse;
        }

        if (consoleLight != null)
        {
            consoleLight.color = activeCol;
            consoleLight.intensity = (isLockedByGuardians ? 1.3f : 2.1f) * pulse;
        }
    }

    private IEnumerator BeginExtractionSequenceRoutine()
    {
        isExtracting = true;
        if (floatingPrompt != null) floatingPrompt.gameObject.SetActive(false);

        if (playerStats != null)
        {
            playerStats.CompleteMission();
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.TerminalInteract, 0.95f, 0.02f);
        onExtractionStarted?.Invoke();

        if (cutsceneDirector == null)
        {
            cutsceneDirector = CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>();
        }

        if (cutsceneDirector != null)
        {
            cutsceneDirector.LockPlayerControl();
        }

        if (playExtractionDialogue && extractionDialogueLines != null && extractionDialogueLines.Length > 0)
        {
            if (cutsceneDirector != null)
            {
                yield return cutsceneDirector.PlayDialogueAndWaitRoutine(terminalSpeakerName, terminalPortrait, extractionDialogueLines);
            }
            else if (DialogueManagerZZZ.Instance != null)
            {
                DialogueManagerZZZ.Instance.StartDialogue(terminalSpeakerName, terminalPortrait, extractionDialogueLines);
                yield return null;
                while (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen)
                {
                    yield return null;
                }
            }
        }

        if (playCinematicOutro && cutsceneDirector != null)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.CoreOverload, 0.95f, 0.01f);
            Transform focus = customOutroCameraFocus != null ? customOutroCameraFocus : transform;

            Light2D[] combinedLights = BuildCombinedOverloadLights();
            bool outroFinished = false;
            cutsceneDirector.PlayOutro(() => outroFinished = true, combinedLights, focus);

            while (!outroFinished)
            {
                yield return null;
            }
        }

        ShowFinalExtractionPanel();
    }

    private Light2D[] BuildCombinedOverloadLights()
    {
        if (consoleLight == null) return terminalOverloadLights;
        if (terminalOverloadLights == null || terminalOverloadLights.Length == 0)
        {
            return new[] { consoleLight };
        }

        Light2D[] arr = new Light2D[terminalOverloadLights.Length + 1];
        for (int i = 0; i < terminalOverloadLights.Length; i++) arr[i] = terminalOverloadLights[i];
        arr[terminalOverloadLights.Length] = consoleLight;
        return arr;
    }

    private void ShowFinalExtractionPanel()
    {
        finalPanelVisible = true;
        onFinalPanelShown?.Invoke();

        if (customFinalPanel != null)
        {
            EnsureCanvasAboveOutroFade(customFinalPanel);
            customFinalPanel.SetActive(true);
            return;
        }

        if (proceduralPanelRoot == null)
        {
            BuildProceduralFinalPanel();
        }

        PopulateFinalStats();
        proceduralPanelRoot.SetActive(true);
        StartCoroutine(AnimateFinalPanelEntryRoutine());
    }

    private void PopulateFinalStats()
    {
        if (playerStats == null)
        {
            LocatePlayer();
        }

        string rank = playerStats != null ? playerStats.CalculateMissionRank() : "A";
        float time = playerStats != null ? playerStats.MissionElapsedTime : Time.timeSinceLevelLoad;
        int mins = Mathf.FloorToInt(time / 60f);
        float secs = time % 60f;
        int kills = playerStats != null ? playerStats.EnemiesDefeated : 0;
        int maxCombo = playerStats != null ? playerStats.MaxCombo : 0;
        int cores = playerStats != null ? playerStats.DataCoresCollected : 0;
        int totalCores = playerStats != null ? playerStats.TotalDataCoresInSector : 3;
        int dmg = playerStats != null ? Mathf.RoundToInt(playerStats.TotalDamageTaken) : 0;
        int score = playerStats != null ? playerStats.Score : 1500;

        if (rankLetterText != null)
        {
            rankLetterText.text = rank;
            rankLetterText.color = rank == "S" ? readyCyan : (rank == "A" ? thermalOrange : Color.white);
        }

        if (statsSummaryText != null)
        {
            statsSummaryText.text =
                $"TIEMPO DE INCURSIÓN:          {mins:00}:{secs:00.0}\n" +
                $"UNIDADES CIBER-SEC ABATIDAS:  {kills}\n" +
                $"COMBO TÉRMICO MÁXIMO:         x{maxCombo}\n" +
                $"NÚCLEOS DE DATOS EXTRAÍDOS:   {cores} / {totalCores}\n" +
                $"DAÑO TÉRMICO RECIBIDO:        {dmg} HP";
        }

        if (scoreTotalText != null)
        {
            int best = TacticalToastManager2D.RecordAndGetBestScore(score);
            string sectorTag = !string.IsNullOrEmpty(sectorTitle) && sectorTitle.IndexOf("03", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? "RÉCORD SECTOR 03"
                : "RÉCORD SECTOR 02";
            scoreTotalText.text = $"PUNTUACIÓN FINAL: {score:D6}   ▪   {sectorTag}: {best:D6}";
        }
    }

    private IEnumerator AnimateFinalPanelEntryRoutine()
    {
        if (proceduralPanelGroup == null) yield break;

        proceduralPanelGroup.alpha = 0f;
        RectTransform card = proceduralPanelGroup.GetComponent<RectTransform>();
        float t = 0f;
        const float duration = 0.42f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float p = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 3f);
            proceduralPanelGroup.alpha = p;
            if (card != null)
            {
                float s = Mathf.Lerp(0.92f, 1f, p);
                card.localScale = new Vector3(s, s, 1f);
            }
            yield return null;
        }

        proceduralPanelGroup.alpha = 1f;
        if (card != null) card.localScale = Vector3.one;
    }

    private void HandleFinalPanelHotkeys()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;

        bool restart =
            (kb != null && kb.rKey.wasPressedThisFrame) ||
            (pad != null && pad.selectButton.wasPressedThisFrame);

        bool explore =
            (kb != null && kb.cKey.wasPressedThisFrame) ||
            (pad != null && pad.buttonEast.wasPressedThisFrame);

        bool finishDemo =
            (kb != null && kb.escapeKey.wasPressedThisFrame) ||
            (pad != null && pad.startButton.wasPressedThisFrame);

        if (restart)
        {
            RestartDemoScene();
        }
        else if (explore)
        {
            ContinueExploringSector();
        }
        else if (finishDemo)
        {
            FinishDemoSession();
        }
    }

    public void RestartDemoScene()
    {
        Time.timeScale = 1f;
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

    public void FinishDemoSession()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void ContinueExploringSector()
    {
        finalPanelVisible = false;
        isExtracting = false;

        if (proceduralPanelRoot != null) proceduralPanelRoot.SetActive(false);
        if (customFinalPanel != null) customFinalPanel.SetActive(false);

        if (cutsceneDirector != null)
        {
            cutsceneDirector.FadeFromBlack(0.55f);
            cutsceneDirector.SetLetterbox(false, 0.4f);
            cutsceneDirector.ForceReleaseCameraControl();
            cutsceneDirector.ForceUnlockPlayerControl();
        }
    }

    private void EnsureCanvasAboveOutroFade(GameObject panel)
    {
        Canvas existing = panel.GetComponentInParent<Canvas>();
        if (existing != null && existing.sortingOrder < finalPanelSortingOrder)
        {
            existing.sortingOrder = finalPanelSortingOrder;
        }
    }

    private void LocatePlayer()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null)
        {
            playerTransform = pm.transform;
            playerStats = pm.GetComponent<PlayerStats2D>();
        }
    }

    private void CreateFloatingPrompt()
    {
        GameObject obj = new GameObject("TerminalPrompt");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 7.6f, 0f);

        floatingPrompt = obj.AddComponent<TextMesh>();
        floatingPrompt.text = "[E] EXTRAER DATOS";
        floatingPrompt.fontSize = 42;
        floatingPrompt.characterSize = 0.13f;
        floatingPrompt.fontStyle = FontStyle.Bold;
        floatingPrompt.anchor = TextAnchor.MiddleCenter;
        floatingPrompt.alignment = TextAlignment.Center;
        floatingPrompt.color = readyCyan;

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 35;

        obj.SetActive(false);
    }

    private void BuildProceduralTerminalVisual()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        Sprite sq = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        CreateSpritePart("BasePedestal", sq, new Vector3(0f, 1.2f, 0f), new Vector3(5.6f, 2.4f, 1f), new Color(0.12f, 0.14f, 0.18f, 1f), -3);
        CreateSpritePart("MainTower", sq, new Vector3(0f, 4.1f, 0f), new Vector3(3.8f, 5.2f, 1f), new Color(0.18f, 0.21f, 0.27f, 1f), -2);
        CreateSpritePart("OrangeTrim", sq, new Vector3(0f, 6.55f, 0f), new Vector3(4.2f, 0.35f, 1f), thermalOrange, -1);

        GameObject screenObj = CreateSpritePart("HoloScreen", sq, new Vector3(0f, 4.3f, 0f), new Vector3(2.7f, 2.1f, 1f), readyCyan, -1);
        screenRenderer = screenObj.GetComponent<SpriteRenderer>();

        GameObject lightObj = new GameObject("TerminalCoreLight2D");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 4.4f, 0f);
        consoleLight = lightObj.AddComponent<Light2D>();
        consoleLight.lightType = Light2D.LightType.Point;
        consoleLight.pointLightInnerRadius = 1.2f;
        consoleLight.pointLightOuterRadius = 12f;
        consoleLight.intensity = 2.0f;
        consoleLight.color = readyCyan;
    }

    private GameObject CreateSpritePart(string partName, Sprite sprite, Vector3 localPos, Vector3 scale, Color color, int order)
    {
        GameObject obj = new GameObject(partName);
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = scale;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return obj;
    }

    private void BuildProceduralFinalPanel()
    {
        EnsureEventSystemExists();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color darkCard = new Color(0.06f, 0.07f, 0.10f, 0.96f);

        proceduralPanelRoot = new GameObject("ExtractionFinalPanel_Canvas");
        proceduralPanelRoot.transform.SetParent(transform, false);

        Canvas canvas = proceduralPanelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = finalPanelSortingOrder;

        CanvasScaler scaler = proceduralPanelRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        proceduralPanelRoot.AddComponent<GraphicRaycaster>();

        GameObject cardObj = new GameObject("MissionCompleteCard");
        cardObj.transform.SetParent(proceduralPanelRoot.transform, false);
        RectTransform card = cardObj.AddComponent<RectTransform>();
        card.anchorMin = new Vector2(0.18f, 0.14f);
        card.anchorMax = new Vector2(0.82f, 0.86f);
        card.offsetMin = Vector2.zero;
        card.offsetMax = Vector2.zero;

        proceduralPanelGroup = cardObj.AddComponent<CanvasGroup>();
        cardObj.AddComponent<Image>().color = darkCard;

        CreateUiBlock(card, new Vector2(0f, 0.985f), new Vector2(1f, 1f), thermalOrange);
        CreateUiBlock(card, new Vector2(0f, 0f), new Vector2(1f, 0.015f), readyCyan);

        Text tag = CreateUiLabel(card, "TR-OPS // EXTRACCIÓN DE NÚCLEO COMPLETADA", font, 19, FontStyle.Bold, TextAnchor.MiddleLeft, thermalOrange);
        SetRect(tag.rectTransform, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.95f));

        Text title = CreateUiLabel(card, sectorTitle, font, 42, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        SetRect(title.rectTransform, new Vector2(0.05f, 0.77f), new Vector2(0.95f, 0.88f));

        CreateUiBlock(card, new Vector2(0.05f, 0.745f), new Vector2(0.95f, 0.752f), new Color(1f, 0.44f, 0.08f, 0.4f));

        statsSummaryText = CreateUiLabel(card, "", font, 24, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.88f, 0.91f, 0.96f, 1f));
        statsSummaryText.lineSpacing = 1.35f;
        SetRect(statsSummaryText.rectTransform, new Vector2(0.05f, 0.30f), new Vector2(0.66f, 0.72f));

        RectTransform rankBox = CreateUiBlock(card, new Vector2(0.69f, 0.33f), new Vector2(0.94f, 0.71f), new Color(0.10f, 0.12f, 0.16f, 1f));
        Text rankHeader = CreateUiLabel(rankBox, "EVALUACIÓN", font, 18, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.68f, 0.72f, 0.78f, 1f));
        SetRect(rankHeader.rectTransform, new Vector2(0f, 0.78f), new Vector2(1f, 0.95f));

        rankLetterText = CreateUiLabel(rankBox, "S", font, 118, FontStyle.Bold, TextAnchor.MiddleCenter, readyCyan);
        SetRect(rankLetterText.rectTransform, new Vector2(0f, 0.06f), new Vector2(1f, 0.78f));

        scoreTotalText = CreateUiLabel(card, "PUNTUACIÓN TÁCTICA TOTAL: 000000", font, 27, FontStyle.Bold, TextAnchor.MiddleLeft, readyCyan);
        SetRect(scoreTotalText.rectTransform, new Vector2(0.05f, 0.19f), new Vector2(0.95f, 0.28f));

        CreateActionButton(card, font, "[C] SEGUIR EXPLORANDO", new Vector2(0.05f, 0.06f), new Vector2(0.35f, 0.155f), new Color(0.18f, 0.22f, 0.29f, 1f), ContinueExploringSector);
        CreateActionButton(card, font, "[R] REINICIAR SECTOR", new Vector2(0.37f, 0.06f), new Vector2(0.64f, 0.155f), new Color(0.24f, 0.28f, 0.36f, 1f), RestartDemoScene);
        CreateActionButton(card, font, "[ESC] FINALIZAR DEMO", new Vector2(0.66f, 0.06f), new Vector2(0.94f, 0.155f), thermalOrange, FinishDemoSession);

        proceduralPanelRoot.SetActive(false);
    }

    private static RectTransform CreateUiBlock(Transform parent, Vector2 min, Vector2 max, Color color)
    {
        GameObject obj = new GameObject("Block");
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        SetRect(rect, min, max);
        Image img = obj.AddComponent<Image>();
        img.color = color;
        return rect;
    }

    private static Text CreateUiLabel(Transform parent, string text, Font font, int size, FontStyle style, TextAnchor align, Color color)
    {
        GameObject obj = new GameObject("Label");
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();
        Text t = obj.AddComponent<Text>();
        t.text = text;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        return t;
    }

    private static void CreateActionButton(Transform parent, Font font, string label, Vector2 min, Vector2 max, Color bgColor, UnityAction onClick)
    {
        RectTransform btnRect = CreateUiBlock(parent, min, max, bgColor);
        Button btn = btnRect.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        Text txt = CreateUiLabel(btnRect, label, font, 20, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        SetRect(txt.rectTransform, Vector2.zero, Vector2.one);
    }

    private static void SetRect(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystemExists()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.22f, 0.95f, 1f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
