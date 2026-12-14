using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class ThermalContractTerminal2D : MonoBehaviour
{
    [Header("Terminal Opcional de Contratos ([E])")]
    [SerializeField] private float interactRadius = 5.2f;

    private Transform playerTransform;
    private TextMesh promptLabel;
    private GameObject contractCanvas;
    private bool menuOpen;

    private readonly Color neonViolet = new Color(0.75f, 0.36f, 1f, 1f);
    private readonly Color electricCyan = new Color(0.24f, 0.96f, 1f, 1f);
    private readonly Color dangerCrimson = new Color(1f, 0.24f, 0.22f, 1f);

    private void Awake()
    {
        BuildTerminalVisual();
        BuildPrompt();
    }

    private void Start()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null) playerTransform = pm.transform;
    }

    private void OnDestroy()
    {
        if (menuOpen) Time.timeScale = 1f;
    }

    private void Update()
    {
        if (menuOpen)
        {
            var kbMenu = Keyboard.current;
            if (kbMenu != null)
            {
                if (kbMenu.digit1Key.wasPressedThisFrame) ChooseContract(1);
                else if (kbMenu.digit2Key.wasPressedThisFrame) ChooseContract(2);
                else if (kbMenu.digit3Key.wasPressedThisFrame || kbMenu.escapeKey.wasPressedThisFrame) ChooseContract(0);
            }
            return;
        }

        if (playerTransform == null)
        {
            PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
            if (pm != null) playerTransform = pm.transform;
            if (playerTransform == null) return;
        }

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        bool inRange = dist <= interactRadius;
        bool busy =
            Time.timeScale <= 0.001f ||
            PixelTitleScreen2D.IsTitleVisible ||
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen) ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene);

        if (promptLabel != null)
        {
            promptLabel.gameObject.SetActive(inRange && !busy);
            if (inRange && !busy)
            {
                promptLabel.transform.localPosition = new Vector3(0f, 4.8f + Mathf.Sin(Time.time * 5f) * 0.1f, 0f);
            }
        }

        if (!inRange || busy) return;

        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool interact =
            (kb != null && kb.eKey.wasPressedThisFrame) ||
            (pad != null && (pad.buttonNorth.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame));

        if (interact)
        {
            OpenContractSelector();
        }
    }

    private void OpenContractSelector()
    {
        if (contractCanvas == null) BuildContractUI();
        menuOpen = true;
        Time.timeScale = 0f;
        if (promptLabel != null) promptLabel.gameObject.SetActive(false);
        contractCanvas.SetActive(true);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.TerminalInteract, 0.85f, 0.04f);
    }

    private void ChooseContract(int contractId)
    {
        menuOpen = false;
        Time.timeScale = 1f;
        if (contractCanvas != null) contractCanvas.SetActive(false);

        if (contractId > 0 && PlayerStats2D.Instance != null)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.95f, 0.03f);
            PlayerStats2D.Instance.ApplyMercenaryContract(contractId);
        }
    }

    private void BuildTerminalVisual()
    {
        Texture2D tex = new Texture2D(12, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color dark = new Color(0.11f, 0.12f, 0.17f, 1f);
        Color screen = neonViolet;

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 12; x++)
            {
                bool stand = x >= 3 && x <= 8 && y < 9;
                bool monitor = x >= 1 && x <= 10 && y >= 9 && y <= 15;
                bool glow = x >= 2 && x <= 9 && y >= 10 && y <= 14;
                if (glow) tex.SetPixel(x, y, screen);
                else if (stand || monitor) tex.SetPixel(x, y, dark);
                else tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();
        Sprite spr = Sprite.Create(tex, new Rect(0, 0, 12, 16), new Vector2(0.5f, 0f), 4.2f);

        GameObject kiosk = new GameObject("ContractHoloStand");
        kiosk.transform.SetParent(transform, false);
        SpriteRenderer sr = kiosk.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        sr.sortingOrder = -1;

        GameObject lObj = new GameObject("ContractLight2D");
        lObj.transform.SetParent(transform, false);
        lObj.transform.localPosition = new Vector3(0f, 3.0f, 0f);
        Light2D l = lObj.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.pointLightOuterRadius = 6.8f;
        l.color = neonViolet;
        l.intensity = 1.55f;
    }

    private void BuildPrompt()
    {
        GameObject obj = new GameObject("ContractPrompt");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 4.8f, 0f);
        promptLabel = obj.AddComponent<TextMesh>();
        promptLabel.text = "[E] CONTRATOS DE INCURSIÓN (OPCIONAL)";
        promptLabel.fontSize = 34;
        promptLabel.characterSize = 0.11f;
        promptLabel.fontStyle = FontStyle.Bold;
        promptLabel.anchor = TextAnchor.MiddleCenter;
        promptLabel.color = neonViolet;
        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 25;
        obj.SetActive(false);
    }

    private void BuildContractUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        contractCanvas = new GameObject("ContractSelector_Canvas");
        contractCanvas.transform.SetParent(transform, false);

        Canvas c = contractCanvas.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 136;

        CanvasScaler sc = contractCanvas.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        contractCanvas.AddComponent<GraphicRaycaster>();

        RectTransform panel = CreateBlock(contractCanvas.transform, new Vector2(0.16f, 0.22f), new Vector2(0.84f, 0.78f), new Color(0.05f, 0.06f, 0.10f, 0.97f));
        CreateBlock(panel, new Vector2(0f, 0.98f), new Vector2(1f, 1f), neonViolet);

        Text title = CreateLabel(panel, "RED CLANDESTINA DE KAEL // MODIFICADORES OPCIONALES DE DEMO", font, 26, FontStyle.Bold, TextAnchor.MiddleCenter, neonViolet);
        SetAnchors(title.rectTransform, new Vector2(0.04f, 0.82f), new Vector2(0.96f, 0.95f));

        CreateCard(panel, font, new Vector2(0.04f, 0.14f), new Vector2(0.32f, 0.77f),
            "[1] VELOCISTA DE FUSIÓN",
            "▪ +24% Velocidad de movimiento\n▪ Regeneración de Energía x1.8\n▪ Puntos x1.25 (Ideal Speedrun)",
            electricCyan, () => ChooseContract(1));

        CreateCard(panel, font, new Vector2(0.36f, 0.14f), new Vector2(0.64f, 0.77f),
            "[2] HOJA DE CRISTAL",
            "▪ DOBLE DAÑO (x2.0) en Hoja Térmica\n▪ DOBLE PUNTUACIÓN (x2.0)\n▪ Riesgo: +60% daño recibido",
            dangerCrimson, () => ChooseContract(2));

        CreateCard(panel, font, new Vector2(0.68f, 0.14f), new Vector2(0.96f, 0.77f),
            "[3 / ESC] MODO ESTÁNDAR",
            "▪ Equilibrio táctico original\n▪ Sin penalizaciones ni riesgo extra\n▪ Cerrar terminal",
            new Color(0.75f, 0.80f, 0.88f, 1f), () => ChooseContract(0));
    }

    private static void CreateCard(Transform parent, Font font, Vector2 min, Vector2 max, string title, string body, Color accent, UnityAction onClick)
    {
        RectTransform card = CreateBlock(parent, min, max, new Color(0.10f, 0.12f, 0.17f, 1f));
        CreateBlock(card, new Vector2(0f, 0.96f), new Vector2(1f, 1f), accent);
        card.gameObject.AddComponent<Button>().onClick.AddListener(onClick);

        Text t = CreateLabel(card, title, font, 21, FontStyle.Bold, TextAnchor.MiddleCenter, accent);
        SetAnchors(t.rectTransform, new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.92f));

        Text desc = CreateLabel(card, body, font, 17, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.88f, 0.91f, 0.96f, 1f));
        desc.lineSpacing = 1.3f;
        SetAnchors(desc.rectTransform, new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.66f));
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

    private static void SetAnchors(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
