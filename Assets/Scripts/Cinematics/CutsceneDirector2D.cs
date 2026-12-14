using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

[Serializable]
public class SpotLightIntroEntry
{
    public Light2D light;
    [Tooltip("Si es >= 0, sobrescribe la intensidad inicial capturada de la luz.")]
    public float targetIntensityOverride = -1f;
    [Tooltip("Retraso adicional antes de encender esta luz.")]
    public float extraDelayBeforeIgnite = 0f;
    [Tooltip("Duración del encendido suave de esta luz (si es <= 0 usa el valor global).")]
    public float fadeDurationOverride = -1f;
}

[Serializable]
public class CutsceneSequenceConfig
{
    [Header("Control y Encuadre")]
    public bool useLetterbox = true;
    public bool lockPlayerControl = true;

    [Header("Movimiento de Cámara")]
    [Tooltip("Objetivo hacia el cual mover la cámara. Si está vacío, mantiene la cámara actual.")]
    public Transform cameraTarget;
    public Vector3 cameraOffset = Vector3.zero;
    [Min(0f)] public float cameraMoveDuration = 0.8f;
    [Min(0f)] public float holdOnTargetDuration = 0.5f;
    [Tooltip("Tamaño ortográfico objetivo durante la toma (<= 0 mantiene el zoom actual).")]
    public float targetOrthoSize = -1f;
    public bool returnCameraToPlayer = true;
    [Min(0f)] public float cameraReturnDuration = 0.7f;

    [Header("Banner de Sector (Opcional)")]
    public bool showBanner = false;
    public string sectorCode = "TR-NAV // ALERTA DE SECTOR";
    public string sectorTitle = "ANOMALÍA DETECTADA";
    public string sectorSubtitle = "";
    [Min(0.1f)] public float bannerHoldDuration = 2.0f;

    [Header("Diálogo (DialogueManagerZZZ)")]
    public bool playDialogue = false;
    public string speakerName = "VESPER";
    public Sprite speakerPortrait;
    [TextArea(2, 4)]
    public string[] dialogueLines;
    public bool waitForDialogueToClose = true;
    [Tooltip("Mantiene las barras letterbox, el bloqueo del jugador y el control de cámara para enlazar inmediatamente otro LevelEventTrigger2D sin parpadeos.")]
    public bool seamlessKeepStateForNextSequence = false;
}

public class CutsceneDirector2D : MonoBehaviour
{
    public static CutsceneDirector2D Instance { get; private set; }

    [Header("Referencias de Escena (Auto-detectadas si están vacías)")]
    [SerializeField] private PlayerMovement2D playerMovement;
    [SerializeField] private PlayerCombat2D playerCombat;
    [SerializeField] private CameraFollow2D cameraFollow;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private DialogueManagerZZZ dialogueManager;

    [Header("Letterbox Cinematográfico")]
    [SerializeField] private bool buildProceduralUI = true;
    [Range(0.02f, 0.25f)]
    [SerializeField] private float letterboxBarHeightRatio = 0.115f;
    [Min(0.05f)]
    [SerializeField] private float letterboxTransitionDuration = 0.45f;
    [SerializeField] private Color letterboxColor = Color.black;
    [SerializeField] private bool showLetterboxAccentLine = true;
    [SerializeField] private Color accentLineColor = new Color(1f, 0.44f, 0.08f, 0.6f);
    [SerializeField] private int cutsceneCanvasSortingOrder = 90;
    [SerializeField] private int overlayCanvasSortingOrder = 110;

    [Header("UI Personalizada Opcional (Dejar vacío para UI automática)")]
    [SerializeField] private RectTransform customTopLetterboxBar;
    [SerializeField] private RectTransform customBottomLetterboxBar;
    [SerializeField] private CanvasGroup customBannerCanvasGroup;
    [SerializeField] private Text customBannerCodeText;
    [SerializeField] private Text customBannerTitleText;
    [SerializeField] private Text customBannerSubtitleText;
    [SerializeField] private Image customFadeOverlay;

    [Header("Intro al Iniciar el Nivel")]
    [SerializeField] private bool playIntroOnStart = true;
    [Min(0f)]
    [SerializeField] private float introStartDelay = 0.15f;
    [SerializeField] private bool fadeInOnIntroStart = true;
    [Min(0.05f)]
    [SerializeField] private float introFadeInDuration = 0.7f;

    [Header("Banner Animado del Sector")]
    [SerializeField] private bool showIntroBanner = true;
    [SerializeField] private string introSectorCode = "SECTOR 02 // LAS CALDERAS";
    [SerializeField] private string introSectorTitle = "LAS CALDERAS TÉRMICAS";
    [SerializeField] private string introSectorSubtitle = "PRESIÓN INESTABLE — PRESENCIA DE CIBER-SEC DETECTADA";
    [Min(0.05f)]
    [SerializeField] private float bannerFadeInDuration = 0.45f;
    [Min(0.1f)]
    [SerializeField] private float bannerHoldDuration = 2.4f;
    [Min(0.05f)]
    [SerializeField] private float bannerFadeOutDuration = 0.45f;

    [Header("Encendido Progresivo de Spot Light 2D")]
    [SerializeField] private bool initializeIntroLightsOff = true;
    [SerializeField] private bool autoFindSceneSpotLightsIfEmpty = true;
    [SerializeField] private Light2D[] introSpotLights;
    [SerializeField] private SpotLightIntroEntry[] detailedIntroLights;
    [Min(0f)]
    [SerializeField] private float delayBeforeFirstLight = 0.2f;
    [Min(0f)]
    [SerializeField] private float delayBetweenIntroLights = 0.35f;
    [Min(0.05f)]
    [SerializeField] private float introLightFadeDuration = 0.45f;
    [Min(0.05f)]
    [SerializeField] private float fallbackLightIntensity = 1.5f;
    [SerializeField] private bool enableLightIgnitionFlicker = true;

    [Header("Toma Inicial Opcional Tras la Intro")]
    [SerializeField] private bool playIntroCameraAndDialogue = false;
    [SerializeField] private CutsceneSequenceConfig introFollowUpSequence = new CutsceneSequenceConfig();

    [Header("Cámara de Cinemática")]
    [SerializeField] private Vector3 defaultPlayerCameraOffset = new Vector3(0f, 2.2f, 0f);
    [Min(0.05f)]
    [SerializeField] private float defaultCameraMoveDuration = 0.8f;
    [Min(0.05f)]
    [SerializeField] private float defaultCameraReturnDuration = 0.7f;
    [SerializeField] private bool clampCameraY = false;
    [SerializeField] private float cameraMinY = 1.5f;
    [SerializeField] private float cameraMaxY = 25f;

