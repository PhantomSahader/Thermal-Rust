using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PixelRetroCamera2D : MonoBehaviour
{
    public static PixelRetroCamera2D Instance { get; private set; }

    public enum VisualPixelMode
    {
        PixelArt360p,
        RetroCrt270p,
        NativeHD
    }

    [Header("Renderizador Pixel-Art en Tiempo Real ([F2])")]
    [SerializeField] private VisualPixelMode currentMode = VisualPixelMode.PixelArt360p;
    [Range(0f, 0.35f)]
    [SerializeField] private float crtScanlineOpacity = 0.14f;

    public VisualPixelMode CurrentMode => currentMode;

    private Camera sceneMainCamera;
    private Camera displayBackbufferCamera;
    private RenderTexture pixelRenderTexture;
    private GameObject pixelCanvasObj;
    private RawImage pixelViewportImage;
    private RawImage scanlineOverlayImage;

    private int lastScreenW;
    private int lastScreenH;
    private Texture2D scanlineTexture;
    private bool isQuitting;
    private bool isDestroyed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (gameObject.GetComponents<Component>().Length <= 2)
            {
                Destroy(gameObject);
            }
            else
            {
                Destroy(this);
            }
            return;
        }
        isQuitting = false;
        isDestroyed = false;
        Instance = this;
        BuildDisplayPipeline();
        ApplyVisualMode(currentMode);
    }

    private void OnEnable()
    {
        if (isQuitting || isDestroyed) return;
        if (currentMode != VisualPixelMode.NativeHD && pixelRenderTexture != null)
        {
            if (displayBackbufferCamera != null) displayBackbufferCamera.enabled = true;
            if (pixelCanvasObj != null) pixelCanvasObj.SetActive(true);
            if (sceneMainCamera != null) sceneMainCamera.targetTexture = pixelRenderTexture;
        }
    }

    private void OnDisable()
    {
        if (sceneMainCamera != null)
        {
            sceneMainCamera.targetTexture = null;
        }
        if (displayBackbufferCamera != null)
        {
            displayBackbufferCamera.enabled = false;
        }
        if (pixelCanvasObj != null)
        {
            pixelCanvasObj.SetActive(false);
        }
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        if (sceneMainCamera != null)
        {
            sceneMainCamera.targetTexture = null;
        }
        ReleaseRenderTexture();
        if (scanlineTexture != null)
        {
            Destroy(scanlineTexture);
            scanlineTexture = null;
        }
        sceneMainCamera = null;
        displayBackbufferCamera = null;
        pixelViewportImage = null;
        scanlineOverlayImage = null;
        pixelCanvasObj = null;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (isDestroyed || isQuitting) return;

        var kb = Keyboard.current;
        if (kb != null && kb.f2Key.wasPressedThisFrame)
        {
            CyclePixelMode();
            TacticalToastManager2D.UnlockFeat(
                $"pixel_mode_{currentMode}",
                "FILTRO VISUAL ACTUALIZADO",
                $"Modo gráfico cambiado a {GetModeDisplayName()} [F2]");
        }

        if (currentMode != VisualPixelMode.NativeHD && (Screen.width != lastScreenW || Screen.height != lastScreenH))
        {
            RebuildRenderTextureForMode(currentMode);
        }
    }

    public void CyclePixelMode()
    {
        int next = ((int)currentMode + 1) % 3;
        ApplyVisualMode((VisualPixelMode)next);
    }

    public string GetModeDisplayName()
    {
        switch (currentMode)
        {
            case VisualPixelMode.PixelArt360p:
                return "PIXEL-ART NÍTIDO (360p)";
            case VisualPixelMode.RetroCrt270p:
                return "RETRO PIXEL + CRT (270p)";
            default:
                return "HD NATIVO";
        }
    }

    public void ApplyVisualMode(VisualPixelMode mode)
    {
        if (isDestroyed || isQuitting) return;

        currentMode = mode;
        if (sceneMainCamera == null) sceneMainCamera = Camera.main;
        if (sceneMainCamera == null) return;

        if (currentMode == VisualPixelMode.NativeHD)
        {
            sceneMainCamera.targetTexture = null;
            if (pixelCanvasObj != null) pixelCanvasObj.SetActive(false);
            if (displayBackbufferCamera != null) displayBackbufferCamera.enabled = false;
            ReleaseRenderTexture();
            return;
        }

        if (displayBackbufferCamera != null) displayBackbufferCamera.enabled = true;
        if (pixelCanvasObj != null) pixelCanvasObj.SetActive(true);

        RebuildRenderTextureForMode(currentMode);

        if (scanlineOverlayImage != null)
        {
            bool showScanlines = currentMode == VisualPixelMode.RetroCrt270p;
            scanlineOverlayImage.gameObject.SetActive(showScanlines);
            scanlineOverlayImage.color = new Color(0f, 0f, 0f, crtScanlineOpacity);
        }
    }

    private void RebuildRenderTextureForMode(VisualPixelMode mode)
    {
        lastScreenW = Mathf.Max(320, Screen.width);
        lastScreenH = Mathf.Max(180, Screen.height);
        float aspect = lastScreenW / (float)lastScreenH;

        int targetHeight = mode == VisualPixelMode.RetroCrt270p ? 240 : 340;
        int targetWidth = Mathf.Max(320, Mathf.RoundToInt(targetHeight * aspect));

        if (pixelRenderTexture != null && pixelRenderTexture.width == targetWidth && pixelRenderTexture.height == targetHeight)
        {
            if (sceneMainCamera != null && sceneMainCamera.targetTexture != pixelRenderTexture)
            {
                sceneMainCamera.targetTexture = pixelRenderTexture;
            }
            return;
        }

        if (sceneMainCamera != null) sceneMainCamera.targetTexture = null;
        ReleaseRenderTexture();

        pixelRenderTexture = new RenderTexture(targetWidth, targetHeight, 24, RenderTextureFormat.DefaultHDR);
        pixelRenderTexture.filterMode = FilterMode.Point;
        pixelRenderTexture.antiAliasing = 1;
        pixelRenderTexture.useMipMap = false;
        pixelRenderTexture.Create();

        if (sceneMainCamera != null)
        {
            sceneMainCamera.allowMSAA = false;
            sceneMainCamera.targetTexture = pixelRenderTexture;
        }

        if (pixelViewportImage != null)
        {
            pixelViewportImage.texture = pixelRenderTexture;
        }

        if (scanlineOverlayImage != null)
        {
            scanlineOverlayImage.uvRect = new Rect(0f, 0f, 1f, targetHeight * 0.5f);
        }
    }

    private void ReleaseRenderTexture()
    {
        if (pixelRenderTexture != null)
        {
            pixelRenderTexture.Release();
            Destroy(pixelRenderTexture);
            pixelRenderTexture = null;
        }
    }

    private void BuildDisplayPipeline()
    {
        sceneMainCamera = Camera.main;

        GameObject backCamObj = new GameObject("PixelBackbufferClearCamera");
        backCamObj.transform.SetParent(transform, false);
        displayBackbufferCamera = backCamObj.AddComponent<Camera>();
        displayBackbufferCamera.clearFlags = CameraClearFlags.SolidColor;
        displayBackbufferCamera.backgroundColor = Color.black;
        displayBackbufferCamera.cullingMask = 0;
        displayBackbufferCamera.depth = -90;
        displayBackbufferCamera.allowHDR = false;
        displayBackbufferCamera.allowMSAA = false;

        pixelCanvasObj = new GameObject("PixelArtViewport_Canvas");
        pixelCanvasObj.transform.SetParent(transform, false);

        Canvas canvas = pixelCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1;

        GameObject rawObj = new GameObject("PixelRenderViewport");
        rawObj.transform.SetParent(pixelCanvasObj.transform, false);
        RectTransform rawRect = rawObj.AddComponent<RectTransform>();
        rawRect.anchorMin = Vector2.zero;
        rawRect.anchorMax = Vector2.one;
        rawRect.offsetMin = Vector2.zero;
        rawRect.offsetMax = Vector2.zero;

        pixelViewportImage = rawObj.AddComponent<RawImage>();
        pixelViewportImage.color = Color.white;
        pixelViewportImage.raycastTarget = false;

        GameObject scanObj = new GameObject("CRTScanlines");
        scanObj.transform.SetParent(pixelCanvasObj.transform, false);
        RectTransform scanRect = scanObj.AddComponent<RectTransform>();
        scanRect.anchorMin = Vector2.zero;
        scanRect.anchorMax = Vector2.one;
        scanRect.offsetMin = Vector2.zero;
        scanRect.offsetMax = Vector2.zero;

        scanlineOverlayImage = scanObj.AddComponent<RawImage>();
        scanlineTexture = BuildScanlineTexture();
        scanlineOverlayImage.texture = scanlineTexture;
        scanlineOverlayImage.color = new Color(0f, 0f, 0f, crtScanlineOpacity);
        scanlineOverlayImage.raycastTarget = false;
    }

    private static Texture2D BuildScanlineTexture()
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.SetPixel(0, 0, Color.white);
        tex.SetPixel(1, 0, Color.white);
        tex.SetPixel(0, 1, Color.clear);
        tex.SetPixel(1, 1, Color.clear);
        tex.Apply();
        return tex;
    }
}
