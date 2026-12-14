using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ThermalHUD2D : MonoBehaviour
{
    public static ThermalHUD2D Instance { get; private set; }

    [Header("Ajustes Visuales del HUD")]
    [SerializeField] private int hudSortingOrder = 55;
    [SerializeField] private bool showControlsHintOnStart = true;
    [SerializeField] private float sectorStartX = 0f;
    [SerializeField] private float sectorEndX = 291.5f;
    [SerializeField] private string sectorHeaderCode = "SECTOR 02";
    [SerializeField] private string defaultObjectiveLabel = "AVANZA HACIA EL NÚCLEO TÉRMICO";

    private PlayerStats2D playerStats;
    private ThermalIgnitionSkill2D ignitionSkill;
    private ThermalEnemyUnit2D activeBoss;

    private CanvasGroup mainHudGroup;
    private RectTransform healthFillRect;
    private RectTransform healthTrailRect;
    private Image healthFillImage;
    private Text healthValueText;

    private RectTransform energyFillRect;
    private Text energyStatusText;
    private Text coresAndScoreText;

    private Text timerText;
    private Text objectiveText;
    private RectTransform objectivePanelRect;

    private CanvasGroup comboGroup;
    private RectTransform comboRect;
    private Text comboCountText;
    private Text comboRankText;
    private RectTransform comboTimerFillRect;

    private CanvasGroup bossGroup;
    private Text bossNameText;
    private RectTransform bossFillRect;
    private RectTransform bossTrailRect;

    private CanvasGroup radarGroup;
    private RectTransform radarProgressFill;
    private Text radarSensorText;

    private GameObject controlsPanel;
    private Image vignetteImage;
    private Texture2D vignetteTexture;
    private bool isDestroyed;
    private bool isQuitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private float displayedHealthTrail = 1f;
    private float displayedBossTrail = 1f;
    private float vignetteAlpha;
    private Color vignetteTargetColor = Color.red;
    private int lastComboShown;
    private float comboPopScale = 1f;
    private float objectivePulse;
    private float nextCoreScanTime;
    private float cachedClosestCoreDist = float.MaxValue;
    private bool controlsVisible;

    private readonly Color thermalOrange = new Color(1f, 0.44f, 0.08f, 1f);
    private readonly Color electricCyan = new Color(0.22f, 0.92f, 1f, 1f);
    private readonly Color darkSteel = new Color(0.06f, 0.07f, 0.09f, 0.90f);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject.GetComponents<Component>().Length <= 2 ? (Object)gameObject : this);
            return;
        }
        isDestroyed = false;
        isQuitting = false;
        Instance = this;
        controlsVisible = showControlsHintOnStart;
        BuildHudHierarchy();
    }

    private void Start()
    {
        BindPlayerStats();
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        UnbindPlayerStats();
        if (vignetteTexture != null)
        {
            Destroy(vignetteTexture);
            vignetteTexture = null;
        }
        playerStats = null;
        ignitionSkill = null;
        activeBoss = null;
        mainHudGroup = null;
        controlsPanel = null;
        vignetteImage = null;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (isDestroyed || isQuitting) return;
        if (playerStats == null)
        {
            BindPlayerStats();
        }

        var kb = Keyboard.current;
        if (kb != null && kb.hKey.wasPressedThisFrame)
        {
            controlsVisible = !controlsVisible;
        }

        bool hideHud =
            playerStats == null ||
            PixelTitleScreen2D.IsTitleVisible ||
            TacticalPhotoMode2D.IsPhotoModeActive ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
            (playerStats != null && playerStats.IsMissionCompleted);

        float targetHudAlpha = hideHud ? 0f : 1f;
        if (mainHudGroup != null)
        {
            mainHudGroup.alpha = Mathf.MoveTowards(mainHudGroup.alpha, targetHudAlpha, Time.unscaledDeltaTime * 5f);
        }

        if (controlsPanel != null)
        {
            bool dialogueOpen = DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen;
            controlsPanel.SetActive(controlsVisible && !dialogueOpen && !hideHud);
        }

        UpdateVitalsAndTelemetry();
        UpdateComboWidget();
        UpdateBossWidget();
        UpdateSectorRadarWidget();
        UpdateVignette();
    }

    public void RegisterActiveBoss(ThermalEnemyUnit2D boss)
    {
        activeBoss = boss;
        displayedBossTrail = 1f;
        if (bossNameText != null && boss != null)
        {
            bossNameText.text = boss.DisplayName.ToUpper();
        }
    }

    public void ClearActiveBoss(ThermalEnemyUnit2D boss)
    {
        if (activeBoss == boss)
        {
            activeBoss = null;
        }
    }

    private void BindPlayerStats()
    {
        PlayerStats2D found = PlayerStats2D.Instance ?? FindFirstObjectByType<PlayerStats2D>();
        if (found == null || found == playerStats) return;

        UnbindPlayerStats();
        playerStats = found;
        ignitionSkill = playerStats.GetComponent<ThermalIgnitionSkill2D>();
        playerStats.OnDamaged += HandlePlayerDamaged;
        playerStats.OnThermalDodgeTriggered += HandleThermalDodge;
        playerStats.OnObjectiveUpdated += HandleObjectiveUpdated;

        PlayerHealth2D legacyHp = playerStats.GetComponent<PlayerHealth2D>();
        if (legacyHp != null)
        {
            legacyHp.enabled = false;
            GameObject oldHud = GameObject.Find("Vesper_CombatHUD");
            if (oldHud != null) oldHud.SetActive(false);
        }

        if (objectiveText != null)
        {
            objectiveText.text = playerStats.CurrentObjectiveText;
        }
    }

    private void UnbindPlayerStats()
    {
        if (playerStats == null) return;
        playerStats.OnDamaged -= HandlePlayerDamaged;
        playerStats.OnThermalDodgeTriggered -= HandleThermalDodge;
        playerStats.OnObjectiveUpdated -= HandleObjectiveUpdated;
    }

    private void HandlePlayerDamaged(float amount)
    {
        vignetteTargetColor = new Color(1f, 0.12f, 0.08f, 1f);
        vignetteAlpha = 0.72f;
    }

    private void HandleThermalDodge()
    {
        vignetteTargetColor = electricCyan;
        vignetteAlpha = 0.48f;
    }

    private void HandleObjectiveUpdated(string newObjective)
    {
        if (objectiveText != null)
        {
            objectiveText.text = newObjective;
        }
        objectivePulse = 1f;
    }

    private void UpdateVitalsAndTelemetry()
    {
        if (playerStats == null) return;

        float hpRatio = Mathf.Clamp01(playerStats.CurrentHealth / Mathf.Max(1f, playerStats.MaxHealth));
        displayedHealthTrail = Mathf.MoveTowards(displayedHealthTrail, hpRatio, Time.deltaTime * 0.65f);
        if (displayedHealthTrail < hpRatio) displayedHealthTrail = hpRatio;

        SetHorizontalBarFill(healthFillRect, hpRatio);
        SetHorizontalBarFill(healthTrailRect, displayedHealthTrail);

        if (healthFillImage != null)
        {
            healthFillImage.color = hpRatio < 0.3f
                ? Color.Lerp(new Color(1f, 0.16f, 0.12f, 1f), thermalOrange, Mathf.PingPong(Time.time * 4f, 1f))
                : thermalOrange;
        }

        if (healthValueText != null)
        {
            healthValueText.text = $"{Mathf.CeilToInt(playerStats.CurrentHealth)} / {Mathf.RoundToInt(playerStats.MaxHealth)} HP";
        }

        float energyRatio = Mathf.Clamp01(playerStats.CurrentThermalEnergy / Mathf.Max(1f, playerStats.MaxThermalEnergy));
        SetHorizontalBarFill(energyFillRect, energyRatio);

        if (energyStatusText != null)
        {
            if (ignitionSkill != null && ignitionSkill.IsFusionActive)
            {
                energyStatusText.text = $"🔥 MODO FUSIÓN ACTIVO ({Mathf.CeilToInt(ignitionSkill.FusionRemainingNormalized * 8f)}s)";
                energyStatusText.color = new Color(1f, 0.78f, 0.22f, 1f);
            }
            else if (ignitionSkill != null && ignitionSkill.CanActivate)
            {
                energyStatusText.text = "⚡ [Q] ONDA DE FUSIÓN LISTA  ▪  [CLIC DER] PULSO";
                energyStatusText.color = electricCyan;
            }
            else
            {
                bool pulseReady = playerStats.CurrentThermalEnergy >= 20f;
                energyStatusText.text = pulseReady ? "SOBRECARGA LISTA [CLIC DER / L] (60% -> [Q] FUSIÓN)" : "RECARGANDO CONDENSADOR...";
                energyStatusText.color = pulseReady ? electricCyan : new Color(0.62f, 0.66f, 0.72f, 1f);
            }
        }

        if (coresAndScoreText != null)
        {
            coresAndScoreText.text =
                $"NÚCLEOS: {playerStats.DataCoresCollected}/{playerStats.TotalDataCoresInSector}  ▪  CHATARRA: {playerStats.ScrapCollected}  ▪  PTS: {playerStats.Score:D6}";
        }

        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(playerStats.MissionElapsedTime / 60f);
            float seconds = playerStats.MissionElapsedTime % 60f;
            timerText.text = $"{sectorHeaderCode} // TIEMPO {minutes:00}:{seconds:00.0}";
        }

        if (objectivePulse > 0f && objectivePanelRect != null)
        {
            objectivePulse = Mathf.MoveTowards(objectivePulse, 0f, Time.deltaTime * 2.5f);
            float s = 1f + Mathf.Sin(objectivePulse * Mathf.PI) * 0.05f;
            objectivePanelRect.localScale = new Vector3(s, s, 1f);
        }
    }

    private void UpdateComboWidget()
    {
        if (comboGroup == null || playerStats == null) return;

        int combo = playerStats.CurrentCombo;
        bool show = combo >= 2;
        comboGroup.alpha = Mathf.MoveTowards(comboGroup.alpha, show ? 1f : 0f, Time.deltaTime * 8f);

        if (!show)
        {
            lastComboShown = combo;
            return;
        }

        if (combo != lastComboShown)
        {
            lastComboShown = combo;
            comboPopScale = 1.24f;
        }

        comboPopScale = Mathf.Lerp(comboPopScale, 1f, Time.deltaTime * 14f);
        if (comboRect != null)
        {
            comboRect.localScale = new Vector3(comboPopScale, comboPopScale, 1f);
        }

        if (comboCountText != null)
        {
            comboCountText.text = $"x{combo}";
        }

        if (comboRankText != null)
        {
            if (combo >= 12)
            {
                comboRankText.text = "¡FUSIÓN CRÍTICA!";
                comboRankText.color = electricCyan;
            }
            else if (combo >= 7)
            {
                comboRankText.text = "INCANDESCENTE";
                comboRankText.color = new Color(1f, 0.78f, 0.2f, 1f);
            }
            else
            {
                comboRankText.text = "IMPACTO TÉRMICO";
                comboRankText.color = thermalOrange;
            }
        }

        SetHorizontalBarFill(comboTimerFillRect, playerStats.ComboRemainingNormalized);
    }

    private void UpdateBossWidget()
    {
        if (bossGroup == null) return;

        bool bossAlive = activeBoss != null && activeBoss.gameObject.activeInHierarchy && activeBoss.CurrentHealth > 0f;
        bossGroup.alpha = Mathf.MoveTowards(bossGroup.alpha, bossAlive ? 1f : 0f, Time.deltaTime * 4f);

        if (!bossAlive) return;

        float ratio = Mathf.Clamp01(activeBoss.CurrentHealth / Mathf.Max(1f, activeBoss.MaxHealth));
        displayedBossTrail = Mathf.MoveTowards(displayedBossTrail, ratio, Time.deltaTime * 0.45f);
        if (displayedBossTrail < ratio) displayedBossTrail = ratio;

        SetHorizontalBarFill(bossFillRect, ratio);
        SetHorizontalBarFill(bossTrailRect, displayedBossTrail);
    }

    private void UpdateVignette()
    {
        if (vignetteImage == null) return;

        if (vignetteAlpha > 0.001f)
        {
            vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, 0f, Time.unscaledDeltaTime * 1.9f);
            vignetteImage.color = new Color(vignetteTargetColor.r, vignetteTargetColor.g, vignetteTargetColor.b, vignetteAlpha);
        }
        else if (vignetteImage.color.a > 0f)
        {
            vignetteImage.color = new Color(vignetteTargetColor.r, vignetteTargetColor.g, vignetteTargetColor.b, 0f);
        }
    }

    private static void SetHorizontalBarFill(RectTransform barRect, float normalized)
    {
        if (barRect == null) return;
        barRect.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
    }

    private void BuildHudHierarchy()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject canvasObj = new GameObject("ThermalTacticalHUD_Canvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = hudSortingOrder;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject vigObj = new GameObject("DamageVignette");
        vigObj.transform.SetParent(canvasObj.transform, false);
        RectTransform vigRect = vigObj.AddComponent<RectTransform>();
        StretchFull(vigRect);
        vignetteImage = vigObj.AddComponent<Image>();
        vignetteImage.sprite = BuildVignetteSprite(out vignetteTexture);
        vignetteImage.color = new Color(1f, 0f, 0f, 0f);
        vignetteImage.raycastTarget = false;

        GameObject hudRoot = new GameObject("HUDRoot");
        hudRoot.transform.SetParent(canvasObj.transform, false);
        StretchFull(hudRoot.AddComponent<RectTransform>());
        mainHudGroup = hudRoot.AddComponent<CanvasGroup>();
        mainHudGroup.interactable = false;
        mainHudGroup.blocksRaycasts = false;

        BuildVitalsPanel(hudRoot.transform, font);
        BuildObjectivePanel(hudRoot.transform, font);
        BuildComboPanel(hudRoot.transform, font);
        BuildSectorRadarPanel(hudRoot.transform, font);
        BuildBossPanel(hudRoot.transform, font);
        BuildControlsBar(hudRoot.transform, font);
    }

    private void BuildVitalsPanel(Transform parent, Font font)
    {
        RectTransform card = CreatePanel(parent, "VesperVitalsPanel", new Vector2(0.022f, 0.815f), new Vector2(0.315f, 0.972f), darkSteel);
        CreateAccentBar(card, new Vector2(0f, 0f), new Vector2(0.015f, 1f), thermalOrange);

        Text header = CreateText(card, "VESPER // UNIDAD TR-07", font, 17, FontStyle.Bold, TextAnchor.MiddleLeft, thermalOrange);
        SetAnchors(header.rectTransform, new Vector2(0.045f, 0.77f), new Vector2(0.58f, 0.95f));

        healthValueText = CreateText(card, "100 / 100 HP", font, 17, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
        SetAnchors(healthValueText.rectTransform, new Vector2(0.58f, 0.77f), new Vector2(0.96f, 0.95f));

        RectTransform hpBg = CreatePanel(card, "HPBarBg", new Vector2(0.045f, 0.54f), new Vector2(0.96f, 0.73f), new Color(0.16f, 0.18f, 0.22f, 1f));
        healthTrailRect = CreatePanel(hpBg, "HPTrail", Vector2.zero, Vector2.one, new Color(1f, 0.85f, 0.65f, 0.75f));
        healthFillRect = CreatePanel(hpBg, "HPFill", Vector2.zero, Vector2.one, thermalOrange);
        healthFillImage = healthFillRect.GetComponent<Image>();

        RectTransform enBg = CreatePanel(card, "EnergyBarBg", new Vector2(0.045f, 0.37f), new Vector2(0.96f, 0.48f), new Color(0.14f, 0.17f, 0.22f, 1f));
        energyFillRect = CreatePanel(enBg, "EnergyFill", Vector2.zero, new Vector2(0.5f, 1f), electricCyan);

        energyStatusText = CreateText(card, "SOBRECARGA LISTA [CLIC DER / L]", font, 13, FontStyle.Bold, TextAnchor.MiddleLeft, electricCyan);
        SetAnchors(energyStatusText.rectTransform, new Vector2(0.045f, 0.20f), new Vector2(0.96f, 0.35f));

        coresAndScoreText = CreateText(card, "NÚCLEOS DE DATOS: 0/3   ▪   PUNTOS: 000000", font, 14, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.84f, 0.87f, 0.92f, 1f));
        SetAnchors(coresAndScoreText.rectTransform, new Vector2(0.045f, 0.03f), new Vector2(0.96f, 0.20f));
    }

    private void BuildObjectivePanel(Transform parent, Font font)
    {
        objectivePanelRect = CreatePanel(parent, "ObjectivePanel", new Vector2(0.675f, 0.855f), new Vector2(0.978f, 0.972f), darkSteel);
        CreateAccentBar(objectivePanelRect, new Vector2(0.985f, 0f), new Vector2(1f, 1f), thermalOrange);

        timerText = CreateText(objectivePanelRect, $"{sectorHeaderCode} // TIEMPO 00:00.0", font, 15, FontStyle.Bold, TextAnchor.MiddleRight, thermalOrange);
        SetAnchors(timerText.rectTransform, new Vector2(0.04f, 0.62f), new Vector2(0.95f, 0.92f));

        objectiveText = CreateText(objectivePanelRect, defaultObjectiveLabel, font, 16, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.93f, 0.95f, 0.98f, 1f));
        SetAnchors(objectiveText.rectTransform, new Vector2(0.04f, 0.10f), new Vector2(0.95f, 0.60f));
    }

    private void BuildComboPanel(Transform parent, Font font)
    {
        comboRect = CreatePanel(parent, "ComboPanel", new Vector2(0.81f, 0.58f), new Vector2(0.978f, 0.71f), darkSteel);
        comboGroup = comboRect.gameObject.AddComponent<CanvasGroup>();
        comboGroup.alpha = 0f;

        CreateAccentBar(comboRect, new Vector2(0f, 0.95f), new Vector2(1f, 1f), thermalOrange);

        comboCountText = CreateText(comboRect, "x2", font, 42, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
        SetAnchors(comboCountText.rectTransform, new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.90f));

        comboRankText = CreateText(comboRect, "IMPACTO TÉRMICO", font, 15, FontStyle.Bold, TextAnchor.MiddleRight, thermalOrange);
        SetAnchors(comboRankText.rectTransform, new Vector2(0.06f, 0.15f), new Vector2(0.94f, 0.38f));

        RectTransform timerBg = CreatePanel(comboRect, "ComboTimerBg", new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.11f), new Color(0.18f, 0.2f, 0.24f, 1f));
        comboTimerFillRect = CreatePanel(timerBg, "ComboTimerFill", Vector2.zero, Vector2.one, electricCyan);
    }

    private void UpdateSectorRadarWidget()
    {
        if (radarGroup == null || playerStats == null) return;

        bool bossShowing = activeBoss != null && activeBoss.gameObject.activeInHierarchy && activeBoss.CurrentHealth > 0f;
        radarGroup.alpha = Mathf.MoveTowards(radarGroup.alpha, bossShowing ? 0f : 1f, Time.deltaTime * 5f);
        if (bossShowing) return;

        float progress = Mathf.InverseLerp(sectorStartX, sectorEndX, playerStats.transform.position.x);
        SetHorizontalBarFill(radarProgressFill, progress);

        if (radarSensorText == null) return;

        if (Time.time >= nextCoreScanTime)
        {
            nextCoreScanTime = Time.time + 0.25f;
            cachedClosestCoreDist = float.MaxValue;
            ThermalPickup2D[] pickups = FindObjectsByType<ThermalPickup2D>(FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                ThermalPickup2D p = pickups[i];
                if (p != null && p.IsDataCore)
                {
                    float d = Vector2.Distance(playerStats.transform.position, p.transform.position);
                    if (d < cachedClosestCoreDist) cachedClosestCoreDist = d;
                }
            }
        }

        if (cachedClosestCoreDist <= 30f)
        {
            radarSensorText.text = $"📡 SEÑAL DE NÚCLEO DE DATOS A {Mathf.RoundToInt(cachedClosestCoreDist)}m";
            radarSensorText.color = electricCyan;
        }
        else
        {
            radarSensorText.text = $"AVANCE DE SECTOR: {Mathf.RoundToInt(progress * 100f)}%   ▪   [P / TAB] PAUSA TÁCTICA";
            radarSensorText.color = new Color(0.75f, 0.80f, 0.88f, 1f);
        }
    }

    private void BuildSectorRadarPanel(Transform parent, Font font)
    {
        RectTransform radarRect = CreatePanel(parent, "SectorRadarPanel", new Vector2(0.365f, 0.905f), new Vector2(0.635f, 0.972f), darkSteel);
        radarGroup = radarRect.gameObject.AddComponent<CanvasGroup>();
        CreateAccentBar(radarRect, new Vector2(0f, 0.94f), new Vector2(1f, 1f), thermalOrange);

        radarSensorText = CreateText(radarRect, "AVANCE DE SECTOR: 0%   ▪   [P] PAUSA TÁCTICA", font, 14, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.78f, 0.82f, 0.90f, 1f));
        SetAnchors(radarSensorText.rectTransform, new Vector2(0.04f, 0.42f), new Vector2(0.96f, 0.90f));

        RectTransform barBg = CreatePanel(radarRect, "ProgressTrackBg", new Vector2(0.05f, 0.16f), new Vector2(0.95f, 0.34f), new Color(0.16f, 0.18f, 0.23f, 1f));
        radarProgressFill = CreatePanel(barBg, "ProgressTrackFill", Vector2.zero, new Vector2(0.02f, 1f), thermalOrange);
    }

    private void BuildBossPanel(Transform parent, Font font)
    {
        RectTransform bossRect = CreatePanel(parent, "BossHealthPanel", new Vector2(0.34f, 0.885f), new Vector2(0.66f, 0.972f), darkSteel);
        bossGroup = bossRect.gameObject.AddComponent<CanvasGroup>();
        bossGroup.alpha = 0f;

        CreateAccentBar(bossRect, new Vector2(0f, 0.95f), new Vector2(1f, 1f), new Color(1f, 0.18f, 0.14f, 1f));

        bossNameText = CreateText(bossRect, "CENTINELA DEL NÚCLEO CIBER-SEC", font, 17, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(1f, 0.32f, 0.24f, 1f));
        SetAnchors(bossNameText.rectTransform, new Vector2(0.04f, 0.50f), new Vector2(0.96f, 0.90f));

        RectTransform barBg = CreatePanel(bossRect, "BossBarBg", new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.44f), new Color(0.16f, 0.16f, 0.2f, 1f));
        bossTrailRect = CreatePanel(barBg, "BossTrail", Vector2.zero, Vector2.one, new Color(1f, 0.82f, 0.55f, 0.8f));
        bossFillRect = CreatePanel(barBg, "BossFill", Vector2.zero, Vector2.one, new Color(1f, 0.20f, 0.16f, 1f));
    }

    private void BuildControlsBar(Transform parent, Font font)
    {
        RectTransform bar = CreatePanel(parent, "ControlsHintBar", new Vector2(0.022f, 0.018f), new Vector2(0.74f, 0.056f), new Color(0.05f, 0.06f, 0.08f, 0.78f));
        controlsPanel = bar.gameObject;

        Text hint = CreateText(
            bar,
            "[A/D] Mover  [Espacio] Salto  [Shift] Dash/Evasión  [Clic Izq] Hoja+Parry  [Q] Fusión  [S+Atq] Meteoro  [F2] Pixel/CRT  [P] Pausa  [H] Ocultar",
            font,
            14,
            FontStyle.Bold,
            TextAnchor.MiddleLeft,
            new Color(0.82f, 0.85f, 0.90f, 0.95f));
        SetAnchors(hint.rectTransform, new Vector2(0.015f, 0f), new Vector2(0.99f, 1f));
    }

    private static RectTransform CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        SetAnchors(rect, anchorMin, anchorMax);
        Image img = obj.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rect;
    }

    private static void CreateAccentBar(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        CreatePanel(parent, "Accent", anchorMin, anchorMax, color);
    }

    private static Text CreateText(Transform parent, string content, Font font, int size, FontStyle style, TextAnchor align, Color color)
    {
        GameObject obj = new GameObject("Text");
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();
        Text txt = obj.AddComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.alignment = align;
        txt.color = color;
        txt.raycastTarget = false;
        return txt;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void StretchFull(RectTransform rect)
    {
        SetAnchors(rect, Vector2.zero, Vector2.one);
    }

    private static Sprite BuildVignetteSprite(out Texture2D tex)
    {
        const int size = 64;
        tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float edge = Mathf.Clamp01((dist - 0.58f) / 0.65f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
    }
}