    [Header("Outro Cinematográfico (Sobrecarga + Fundido a Negro)")]
    [SerializeField] private Transform outroCameraTarget;
    [SerializeField] private Vector3 outroCameraOffset = Vector3.zero;
    [Min(0f)]
    [SerializeField] private float outroCameraMoveDuration = 0.8f;
    [Tooltip("Tamaño ortográfico objetivo en el Outro (<= 0 mantiene el actual).")]
    [SerializeField] private float outroTargetOrthoSize = -1f;
    [SerializeField] private Light2D[] outroOverloadLights;
    [SerializeField] private bool autoIncludeGlobalLightInOverload = true;
    [Min(0.1f)]
    [SerializeField] private float overloadDuration = 1.35f;
    [Min(1f)]
    [SerializeField] private float overloadIntensityMultiplier = 3.5f;
    [Min(0.1f)]
    [SerializeField] private float overloadMinPeakIntensity = 3.0f;
    [SerializeField] private Color overloadTargetColor = new Color(1f, 0.74f, 0.36f, 1f);
    [Range(0f, 1f)]
    [SerializeField] private float overloadFlickerAmount = 0.25f;
    [SerializeField] private float overloadFlickerSpeed = 28f;
    [SerializeField] private Color overloadScreenFlashColor = new Color(1f, 0.82f, 0.52f, 1f);
    [Range(0f, 1f)]
    [SerializeField] private float overloadScreenFlashMaxAlpha = 0.35f;
    [Min(0.1f)]
    [SerializeField] private float outroFadeToBlackDuration = 1.15f;
    [Min(0f)]
    [SerializeField] private float outroPostFadeDelay = 0.25f;
    [SerializeField] private bool keepLetterboxAfterOutro = true;

    [Header("Eventos de Cinemática")]
    [SerializeField] private UnityEvent onIntroStarted;
    [SerializeField] private UnityEvent onIntroCompleted;
    [SerializeField] private UnityEvent onOutroStarted;
    [SerializeField] private UnityEvent onOutroCompleted;

    private readonly Dictionary<Light2D, float> capturedIntroIntensities = new Dictionary<Light2D, float>();

    private Rigidbody2D playerRb;
    private RectTransform topLetterboxBar;
    private RectTransform bottomLetterboxBar;
    private CanvasGroup bannerCanvasGroup;
    private RectTransform bannerPanelRect;
    private RectTransform bannerAccentFill;
    private Text bannerCodeText;
    private Text bannerTitleText;
    private Text bannerSubtitleText;
    private Image overloadFlashOverlay;
    private Image fadeOverlay;

    private readonly List<Coroutine> activeLightRoutines = new List<Coroutine>();
    private Coroutine activeMainRoutine;
    private Coroutine activeLetterboxRoutine;
    private Coroutine activeBannerRoutine;
    private Coroutine activeFadeRoutine;

    private int playerControlLockCount;
    private int cameraControlLockCount;
    private bool cachedMovementEnabled = true;
    private bool cachedCombatEnabled = true;
    private bool cachedCameraFollowEnabled = true;
    private float cachedOrthoSize;
    private float currentLetterboxProgress;
    private bool deferIntroUntilTriggered;
    private bool isAwaitingChainContinuation;
    private bool isDestroyed;
    private bool isQuitting;

    public bool IsPlayingCutscene { get; private set; }
    public bool IsOutroPlaying { get; private set; }
    public bool IsPlayerControlLocked => playerControlLockCount > 0;
    public bool IsAwaitingChainContinuation => isAwaitingChainContinuation;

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
        isAwaitingChainContinuation = false;
        Instance = this;

        ResolveSceneReferences();
        SetupUI();
        AutoDiscoverSceneLightsIfConfigured();
        CaptureAndInitializeIntroLights();

        if (fadeOverlay != null)
        {
            float initialAlpha = (playIntroOnStart && fadeInOnIntroStart) ? 1f : 0f;
            SetImageAlpha(fadeOverlay, initialAlpha);
        }

        if (overloadFlashOverlay != null)
        {
            SetImageAlpha(overloadFlashOverlay, 0f);
        }

        ApplyLetterboxProgress(0f);
        if (bannerCanvasGroup != null)
        {
            bannerCanvasGroup.alpha = 0f;
            bannerCanvasGroup.gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        ResolveSceneReferences();

        if (playIntroOnStart && !deferIntroUntilTriggered)
        {
            PlayIntro();
        }
    }

    public void SetDeferIntroOnStart(bool defer)
    {
        deferIntroUntilTriggered = defer;
        if (defer && fadeOverlay != null)
        {
            SetImageAlpha(fadeOverlay, 0f);
        }
    }

