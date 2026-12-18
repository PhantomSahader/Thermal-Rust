using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SectorTransitionConnector2D : MonoBehaviour
{
    public const string DefaultSourceSceneName = "02_LasCalderas";
    public const string DefaultTargetSceneName = "03_Virtropolis_SectorAbierto";
    public const string DefaultTargetScenePath = "Assets/Scenes/03_Virtropolis_SectorAbierto.unity";

    [Header("Transición Jugable entre Sectores")]
    [SerializeField] private string sourceSceneName = DefaultSourceSceneName;
    [SerializeField] private string targetSceneName = DefaultTargetSceneName;
    [SerializeField] private string nextSectorButtonText = "Siguiente Sector: Virtropolis";
    [SerializeField] private string shortcutHintText = "[ENTER / ESPACIO] Avanzar a Virtropolis";
    [SerializeField] private bool allowKeyboardAndGamepadShortcut = true;
    [Range(0.15f, 1.5f)]
    [SerializeField] private float fadeToBlackDuration = 0.42f;

    private static bool sceneHookRegistered;
    private static bool pendingArrivalFadeIn;

    private GameObject trackedOverlayCanvas;
    private GameObject injectedNextButtonObj;
    private bool panelEnhanced;
    private bool isTransitioning;
    private float nextOverlayPollTime;
    private float panelReadyUnscaledTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        SceneManager.sceneLoaded -= OnSceneLoadedStatic;
        sceneHookRegistered = false;
        pendingArrivalFadeIn = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        if (sceneHookRegistered) return;
        SceneManager.sceneLoaded -= OnSceneLoadedStatic;
        SceneManager.sceneLoaded += OnSceneLoadedStatic;
        sceneHookRegistered = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapInitialScene()
    {
        RegisterSceneHook();
        HandleSceneReady(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoadedStatic(Scene scene, LoadSceneMode mode)
    {
        HandleSceneReady(scene);
    }

    private static void HandleSceneReady(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        EnsureSingleActiveAudioListener();

        if (string.Equals(scene.name, DefaultTargetSceneName, StringComparison.Ordinal))
        {
            CharacterVoiceSystem2D.EnsureInstance();
        }

        if (pendingArrivalFadeIn)
        {
            pendingArrivalFadeIn = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;

            CutsceneDirector2D director = CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>();
            if (director != null && !director.IsPlayingCutscene)
            {
                director.SetFadeAlpha(1f);
                director.FadeFromBlack(0.48f);
            }
        }

        // Solo auto-conectamos la transición en 02_LasCalderas; en 03_Virtropolis_SectorAbierto el cierre termina la demo.
        if (!string.Equals(scene.name, DefaultSourceSceneName, StringComparison.Ordinal))
        {
            return;
        }

        if (FindFirstObjectByType<SectorTransitionConnector2D>() != null)
        {
            return;
        }

        ExtractionTerminal2D extractionTerminal = FindFirstObjectByType<ExtractionTerminal2D>();
        if (extractionTerminal != null)
        {
            extractionTerminal.gameObject.AddComponent<SectorTransitionConnector2D>();
            return;
        }

        AdvancedExtractionTerminal2D advancedTerminal = FindFirstObjectByType<AdvancedExtractionTerminal2D>();
        if (advancedTerminal != null)
        {
            advancedTerminal.gameObject.AddComponent<SectorTransitionConnector2D>();
            return;
        }

        GameObject host = new GameObject("SectorTransitionConnector_02To03");
        if (host.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(host, scene);
        }
        host.AddComponent<SectorTransitionConnector2D>();
    }

    private static void EnsureSingleActiveAudioListener()
    {
        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        if (listeners == null || listeners.Length <= 1) return;

        AudioListener preferred = null;
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            preferred = mainCam.GetComponent<AudioListener>();
        }

        for (int i = 0; i < listeners.Length; i++)
        {
            AudioListener listener = listeners[i];
            if (listener == null || !listener.enabled || !listener.gameObject.activeInHierarchy) continue;

            if (preferred == null)
            {
                preferred = listener;
                continue;
            }

            if (listener != preferred)
            {
                listener.enabled = false;
            }
        }
    }

    private void Awake()
    {
        Scene activeScene = gameObject.scene.IsValid() ? gameObject.scene : SceneManager.GetActiveScene();

        // Protección explícita: jamás permitir que 03_Virtropolis_SectorAbierto se recargue a sí misma.
        if (string.Equals(activeScene.name, targetSceneName, StringComparison.Ordinal))
        {
            enabled = false;
            return;
        }

        if (!string.IsNullOrEmpty(sourceSceneName) &&
            !string.Equals(activeScene.name, sourceSceneName, StringComparison.Ordinal))
        {
            enabled = false;
        }
    }

    private void Update()
    {
        if (!panelEnhanced || isTransitioning) return;
        if (trackedOverlayCanvas == null || !trackedOverlayCanvas.activeInHierarchy) return;
        if (!allowKeyboardAndGamepadShortcut) return;

        // Breve margen anti-rebote para que un salto al tocar la terminal no salte el panel sin verlo.
        if (Time.unscaledTime - panelReadyUnscaledTime < 0.18f) return;

        if (EventSystem.current != null)
        {
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && injectedNextButtonObj != null && selected != injectedNextButtonObj)
            {
                // Si el usuario seleccionó explícitamente Reiniciar o Salir con teclado/mando, respetamos ese botón.
                return;
            }
        }

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool advancePressed =
            (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
            (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));

        if (advancePressed)
        {
            TriggerTransitionToNextSector();
        }
    }

    private void LateUpdate()
    {
        if (panelEnhanced || isTransitioning) return;

        bool pollEveryFrame =
            (PlayerStats2D.Instance != null && PlayerStats2D.Instance.IsMissionCompleted) ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsOutroPlaying);

        if (!pollEveryFrame && Time.unscaledTime < nextOverlayPollTime)
        {
            return;
        }

        nextOverlayPollTime = Time.unscaledTime + 0.10f;
        TryEnhanceActiveExtractionOverlay();
    }

    private void TryEnhanceActiveExtractionOverlay()
    {
        GameObject demoCompleteCanvas = GameObject.Find("DemoCompleteCanvas");
        if (demoCompleteCanvas != null && demoCompleteCanvas.activeInHierarchy)
        {
            EnhanceExtractionTerminalOverlay(demoCompleteCanvas);
            return;
        }

        AdvancedExtractionTerminal2D adv = FindFirstObjectByType<AdvancedExtractionTerminal2D>();
        if (adv != null)
        {
            Transform advCanvas = adv.transform.Find("ExtractionFinalPanel_Canvas");
            if (advCanvas != null && advCanvas.gameObject.activeInHierarchy)
            {
                EnhanceAdvancedTerminalOverlay(advCanvas.gameObject);
            }
        }
    }

    private void EnhanceExtractionTerminalOverlay(GameObject demoCanvasObj)
    {
        Transform centerPanel = demoCanvasObj.transform.Find("Backdrop/CenterPanel");
        if (centerPanel == null) return;
        if (centerPanel.Find("Btn_SiguienteSector_Virtropolis") != null)
        {
            panelEnhanced = true;
            trackedOverlayCanvas = demoCanvasObj;
            return;
        }

        EnsureEventSystemReady();

        RectTransform panelRect = centerPanel.GetComponent<RectTransform>();
        if (panelRect != null)
        {
            panelRect.sizeDelta = new Vector2(960f, 540f);
        }

        int labelIndex = 0;
        for (int i = 0; i < centerPanel.childCount; i++)
        {
            Transform child = centerPanel.GetChild(i);
            RectTransform childRect = child.GetComponent<RectTransform>();
            if (childRect == null) continue;

            Button existingBtn = child.GetComponent<Button>();
            if (existingBtn != null)
            {
                if (child.name.IndexOf("REINICIAR", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    childRect.anchoredPosition = new Vector2(-170f, -125f);
                }
                else if (child.name.IndexOf("SALIR", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    childRect.anchoredPosition = new Vector2(170f, -125f);
                }
                continue;
            }

            Text txt = child.GetComponent<Text>();
            if (txt != null)
            {
                if (labelIndex == 0 || txt.fontSize >= 32)
                {
                    childRect.anchoredPosition = new Vector2(0f, 165f);
                }
                else
                {
                    childRect.anchoredPosition = new Vector2(0f, 102f);
                }
                labelIndex++;
            }
        }

        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        injectedNextButtonObj = CreateNextSectorButton(
            centerPanel,
            uiFont,
            nextSectorButtonText,
            anchoredPos: new Vector2(0f, 8f),
            size: new Vector2(620f, 74f),
            useAnchors: false,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f));

        if (!string.IsNullOrWhiteSpace(shortcutHintText))
        {
            GameObject hintObj = new GameObject("NextSectorShortcutHint");
            hintObj.transform.SetParent(centerPanel, false);
            Text hintTxt = hintObj.AddComponent<Text>();
            hintTxt.font = uiFont;
            hintTxt.text = shortcutHintText;
            hintTxt.fontSize = 17;
            hintTxt.fontStyle = FontStyle.Bold;
            hintTxt.alignment = TextAnchor.MiddleCenter;
            hintTxt.color = new Color(0.68f, 0.94f, 1f, 0.92f);
            hintTxt.raycastTarget = false;

            RectTransform hintRect = hintTxt.rectTransform;
            hintRect.anchoredPosition = new Vector2(0f, -48f);
            hintRect.sizeDelta = new Vector2(620f, 28f);
        }

        MarkPanelEnhanced(demoCanvasObj);
    }

    private void EnhanceAdvancedTerminalOverlay(GameObject advCanvasObj)
    {
        Transform card = advCanvasObj.transform.Find("MissionCompleteCard");
        if (card == null) return;
        if (card.Find("Btn_SiguienteSector_Virtropolis") != null)
        {
            panelEnhanced = true;
            trackedOverlayCanvas = advCanvasObj;
            return;
        }

        EnsureEventSystemReady();
        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        injectedNextButtonObj = CreateNextSectorButton(
            card,
            uiFont,
            nextSectorButtonText,
            anchoredPos: Vector2.zero,
            size: Vector2.zero,
            useAnchors: true,
            anchorMin: new Vector2(0.05f, 0.17f),
            anchorMax: new Vector2(0.94f, 0.255f));

        MarkPanelEnhanced(advCanvasObj);
    }

    private GameObject CreateNextSectorButton(
        Transform parent,
        Font font,
        string label,
        Vector2 anchoredPos,
        Vector2 size,
        bool useAnchors,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        Color cyanPrimary = new Color(0.08f, 0.66f, 0.82f, 1f);
        Color cyanAccent = new Color(0.32f, 0.96f, 1f, 1f);

        GameObject btnObj = new GameObject("Btn_SiguienteSector_Virtropolis");
        btnObj.transform.SetParent(parent, false);

        Image bgImg = btnObj.AddComponent<Image>();
        bgImg.color = cyanPrimary;

        RectTransform btnRect = bgImg.rectTransform;
        if (useAnchors)
        {
            btnRect.anchorMin = anchorMin;
            btnRect.anchorMax = anchorMax;
            btnRect.offsetMin = Vector2.zero;
            btnRect.offsetMax = Vector2.zero;
        }
        else
        {
            btnRect.anchoredPosition = anchoredPos;
            btnRect.sizeDelta = size;
        }

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.88f, 1f, 1f, 1f);
        cb.pressedColor = new Color(0.72f, 0.88f, 0.95f, 1f);
        cb.selectedColor = new Color(0.92f, 1f, 1f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(TriggerTransitionToNextSector);

        GameObject accentObj = new GameObject("TopAccentLine");
        accentObj.transform.SetParent(btnObj.transform, false);
        Image accentImg = accentObj.AddComponent<Image>();
        accentImg.color = cyanAccent;
        accentImg.raycastTarget = false;
        RectTransform accentRect = accentImg.rectTransform;
        accentRect.anchorMin = new Vector2(0f, 0.93f);
        accentRect.anchorMax = Vector2.one;
        accentRect.offsetMin = Vector2.zero;
        accentRect.offsetMax = Vector2.zero;

        GameObject txtObj = new GameObject("Label");
        txtObj.transform.SetParent(btnObj.transform, false);
        Text txt = txtObj.AddComponent<Text>();
        txt.font = font;
        txt.text = label;
        txt.fontSize = 25;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = Color.white;
        txt.raycastTarget = false;

        RectTransform txtRect = txt.rectTransform;
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(12f, 0f);
        txtRect.offsetMax = new Vector2(-12f, 0f);

        return btnObj;
    }

    private void MarkPanelEnhanced(GameObject overlayRoot)
    {
        panelEnhanced = true;
        trackedOverlayCanvas = overlayRoot;
        panelReadyUnscaledTime = Time.unscaledTime;

        if (EventSystem.current != null && injectedNextButtonObj != null)
        {
            EventSystem.current.SetSelectedGameObject(injectedNextButtonObj);
        }
    }

    public void TriggerTransitionToNextSector()
    {
        if (isTransitioning) return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (string.Equals(activeScene.name, targetSceneName, StringComparison.Ordinal))
        {
            return;
        }

        if (!TryResolveTargetSceneLoad(out string sceneToLoad, out int buildIndexToLoad))
        {
            Debug.LogWarning($"[ThermalRust] No se encontró la escena '{targetSceneName}' en Build Settings para realizar la transición.");
            return;
        }

        isTransitioning = true;
        StartCoroutine(TransitionToNextSectorRoutine(sceneToLoad, buildIndexToLoad));
    }

    private bool TryResolveTargetSceneLoad(out string sceneToLoad, out int buildIndexToLoad)
    {
        sceneToLoad = null;
        buildIndexToLoad = -1;

        if (!string.IsNullOrWhiteSpace(targetSceneName) && Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            sceneToLoad = targetSceneName;
            return true;
        }

        int idxByPath = SceneUtility.GetBuildIndexByScenePath(DefaultTargetScenePath);
        if (idxByPath >= 0)
        {
            buildIndexToLoad = idxByPath;
            return true;
        }

        return false;
    }

    private IEnumerator TransitionToNextSectorRoutine(string sceneToLoad, int buildIndexToLoad)
    {
        if (ThermalAudioSFX2D.Instance != null)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.92f, 0.02f);
        }

        // Canvas local a la escena actual (sin DontDestroyOnLoad) para un fade negro limpio y sin residuos.
        GameObject fadeCanvasObj = new GameObject("SectorTransitionFade_Canvas");
        Canvas fadeCanvas = fadeCanvasObj.AddComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = 500;

        CanvasScaler scaler = fadeCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        fadeCanvasObj.AddComponent<GraphicRaycaster>();

        GameObject fadeImgObj = new GameObject("BlackFade");
        fadeImgObj.transform.SetParent(fadeCanvasObj.transform, false);
        Image fadeImage = fadeImgObj.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = true;

        RectTransform fadeRect = fadeImage.rectTransform;
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.offsetMin = Vector2.zero;
        fadeRect.offsetMax = Vector2.zero;

        float duration = Mathf.Max(0.15f, fadeToBlackDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            if (fadeImage != null)
            {
                fadeImage.color = new Color(0f, 0f, 0f, alpha);
            }
            yield return null;
        }

        if (fadeImage != null)
        {
            fadeImage.color = Color.black;
        }

        // Garantizar que la siguiente escena jamás arranque con el tiempo pausado o ralentizado.
        Time.timeScale = 1f;
        AudioListener.pause = false;
        pendingArrivalFadeIn = true;

        // Liberar limpiamente el Volume URP de la escena 02 antes de descargarla.
        ThermalPostProcess2D.NotifySceneTransitionStarting();

        if (!string.IsNullOrEmpty(sceneToLoad))
        {
            SceneManager.LoadScene(sceneToLoad, LoadSceneMode.Single);
        }
        else
        {
            SceneManager.LoadScene(buildIndexToLoad, LoadSceneMode.Single);
        }
    }

    private static void EnsureEventSystemReady()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }
}
