using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TacticalPhotoMode2D : MonoBehaviour
{
    public static bool IsPhotoModeActive { get; private set; }

    [Header("Modo Foto Táctico ([F3])")]
    [SerializeField] private float panSpeed = 24f;
    [SerializeField] private float zoomSpeed = 14f;
    [SerializeField] private float minOrthoZoom = 5.5f;
    [SerializeField] private float maxOrthoZoom = 26f;

    private Camera targetCam;
    private CameraFollow2D camFollow;
    private GameObject viewfinderCanvas;
    private Vector3 savedCameraPosition;
    private float savedOrthoSize;
    private bool savedFollowEnabled;
    private bool showViewfinderOverlay = true;
    private bool isQuitting;
    private bool isDestroyed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsPhotoModeActive = false;
    }

    private void Awake()
    {
        isQuitting = false;
        isDestroyed = false;
        BuildViewfinderUI();
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDisable()
    {
        if (IsPhotoModeActive)
        {
            ExitPhotoMode();
        }
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        if (IsPhotoModeActive)
        {
            ExitPhotoMode();
        }
        IsPhotoModeActive = false;
        targetCam = null;
        camFollow = null;
        viewfinderCanvas = null;
    }

    private void Update()
    {
        if (isDestroyed || isQuitting) return;
        if (PixelTitleScreen2D.IsTitleVisible) return;
        if (TacticalPauseMenu2D.Instance != null && TacticalPauseMenu2D.Instance.IsPaused) return;
        if (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f3Key.wasPressedThisFrame)
        {
            if (IsPhotoModeActive) ExitPhotoMode();
            else EnterPhotoMode();
            return;
        }

        if (!IsPhotoModeActive || targetCam == null) return;

        if (kb.hKey.wasPressedThisFrame && viewfinderCanvas != null)
        {
            showViewfinderOverlay = !showViewfinderOverlay;
            viewfinderCanvas.SetActive(showViewfinderOverlay);
        }

        Vector2 pan = Vector2.zero;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) pan.x -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) pan.x += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) pan.y -= 1f;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) pan.y += 1f;

        targetCam.transform.position += (Vector3)(pan.normalized * (panSpeed * Time.unscaledDeltaTime));

        float zoomDelta = 0f;
        if (kb.qKey.isPressed || kb.minusKey.isPressed) zoomDelta += 1f;
        if (kb.eKey.isPressed || kb.equalsKey.isPressed) zoomDelta -= 1f;

        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.y.ReadValue();
            if (Mathf.Abs(scroll) > 0.01f) zoomDelta -= Mathf.Sign(scroll) * 2.2f;
        }

        if (targetCam.orthographic && Mathf.Abs(zoomDelta) > 0.001f)
        {
            targetCam.orthographicSize = Mathf.Clamp(
                targetCam.orthographicSize + zoomDelta * zoomSpeed * Time.unscaledDeltaTime,
                minOrthoZoom,
                maxOrthoZoom);
        }
    }

    private void EnterPhotoMode()
    {
        targetCam = Camera.main;
        if (targetCam == null) return;

        camFollow = targetCam.GetComponent<CameraFollow2D>();
        if (camFollow != null)
        {
            savedFollowEnabled = camFollow.enabled;
            camFollow.enabled = false;
        }

        savedCameraPosition = targetCam.transform.position;
        savedOrthoSize = targetCam.orthographicSize;

        IsPhotoModeActive = true;
        showViewfinderOverlay = true;
        Time.timeScale = 0f;

        if (viewfinderCanvas != null) viewfinderCanvas.SetActive(true);
        TacticalToastManager2D.UnlockFeat("photo_mode", "FOTÓGRAFA DE CAMPO", "Activaste el Modo Foto Táctico [F3]");
    }

    private void ExitPhotoMode()
    {
        IsPhotoModeActive = false;
        Time.timeScale = 1f;

        if (!isDestroyed && !isQuitting && targetCam != null)
        {
            targetCam.transform.position = savedCameraPosition;
            if (targetCam.orthographic && savedOrthoSize > 1f)
            {
                targetCam.orthographicSize = savedOrthoSize;
            }
        }

        if (!isDestroyed && !isQuitting && camFollow != null)
        {
            camFollow.enabled = savedFollowEnabled;
        }

        if (viewfinderCanvas != null) viewfinderCanvas.SetActive(false);
    }

    private void BuildViewfinderUI()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color cyan = new Color(0.24f, 0.96f, 1f, 0.9f);

        viewfinderCanvas = new GameObject("PhotoModeViewfinder_Canvas");
        viewfinderCanvas.transform.SetParent(transform, false);

        Canvas c = viewfinderCanvas.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 138;

        CanvasScaler sc = viewfinderCanvas.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;

        GameObject bar = new GameObject("PhotoBanner");
        bar.transform.SetParent(viewfinderCanvas.transform, false);
        RectTransform r = bar.AddComponent<RectTransform>();
        r.anchorMin = new Vector2(0.18f, 0.03f);
        r.anchorMax = new Vector2(0.82f, 0.08f);
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        Image bg = bar.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.05f, 0.08f, 0.85f);
        bg.raycastTarget = false;

        GameObject txtObj = new GameObject("Hint");
        txtObj.transform.SetParent(bar.transform, false);
        RectTransform tr = txtObj.AddComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;

        Text t = txtObj.AddComponent<Text>();
        t.font = font;
        t.fontSize = 16;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = cyan;
        t.text = "● MODO FOTO [F3]   ▪   [WASD] Mover Cámara   [Rueda / E / Q] Zoom   [F2] Filtro Pixel/CRT   [H] Limpiar Visor para Captura";
        t.raycastTarget = false;

        viewfinderCanvas.SetActive(false);
    }
}