    private void FixedUpdate()
    {
        if (playerControlLockCount > 0 && playerRb != null)
        {
            if (playerMovement == null || !playerMovement.IsInvulnerable)
            {
                playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
            }
        }
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDisable()
    {
        if (!isQuitting && !isDestroyed && (playerControlLockCount > 0 || cameraControlLockCount > 0))
        {
            isAwaitingChainContinuation = false;
            ForceUnlockPlayerControl();
            ForceReleaseCameraControl();
        }
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        isAwaitingChainContinuation = false;
        IsPlayingCutscene = false;
        IsOutroPlaying = false;
        StopAllCoroutines();

        if (Instance == this)
        {
            Instance = null;
        }

        if (!isQuitting)
        {
            ForceUnlockPlayerControl();
            ForceReleaseCameraControl();
        }

        capturedIntroIntensities.Clear();
        activeLightRoutines.Clear();
        playerMovement = null;
        playerCombat = null;
        cameraFollow = null;
        targetCamera = null;
        dialogueManager = null;
        playerRb = null;
    }

    public void ConfigureRuntimeIntroAndOutro(
        Light2D[] spotLightsForIntro,
        Light2D[] lightsForOutro,
        string sectorCode = null,
        string sectorTitle = null,
        string sectorSubtitle = null)
    {
        if (spotLightsForIntro != null && spotLightsForIntro.Length > 0)
        {
            introSpotLights = spotLightsForIntro;
            CaptureAndInitializeIntroLights();
        }

        if (lightsForOutro != null && lightsForOutro.Length > 0)
        {
            outroOverloadLights = lightsForOutro;
        }

        if (!string.IsNullOrEmpty(sectorCode)) introSectorCode = sectorCode;
        if (!string.IsNullOrEmpty(sectorTitle)) introSectorTitle = sectorTitle;
        if (sectorSubtitle != null) introSectorSubtitle = sectorSubtitle;
    }

    public void PlayIntro()
    {
        if (IsOutroPlaying) return;

        StopActiveMainSequence();
        activeMainRoutine = StartCoroutine(PlayIntroRoutine());
    }

    public IEnumerator PlayIntroRoutine()
    {
        IsPlayingCutscene = true;
        onIntroStarted?.Invoke();
        LockPlayerControl();

        if (fadeInOnIntroStart && fadeOverlay != null)
        {
            SetImageAlpha(fadeOverlay, 1f);
        }

        if (introStartDelay > 0f)
        {
            yield return new WaitForSeconds(introStartDelay);
        }

        Coroutine fadeInJob = null;
        if (fadeInOnIntroStart && fadeOverlay != null)
        {
            fadeInJob = StartCoroutine(FadeOverlayRoutine(0f, introFadeInDuration, Color.black));
        }

        yield return SetLetterboxRoutine(true, letterboxTransitionDuration);

        Coroutine bannerJob = null;
        if (showIntroBanner)
        {
            bannerJob = StartCoroutine(ShowBannerRoutine(introSectorCode, introSectorTitle, introSectorSubtitle, bannerHoldDuration));
        }

        yield return IgniteIntroLightsRoutine();

        if (fadeInJob != null) yield return fadeInJob;
        if (bannerJob != null) yield return bannerJob;

        if (playIntroCameraAndDialogue && introFollowUpSequence != null)
        {
            yield return ExecuteSequenceBodyRoutine(introFollowUpSequence, manageLetterboxAndLock: false);
        }

        yield return SetLetterboxRoutine(false, letterboxTransitionDuration);

        UnlockPlayerControl();
        IsPlayingCutscene = false;
        activeMainRoutine = null;
        onIntroCompleted?.Invoke();
    }

    public Coroutine PlaySequence(CutsceneSequenceConfig sequence, Action onCompleted = null)
    {
        if (sequence == null || IsOutroPlaying || isDestroyed || isQuitting)
        {
            onCompleted?.Invoke();
            return null;
        }

        StopActiveMainSequence(preserveChainState: isAwaitingChainContinuation);
        activeMainRoutine = StartCoroutine(PlaySequenceRoutine(sequence, onCompleted));
        return activeMainRoutine;
    }

    public IEnumerator PlaySequenceRoutine(CutsceneSequenceConfig sequence, Action onCompleted = null)
    {
        if (sequence == null || IsOutroPlaying || isDestroyed || isQuitting)
        {
            onCompleted?.Invoke();
            yield break;
        }

        IsPlayingCutscene = true;
        yield return ExecuteSequenceBodyRoutine(sequence, manageLetterboxAndLock: true);
        if (!sequence.seamlessKeepStateForNextSequence)
        {
            isAwaitingChainContinuation = false;
            IsPlayingCutscene = false;
        }
        activeMainRoutine = null;
        onCompleted?.Invoke();
    }

    public Coroutine PlayCameraAndDialogue(
        Transform focusTarget,
        string speakerName,
        Sprite portrait,
        string[] lines,
        float cameraMoveDuration = -1f,
        float cameraReturnDuration = -1f,
        bool useLetterbox = true,
        Action onCompleted = null)
    {
        CutsceneSequenceConfig config = new CutsceneSequenceConfig
        {
            useLetterbox = useLetterbox,
            lockPlayerControl = true,
            cameraTarget = focusTarget,
            cameraMoveDuration = cameraMoveDuration >= 0f ? cameraMoveDuration : defaultCameraMoveDuration,
            holdOnTargetDuration = 0.25f,
            returnCameraToPlayer = focusTarget != null,
            cameraReturnDuration = cameraReturnDuration >= 0f ? cameraReturnDuration : defaultCameraReturnDuration,
            playDialogue = lines != null && lines.Length > 0,
            speakerName = speakerName,
            speakerPortrait = portrait,
            dialogueLines = lines,
            waitForDialogueToClose = true
        };

        return PlaySequence(config, onCompleted);
    }

    public Coroutine PlayOutro(Action onCompleted = null, Light2D[] additionalLights = null, Transform customFocusTarget = null)
    {
        if (IsOutroPlaying) return activeMainRoutine;

        StopActiveMainSequence();
        activeMainRoutine = StartCoroutine(PlayOutroRoutine(onCompleted, additionalLights, customFocusTarget));
        return activeMainRoutine;
    }

    public IEnumerator PlayOutroRoutine(Action onCompleted = null, Light2D[] additionalLights = null, Transform customFocusTarget = null)
    {
        IsOutroPlaying = true;
        IsPlayingCutscene = true;
        onOutroStarted?.Invoke();

        LockPlayerControl();

        if (dialogueManager != null && dialogueManager.IsDialogueOpen)
        {
            dialogueManager.CloseDialogue();
        }

        Coroutine letterboxJob = StartCoroutine(SetLetterboxRoutine(true, letterboxTransitionDuration));

        Transform focus = customFocusTarget != null ? customFocusTarget : outroCameraTarget;
        if (focus != null || outroTargetOrthoSize > 0f)
        {
            TakeCameraControl();
            Vector3 targetPos = focus != null
                ? focus.position + outroCameraOffset
                : (targetCamera != null ? targetCamera.transform.position : Vector3.zero);
            yield return MoveCameraToPositionRoutine(targetPos, outroCameraMoveDuration, outroTargetOrthoSize);
        }

        yield return letterboxJob;

        List<Light2D> lightsToOverload = GatherOverloadLights(additionalLights);
        yield return RunLightOverloadRoutine(lightsToOverload);

        yield return FadeOverlayRoutine(1f, outroFadeToBlackDuration, Color.black);

        if (overloadFlashOverlay != null)
        {
            SetImageAlpha(overloadFlashOverlay, 0f);
        }

        if (!keepLetterboxAfterOutro)
        {
            ApplyLetterboxProgress(0f);
        }

        if (outroPostFadeDelay > 0f)
        {
            yield return new WaitForSeconds(outroPostFadeDelay);
        }

        activeMainRoutine = null;
        onOutroCompleted?.Invoke();
        onCompleted?.Invoke();
    }

    public void SetLetterbox(bool visible, float duration = -1f)
    {
        if (activeLetterboxRoutine != null) StopCoroutine(activeLetterboxRoutine);
        activeLetterboxRoutine = StartCoroutine(SetLetterboxRoutine(visible, duration));
    }

    public IEnumerator SetLetterboxRoutine(bool visible, float duration = -1f)
    {
        float actualDuration = duration >= 0f ? duration : letterboxTransitionDuration;
        float start = currentLetterboxProgress;
        float target = visible ? 1f : 0f;

        if (actualDuration <= 0.001f || Mathf.Approximately(start, target))
        {
            ApplyLetterboxProgress(target);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < actualDuration && !isDestroyed && !isQuitting)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / actualDuration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            ApplyLetterboxProgress(Mathf.Lerp(start, target, eased));
            yield return null;
        }

        if (!isDestroyed && !isQuitting) ApplyLetterboxProgress(target);
    }

    public Coroutine ShowBanner(string sectorCode, string sectorTitle, string sectorSubtitle = "", float holdDuration = -1f)
    {
        if (activeBannerRoutine != null) StopCoroutine(activeBannerRoutine);
        activeBannerRoutine = StartCoroutine(ShowBannerRoutine(sectorCode, sectorTitle, sectorSubtitle, holdDuration));
        return activeBannerRoutine;
    }

    public IEnumerator ShowBannerRoutine(string sectorCode, string sectorTitle, string sectorSubtitle = "", float holdDuration = -1f)
    {
        if (bannerCanvasGroup == null) yield break;

        if (bannerCodeText != null) bannerCodeText.text = string.IsNullOrEmpty(sectorCode) ? "" : sectorCode.ToUpper();
        if (bannerTitleText != null) bannerTitleText.text = string.IsNullOrEmpty(sectorTitle) ? "" : sectorTitle.ToUpper();
        if (bannerSubtitleText != null)
        {
            bool hasSubtitle = !string.IsNullOrWhiteSpace(sectorSubtitle);
            bannerSubtitleText.gameObject.SetActive(hasSubtitle);
            bannerSubtitleText.text = hasSubtitle ? sectorSubtitle.ToUpper() : "";
        }

        bannerCanvasGroup.gameObject.SetActive(true);
        bannerCanvasGroup.alpha = 0f;

        float elapsed = 0f;
        float fadeIn = Mathf.Max(0.01f, bannerFadeInDuration);
        while (elapsed < fadeIn)
        {
            if (bannerCanvasGroup == null || isDestroyed || isQuitting) yield break;
            elapsed += Time.deltaTime;
            float p = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / fadeIn), 3f);
            bannerCanvasGroup.alpha = p;
            ApplyBannerSlideAndAccent(Mathf.Lerp(-48f, 0f, p), p);
            yield return null;
        }

        if (bannerCanvasGroup == null || isDestroyed || isQuitting) yield break;
        bannerCanvasGroup.alpha = 1f;
        ApplyBannerSlideAndAccent(0f, 1f);

        float hold = holdDuration >= 0f ? holdDuration : bannerHoldDuration;
        if (hold > 0f)
        {
            yield return new WaitForSeconds(hold);
        }

        elapsed = 0f;
        float fadeOut = Mathf.Max(0.01f, bannerFadeOutDuration);
        while (elapsed < fadeOut)
        {
            if (bannerCanvasGroup == null || isDestroyed || isQuitting) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / fadeOut);
            float eased = Mathf.SmoothStep(0f, 1f, p);
            bannerCanvasGroup.alpha = 1f - eased;
            ApplyBannerSlideAndAccent(Mathf.Lerp(0f, 24f, eased), 1f - eased);
            yield return null;
        }

        if (bannerCanvasGroup != null && !isDestroyed && !isQuitting)
        {
            bannerCanvasGroup.alpha = 0f;
            bannerCanvasGroup.gameObject.SetActive(false);
        }
        activeBannerRoutine = null;
    }

    public IEnumerator MoveCameraToTargetRoutine(Transform target, Vector3 offset, float duration, float targetOrthoSize = -1f)
    {
        if (targetCamera == null || target == null) yield break;

        Vector3 startPos = targetCamera.transform.position;
        float startOrtho = targetCamera.orthographicSize;
        float desiredOrtho = (targetCamera.orthographic && targetOrthoSize > 0f) ? targetOrthoSize : startOrtho;

        if (duration <= 0.001f)
        {
            targetCamera.transform.position = BuildCameraWorldPosition(target.position + offset, startPos.z);
            if (targetCamera.orthographic) targetCamera.orthographicSize = desiredOrtho;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target == null || targetCamera == null || isDestroyed || isQuitting) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));

            Vector3 desiredPos = BuildCameraWorldPosition(target.position + offset, startPos.z);
            targetCamera.transform.position = Vector3.Lerp(startPos, desiredPos, p);

            if (targetCamera.orthographic)
            {
                targetCamera.orthographicSize = Mathf.Lerp(startOrtho, desiredOrtho, p);
            }
            yield return null;
        }

        if (targetCamera == null || isDestroyed || isQuitting) yield break;
        if (target != null)
        {
            targetCamera.transform.position = BuildCameraWorldPosition(target.position + offset, startPos.z);
        }
        if (targetCamera.orthographic)
        {
            targetCamera.orthographicSize = desiredOrtho;
        }
    }

    public IEnumerator MoveCameraToPositionRoutine(Vector3 worldPos, float duration, float targetOrthoSize = -1f)
    {
        if (targetCamera == null) yield break;

        Vector3 startPos = targetCamera.transform.position;
        Vector3 finalPos = BuildCameraWorldPosition(worldPos, startPos.z);
        float startOrtho = targetCamera.orthographicSize;
        float desiredOrtho = (targetCamera.orthographic && targetOrthoSize > 0f) ? targetOrthoSize : startOrtho;

        if (duration <= 0.001f)
        {
            targetCamera.transform.position = finalPos;
            if (targetCamera.orthographic) targetCamera.orthographicSize = desiredOrtho;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (targetCamera == null || isDestroyed || isQuitting) yield break;
            elapsed += Time.deltaTime;
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            targetCamera.transform.position = Vector3.Lerp(startPos, finalPos, p);

            if (targetCamera.orthographic)
            {
                targetCamera.orthographicSize = Mathf.Lerp(startOrtho, desiredOrtho, p);
            }
            yield return null;
        }

        if (targetCamera == null || isDestroyed || isQuitting) yield break;
        targetCamera.transform.position = finalPos;
        if (targetCamera.orthographic) targetCamera.orthographicSize = desiredOrtho;
    }

    public IEnumerator ReturnCameraToPlayerRoutine(float duration)
    {
        if (targetCamera == null) yield break;

        if (playerMovement != null)
        {
            float orthoTarget = cachedOrthoSize > 0f ? cachedOrthoSize : targetCamera.orthographicSize;
            yield return MoveCameraToTargetRoutine(playerMovement.transform, defaultPlayerCameraOffset, duration, orthoTarget);
        }
    }

    public IEnumerator PlayDialogueAndWaitRoutine(string speakerName, Sprite portrait, string[] lines)
    {
        if (lines == null || lines.Length == 0) yield break;

        if (dialogueManager == null)
        {
            dialogueManager = DialogueManagerZZZ.Instance ?? FindFirstObjectByType<DialogueManagerZZZ>();
        }

        if (dialogueManager == null)
        {
            Debug.LogWarning("[CutsceneDirector2D] No se encontró DialogueManagerZZZ en la escena para reproducir el diálogo.");
            yield break;
        }

        dialogueManager.StartDialogue(speakerName, portrait, lines);
        yield return null;

        while (dialogueManager != null && dialogueManager.IsDialogueOpen)
        {
            yield return null;
        }
    }

    public IEnumerator FadeOverlayRoutine(float targetAlpha, float duration, Color? overrideColor = null)
    {
        if (fadeOverlay == null) yield break;

        Color baseColor = overrideColor ?? fadeOverlay.color;
        float startAlpha = fadeOverlay.color.a;

        if (duration <= 0.001f)
        {
            fadeOverlay.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(targetAlpha));
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && fadeOverlay != null && !isDestroyed && !isQuitting)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            float a = Mathf.Lerp(startAlpha, targetAlpha, p);
            fadeOverlay.color = new Color(baseColor.r, baseColor.g, baseColor.b, a);
            yield return null;
        }

        if (fadeOverlay != null && !isDestroyed && !isQuitting)
        {
            fadeOverlay.color = new Color(baseColor.r, baseColor.g, baseColor.b, Mathf.Clamp01(targetAlpha));
        }
    }

    public void SetFadeAlpha(float alpha)
    {
        if (activeFadeRoutine != null)
        {
            StopCoroutine(activeFadeRoutine);
            activeFadeRoutine = null;
        }
        SetImageAlpha(fadeOverlay, alpha);
    }

    public Coroutine FadeFromBlack(float duration)
    {
        if (activeFadeRoutine != null) StopCoroutine(activeFadeRoutine);
        activeFadeRoutine = StartCoroutine(FadeOverlayRoutine(0f, duration, Color.black));
        return activeFadeRoutine;
    }

    public void LockPlayerControl()
    {
        if (playerControlLockCount == 0)
        {
            ResolveSceneReferences();

            if (playerMovement != null)
            {
                cachedMovementEnabled = playerMovement.enabled;
                playerMovement.enabled = false;
            }

            if (playerCombat != null)
            {
                cachedCombatEnabled = playerCombat.enabled;
                playerCombat.enabled = false;
            }

            if (playerRb != null && (playerMovement == null || !playerMovement.IsInvulnerable))
            {
                playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
            }
        }

        playerControlLockCount++;
    }

    public void UnlockPlayerControl()
    {
        if (playerControlLockCount <= 0) return;

        playerControlLockCount--;
        if (playerControlLockCount == 0)
        {
            if (playerMovement != null) playerMovement.enabled = cachedMovementEnabled;
            if (playerCombat != null) playerCombat.enabled = cachedCombatEnabled;
        }
    }

    public void ForceUnlockPlayerControl()
    {
        playerControlLockCount = 0;
        if (playerMovement != null) playerMovement.enabled = cachedMovementEnabled;
        if (playerCombat != null) playerCombat.enabled = cachedCombatEnabled;
    }

    public void TakeCameraControl()
    {
        if (cameraControlLockCount == 0)
        {
            ResolveSceneReferences();

            if (cameraFollow != null)
            {
                cachedCameraFollowEnabled = cameraFollow.enabled;
                cameraFollow.enabled = false;
            }

            if (targetCamera != null && targetCamera.orthographic)
            {
                cachedOrthoSize = targetCamera.orthographicSize;
            }
        }

        cameraControlLockCount++;
    }

    public void ReleaseCameraControl()
    {
        if (cameraControlLockCount <= 0) return;

        cameraControlLockCount--;
        if (cameraControlLockCount == 0 && cameraFollow != null)
        {
            cameraFollow.enabled = cachedCameraFollowEnabled;
        }
    }

    public void ForceReleaseCameraControl()
    {
        cameraControlLockCount = 0;
        if (cameraFollow != null)
        {
            cameraFollow.enabled = cachedCameraFollowEnabled;
        }
    }

    private void AutoDiscoverSceneLightsIfConfigured()
    {
        bool hasManual = (introSpotLights != null && introSpotLights.Length > 0) ||
                         (detailedIntroLights != null && detailedIntroLights.Length > 0);
        if (hasManual || !autoFindSceneSpotLightsIfEmpty) return;

        Light2D[] found = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
        List<Light2D> candidates = new List<Light2D>();
        for (int i = 0; i < found.Length; i++)
        {
            Light2D l = found[i];
            if (l != null && l.lightType != Light2D.LightType.Global && l.gameObject.activeInHierarchy)
            {
                candidates.Add(l);
            }
        }

        candidates.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        if (candidates.Count > 0)
        {
            introSpotLights = candidates.ToArray();
        }
    }

    private IEnumerator ExecuteSequenceBodyRoutine(CutsceneSequenceConfig sequence, bool manageLetterboxAndLock)
    {
        bool continuedFromChain = isAwaitingChainContinuation;
        isAwaitingChainContinuation = false;

        bool lockedPlayer = false;
        bool lockedCamera = false;

        if (manageLetterboxAndLock && sequence.lockPlayerControl)
        {
            if (continuedFromChain && playerControlLockCount > 0)
            {
                lockedPlayer = true;
            }
            else
            {
                LockPlayerControl();
                lockedPlayer = true;
            }
        }

        if (manageLetterboxAndLock && sequence.useLetterbox)
        {
            if (!continuedFromChain || currentLetterboxProgress < 0.99f)
            {
                yield return SetLetterboxRoutine(true, letterboxTransitionDuration);
            }
        }

        Coroutine bannerJob = null;
        if (sequence.showBanner)
        {
            bannerJob = StartCoroutine(ShowBannerRoutine(sequence.sectorCode, sequence.sectorTitle, sequence.sectorSubtitle, sequence.bannerHoldDuration));
        }

        bool needsCameraTakeover = sequence.cameraTarget != null || sequence.targetOrthoSize > 0f;
        if (needsCameraTakeover)
        {
            if (continuedFromChain && cameraControlLockCount > 0)
            {
                lockedCamera = true;
            }
            else
            {
                TakeCameraControl();
                lockedCamera = true;
            }

            if (sequence.cameraTarget != null)
            {
                yield return MoveCameraToTargetRoutine(sequence.cameraTarget, sequence.cameraOffset, sequence.cameraMoveDuration, sequence.targetOrthoSize);
            }
            else if (targetCamera != null)
            {
                yield return MoveCameraToPositionRoutine(targetCamera.transform.position, sequence.cameraMoveDuration, sequence.targetOrthoSize);
            }
        }

        if (sequence.holdOnTargetDuration > 0f)
        {
            yield return new WaitForSeconds(sequence.holdOnTargetDuration);
        }

        if (sequence.playDialogue && sequence.dialogueLines != null && sequence.dialogueLines.Length > 0)
        {
            if (sequence.waitForDialogueToClose)
            {
                yield return PlayDialogueAndWaitRoutine(sequence.speakerName, sequence.speakerPortrait, sequence.dialogueLines);
            }
            else
            {
                StartCoroutine(PlayDialogueAndWaitRoutine(sequence.speakerName, sequence.speakerPortrait, sequence.dialogueLines));
            }
        }

        if (bannerJob != null)
        {
            yield return bannerJob;
        }

        if (sequence.seamlessKeepStateForNextSequence)
        {
            isAwaitingChainContinuation = true;
            yield break;
        }

        if (lockedCamera)
        {
            if (sequence.returnCameraToPlayer)
            {
                yield return ReturnCameraToPlayerRoutine(sequence.cameraReturnDuration);
            }
            ReleaseCameraControl();
        }

        if (manageLetterboxAndLock && sequence.useLetterbox)
        {
            yield return SetLetterboxRoutine(false, letterboxTransitionDuration);
        }

        if (lockedPlayer)
        {
            UnlockPlayerControl();
        }
    }

    private IEnumerator IgniteIntroLightsRoutine()
    {
        List<SpotLightIntroEntry> entries = BuildConsolidatedIntroLightList();
        if (entries.Count == 0) yield break;

        if (delayBeforeFirstLight > 0f)
        {
            yield return new WaitForSeconds(delayBeforeFirstLight);
        }

        float maxRemainingFade = 0f;

        for (int i = 0; i < entries.Count; i++)
        {
            SpotLightIntroEntry entry = entries[i];
            if (entry.light == null) continue;

            if (entry.extraDelayBeforeIgnite > 0f)
            {
                yield return new WaitForSeconds(entry.extraDelayBeforeIgnite);
                maxRemainingFade = Mathf.Max(0f, maxRemainingFade - entry.extraDelayBeforeIgnite);
            }

            float targetIntensity = ResolveIntroTargetIntensity(entry);
            float fadeDuration = entry.fadeDurationOverride > 0f ? entry.fadeDurationOverride : introLightFadeDuration;
            maxRemainingFade = Mathf.Max(maxRemainingFade, fadeDuration);

            Coroutine igniteJob = StartCoroutine(IgniteSingleLightRoutine(entry.light, targetIntensity, fadeDuration));
            activeLightRoutines.Add(igniteJob);

            if (i < entries.Count - 1 && delayBetweenIntroLights > 0f)
            {
                yield return new WaitForSeconds(delayBetweenIntroLights);
                maxRemainingFade = Mathf.Max(0f, maxRemainingFade - delayBetweenIntroLights);
            }
        }

        if (maxRemainingFade > 0f)
        {
            yield return new WaitForSeconds(maxRemainingFade);
        }

        activeLightRoutines.Clear();
    }

    private IEnumerator IgniteSingleLightRoutine(Light2D light2D, float targetIntensity, float duration)
    {
        if (light2D == null) yield break;

        light2D.enabled = true;
        float startIntensity = light2D.intensity;
        float actualDuration = Mathf.Max(0.02f, duration);
        float elapsed = 0f;

        while (elapsed < actualDuration && light2D != null)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / actualDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, p);
            float intensityValue = Mathf.Lerp(startIntensity, targetIntensity, smooth);

            if (enableLightIgnitionFlicker && p < 0.72f)
            {
                float flicker = Mathf.PerlinNoise(Time.time * 36f, light2D.GetInstanceID() * 0.13f);
                intensityValue *= Mathf.Lerp(0.45f, 1.18f, flicker);
            }

            light2D.intensity = intensityValue;
            yield return null;
        }

        if (light2D != null)
        {
            light2D.intensity = targetIntensity;
        }
    }

    private IEnumerator RunLightOverloadRoutine(List<Light2D> lights)
    {
        float duration = Mathf.Max(0.1f, overloadDuration);
        int count = lights.Count;

        float[] initialIntensities = new float[count];
        Color[] initialColors = new Color[count];
        float[] targetIntensities = new float[count];

        for (int i = 0; i < count; i++)
        {
            Light2D light2D = lights[i];
            if (light2D == null) continue;
            light2D.enabled = true;
            initialIntensities[i] = light2D.intensity;
            initialColors[i] = light2D.color;
            targetIntensities[i] = Mathf.Max(overloadMinPeakIntensity, light2D.intensity * overloadIntensityMultiplier);
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            float ramp = p * p;

            float pulse = 1f;
            if (overloadFlickerAmount > 0f)
            {
                float wave = Mathf.Sin(Time.time * overloadFlickerSpeed) * 0.5f + 0.5f;
                pulse = Mathf.Lerp(1f - overloadFlickerAmount, 1f + overloadFlickerAmount, wave * p);
            }

            for (int i = 0; i < count; i++)
            {
                Light2D light2D = lights[i];
                if (light2D == null) continue;

                light2D.intensity = Mathf.Lerp(initialIntensities[i], targetIntensities[i], ramp) * pulse;
                light2D.color = Color.Lerp(initialColors[i], overloadTargetColor, ramp);
            }

            if (overloadFlashOverlay != null && overloadScreenFlashMaxAlpha > 0f)
            {
                Color flash = overloadScreenFlashColor;
                flash.a = Mathf.Lerp(0f, overloadScreenFlashMaxAlpha, ramp);
                overloadFlashOverlay.color = flash;
            }

            yield return null;
        }
    }

    private List<Light2D> GatherOverloadLights(Light2D[] additionalLights)
    {
        List<Light2D> result = new List<Light2D>();
        HashSet<Light2D> seen = new HashSet<Light2D>();

        AddLightsUnique(outroOverloadLights, result, seen);
        AddLightsUnique(additionalLights, result, seen);

        if (autoIncludeGlobalLightInOverload)
        {
            Light2D[] sceneLights = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            foreach (Light2D l in sceneLights)
            {
                if (l != null && seen.Add(l))
                {
                    result.Add(l);
                }
            }
        }

        return result;
    }

    private void AddLightsUnique(Light2D[] source, List<Light2D> target, HashSet<Light2D> seen)
    {
        if (source == null) return;
        foreach (Light2D l in source)
        {
            if (l != null && seen.Add(l))
            {
                target.Add(l);
            }
        }
    }

    private void CaptureAndInitializeIntroLights()
    {
        capturedIntroIntensities.Clear();
        List<SpotLightIntroEntry> entries = BuildConsolidatedIntroLightList();

        foreach (SpotLightIntroEntry entry in entries)
        {
            if (entry.light == null) continue;

            if (!capturedIntroIntensities.ContainsKey(entry.light))
            {
                float baseIntensity = entry.light.intensity > 0.01f ? entry.light.intensity : fallbackLightIntensity;
                capturedIntroIntensities[entry.light] = baseIntensity;
            }

            if (playIntroOnStart && initializeIntroLightsOff)
            {
                entry.light.intensity = 0f;
            }
        }
    }

    private List<SpotLightIntroEntry> BuildConsolidatedIntroLightList()
    {
        List<SpotLightIntroEntry> list = new List<SpotLightIntroEntry>();
        HashSet<Light2D> seen = new HashSet<Light2D>();

        if (detailedIntroLights != null)
        {
            foreach (SpotLightIntroEntry entry in detailedIntroLights)
            {
                if (entry != null && entry.light != null && seen.Add(entry.light))
                {
                    list.Add(entry);
                }
            }
        }

        if (introSpotLights != null)
        {
            foreach (Light2D light2D in introSpotLights)
            {
                if (light2D != null && seen.Add(light2D))
                {
                    list.Add(new SpotLightIntroEntry { light = light2D });
                }
            }
        }

        return list;
    }

    private float ResolveIntroTargetIntensity(SpotLightIntroEntry entry)
    {
        if (entry.targetIntensityOverride >= 0f)
        {
            return entry.targetIntensityOverride;
        }

        if (entry.light != null && capturedIntroIntensities.TryGetValue(entry.light, out float captured))
        {
            return captured;
        }

        return fallbackLightIntensity;
    }

    private void StopActiveMainSequence(bool preserveChainState = false)
    {
        if (activeMainRoutine != null)
        {
            StopCoroutine(activeMainRoutine);
            activeMainRoutine = null;
        }

        if (activeBannerRoutine != null)
        {
            StopCoroutine(activeBannerRoutine);
            activeBannerRoutine = null;
            if (bannerCanvasGroup != null)
            {
                bannerCanvasGroup.alpha = 0f;
                bannerCanvasGroup.gameObject.SetActive(false);
            }
        }

        for (int i = 0; i < activeLightRoutines.Count; i++)
        {
            if (activeLightRoutines[i] != null) StopCoroutine(activeLightRoutines[i]);
        }
        activeLightRoutines.Clear();

        if (!preserveChainState)
        {
            isAwaitingChainContinuation = false;
            ForceUnlockPlayerControl();
            ForceReleaseCameraControl();
            IsPlayingCutscene = false;
        }
    }

    private void ResolveSceneReferences()
    {
        if (playerMovement == null)
        {
            playerMovement = FindFirstObjectByType<PlayerMovement2D>();
        }

        if (playerMovement != null)
        {
            if (playerRb == null) playerRb = playerMovement.GetComponent<Rigidbody2D>();
            if (playerCombat == null) playerCombat = playerMovement.GetComponent<PlayerCombat2D>();
        }

        if (playerCombat == null)
        {
            playerCombat = FindFirstObjectByType<PlayerCombat2D>();
        }

        if (cameraFollow == null)
        {
            cameraFollow = FindFirstObjectByType<CameraFollow2D>();
        }

        if (targetCamera == null)
        {
            if (cameraFollow != null) targetCamera = cameraFollow.GetComponent<Camera>();
            if (targetCamera == null) targetCamera = Camera.main;
        }

        if (dialogueManager == null)
        {
            dialogueManager = DialogueManagerZZZ.Instance ?? FindFirstObjectByType<DialogueManagerZZZ>();
        }
    }

    private Vector3 BuildCameraWorldPosition(Vector3 xyTarget, float cameraZ)
    {
        float y = clampCameraY ? Mathf.Clamp(xyTarget.y, cameraMinY, cameraMaxY) : xyTarget.y;
        return new Vector3(xyTarget.x, y, cameraZ);
    }

    private void ApplyLetterboxProgress(float progress)
    {
        currentLetterboxProgress = Mathf.Clamp01(progress);
        float height = letterboxBarHeightRatio * currentLetterboxProgress;

        if (topLetterboxBar != null)
        {
            topLetterboxBar.anchorMin = new Vector2(0f, 1f - height);
            topLetterboxBar.anchorMax = Vector2.one;
            topLetterboxBar.offsetMin = Vector2.zero;
            topLetterboxBar.offsetMax = Vector2.zero;
            topLetterboxBar.gameObject.SetActive(currentLetterboxProgress > 0.001f);
        }

        if (bottomLetterboxBar != null)
        {
            bottomLetterboxBar.anchorMin = Vector2.zero;
            bottomLetterboxBar.anchorMax = new Vector2(1f, height);
            bottomLetterboxBar.offsetMin = Vector2.zero;
            bottomLetterboxBar.offsetMax = Vector2.zero;
            bottomLetterboxBar.gameObject.SetActive(currentLetterboxProgress > 0.001f);
        }
    }

    private void ApplyBannerSlideAndAccent(float offsetX, float accentFillProgress)
    {
        if (bannerPanelRect != null)
        {
            bannerPanelRect.anchoredPosition = new Vector2(offsetX, 0f);
        }

        if (bannerAccentFill != null)
        {
            bannerAccentFill.localScale = new Vector3(Mathf.Clamp01(accentFillProgress), 1f, 1f);
        }
    }

    private void SetupUI()
    {
        topLetterboxBar = customTopLetterboxBar;
        bottomLetterboxBar = customBottomLetterboxBar;
        bannerCanvasGroup = customBannerCanvasGroup;
        bannerCodeText = customBannerCodeText;
        bannerTitleText = customBannerTitleText;
        bannerSubtitleText = customBannerSubtitleText;
        fadeOverlay = customFadeOverlay;

        if (!buildProceduralUI) return;

        bool needsLetterboxOrBanner = topLetterboxBar == null || bottomLetterboxBar == null || bannerCanvasGroup == null;
        if (needsLetterboxOrBanner)
        {
            Canvas cinematicsCanvas = CreateOverlayCanvas("CutsceneCinematics_Canvas", cutsceneCanvasSortingOrder);

            if (topLetterboxBar == null)
            {
                topLetterboxBar = CreateLetterboxBar(cinematicsCanvas.transform, "TopLetterboxBar", isTopBar: true);
            }

            if (bottomLetterboxBar == null)
            {
                bottomLetterboxBar = CreateLetterboxBar(cinematicsCanvas.transform, "BottomLetterboxBar", isTopBar: false);
            }

            if (bannerCanvasGroup == null)
            {
                BuildSectorBannerUI(cinematicsCanvas.transform);
            }
        }

        if (fadeOverlay == null || overloadFlashOverlay == null)
        {
            Canvas fadeCanvas = CreateOverlayCanvas("CutsceneOverlay_Canvas", overlayCanvasSortingOrder);

            if (overloadFlashOverlay == null)
            {
                overloadFlashOverlay = CreateFullscreenImage(fadeCanvas.transform, "LightOverloadFlash", overloadScreenFlashColor);
            }

            if (fadeOverlay == null)
            {
                fadeOverlay = CreateFullscreenImage(fadeCanvas.transform, "FadeToBlackOverlay", Color.black);
            }
        }
    }

    private Canvas CreateOverlayCanvas(string canvasName, int sortingOrder)
    {
        GameObject obj = new GameObject(canvasName);
        obj.transform.SetParent(transform, false);

        Canvas canvas = obj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        return canvas;
    }

    private RectTransform CreateLetterboxBar(Transform parent, string barName, bool isTopBar)
    {
        GameObject barObj = new GameObject(barName);
        barObj.transform.SetParent(parent, false);

        RectTransform rect = barObj.AddComponent<RectTransform>();
        Image img = barObj.AddComponent<Image>();
        img.color = letterboxColor;
        img.raycastTarget = false;

        if (showLetterboxAccentLine)
        {
            GameObject lineObj = new GameObject("AccentBorder");
            lineObj.transform.SetParent(barObj.transform, false);
            RectTransform lineRect = lineObj.AddComponent<RectTransform>();
            lineRect.anchorMin = isTopBar ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
            lineRect.anchorMax = isTopBar ? new Vector2(1f, 0f) : new Vector2(1f, 1f);
            lineRect.pivot = new Vector2(0.5f, isTopBar ? 0f : 1f);
            lineRect.sizeDelta = new Vector2(0f, 2f);
            lineRect.anchoredPosition = Vector2.zero;

            Image lineImg = lineObj.AddComponent<Image>();
            lineImg.color = accentLineColor;
            lineImg.raycastTarget = false;
        }

        return rect;
    }

    private void BuildSectorBannerUI(Transform parent)
    {
        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color thermalOrange = new Color(1f, 0.44f, 0.08f, 1f);
        Color darkSteel = new Color(0.07f, 0.08f, 0.10f, 0.90f);

        GameObject bannerObj = new GameObject("SectorBannerPanel");
        bannerObj.transform.SetParent(parent, false);
        bannerPanelRect = bannerObj.AddComponent<RectTransform>();
        bannerPanelRect.anchorMin = new Vector2(0.18f, 0.71f);
        bannerPanelRect.anchorMax = new Vector2(0.82f, 0.855f);
        bannerPanelRect.offsetMin = Vector2.zero;
        bannerPanelRect.offsetMax = Vector2.zero;

        bannerCanvasGroup = bannerObj.AddComponent<CanvasGroup>();
        bannerCanvasGroup.interactable = false;
        bannerCanvasGroup.blocksRaycasts = false;

        Image bg = bannerObj.AddComponent<Image>();
        bg.color = darkSteel;
        bg.raycastTarget = false;

        GameObject leftBar = new GameObject("ThermalSideBar");
        leftBar.transform.SetParent(bannerObj.transform, false);
        RectTransform leftRect = leftBar.AddComponent<RectTransform>();
        leftRect.anchorMin = new Vector2(0f, 0f);
        leftRect.anchorMax = new Vector2(0.012f, 1f);
        leftRect.offsetMin = Vector2.zero;
        leftRect.offsetMax = Vector2.zero;
        Image leftImg = leftBar.AddComponent<Image>();
        leftImg.color = thermalOrange;
        leftImg.raycastTarget = false;

        GameObject accentObj = new GameObject("AccentLine");
        accentObj.transform.SetParent(bannerObj.transform, false);
        bannerAccentFill = accentObj.AddComponent<RectTransform>();
        bannerAccentFill.anchorMin = new Vector2(0.03f, 0.06f);
        bannerAccentFill.anchorMax = new Vector2(0.97f, 0.09f);
        bannerAccentFill.pivot = new Vector2(0f, 0.5f);
        bannerAccentFill.offsetMin = Vector2.zero;
        bannerAccentFill.offsetMax = Vector2.zero;
        Image accentImg = accentObj.AddComponent<Image>();
        accentImg.color = new Color(thermalOrange.r, thermalOrange.g, thermalOrange.b, 0.85f);
        accentImg.raycastTarget = false;

        bannerCodeText = CreateBannerLabel(bannerObj.transform, "CodeLabel", uiFont, 18, FontStyle.Bold, thermalOrange);
        bannerCodeText.rectTransform.anchorMin = new Vector2(0.04f, 0.68f);
        bannerCodeText.rectTransform.anchorMax = new Vector2(0.96f, 0.90f);

        bannerTitleText = CreateBannerLabel(bannerObj.transform, "TitleLabel", uiFont, 40, FontStyle.Bold, new Color(0.95f, 0.96f, 0.98f, 1f));
        bannerTitleText.rectTransform.anchorMin = new Vector2(0.04f, 0.28f);
        bannerTitleText.rectTransform.anchorMax = new Vector2(0.96f, 0.68f);

        bannerSubtitleText = CreateBannerLabel(bannerObj.transform, "SubtitleLabel", uiFont, 16, FontStyle.Normal, new Color(0.72f, 0.76f, 0.82f, 1f));
        bannerSubtitleText.rectTransform.anchorMin = new Vector2(0.04f, 0.11f);
        bannerSubtitleText.rectTransform.anchorMax = new Vector2(0.96f, 0.29f);
    }

    private Text CreateBannerLabel(Transform parent, string labelName, Font font, int fontSize, FontStyle style, Color color)
    {
        GameObject obj = new GameObject(labelName);
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Text text = obj.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private Image CreateFullscreenImage(Transform parent, string imageName, Color color)
    {
        GameObject obj = new GameObject(imageName);
        obj.transform.SetParent(parent, false);

        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image img = obj.AddComponent<Image>();
        img.color = new Color(color.r, color.g, color.b, 0f);
        img.raycastTarget = false;
        return img;
    }

    private static void SetImageAlpha(Image img, float alpha)
    {
        if (img == null) return;
        Color c = img.color;
        c.a = Mathf.Clamp01(alpha);
        img.color = c;
    }
}
