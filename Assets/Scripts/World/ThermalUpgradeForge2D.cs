using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class ThermalUpgradeForge2D : MonoBehaviour
{
    [Header("Estación de Forja Térmica ([E])")]
    [SerializeField] private float interactRadius = 5.4f;

    private Transform playerTransform;
    private TextMesh promptText;
    private Light2D forgeLight;
    private GameObject forgeCanvasObj;
    private bool upgradeUsed;
    private bool menuOpen;

    private readonly Color forgeOrange = new Color(1f, 0.48f, 0.10f, 1f);
    private readonly Color usedCyan = new Color(0.24f, 0.94f, 1f, 1f);

    private void Awake()
    {
        BuildForgeVisual();
        BuildPrompt();
    }

    private void Start()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null) playerTransform = pm.transform;
    }

    private void OnDestroy()
    {
        if (menuOpen)
        {
            Time.timeScale = 1f;
        }
    }

    private void Update()
    {
        if (menuOpen)
        {
            var kbMenu = Keyboard.current;
            var padMenu = Gamepad.current;

            if (kbMenu != null)
            {
                if (kbMenu.digit1Key.wasPressedThisFrame) SelectUpgrade(0);
                else if (kbMenu.digit2Key.wasPressedThisFrame) SelectUpgrade(1);
                else if (kbMenu.digit3Key.wasPressedThisFrame) SelectUpgrade(2);
                else if (kbMenu.escapeKey.wasPressedThisFrame) CloseForgeMenu();
            }

            if (padMenu != null)
            {
                if (padMenu.buttonWest.wasPressedThisFrame) SelectUpgrade(0);
                else if (padMenu.buttonNorth.wasPressedThisFrame) SelectUpgrade(1);
                else if (padMenu.buttonEast.wasPressedThisFrame) SelectUpgrade(2);
            }
            return;
        }

        if (upgradeUsed)
        {
            if (promptText != null && promptText.gameObject.activeSelf) promptText.gameObject.SetActive(false);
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
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen) ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene);

        if (promptText != null)
        {
            promptText.gameObject.SetActive(inRange && !busy);
            if (inRange && !busy)
            {
                promptText.transform.localPosition = new Vector3(0f, 5.2f + Mathf.Sin(Time.time * 5f) * 0.12f, 0f);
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
            OpenForgeMenu();
        }
    }

    private void OpenForgeMenu()
    {
        if (forgeCanvasObj == null) BuildForgeUI();

        menuOpen = true;
        Time.timeScale = 0f;
        if (promptText != null) promptText.gameObject.SetActive(false);
        forgeCanvasObj.SetActive(true);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.TerminalInteract, 0.9f, 0.03f);
    }

    private void CloseForgeMenu()
    {
        menuOpen = false;
        Time.timeScale = 1f;
        if (forgeCanvasObj != null) forgeCanvasObj.SetActive(false);
    }

    private void SelectUpgrade(int index)
    {
        upgradeUsed = true;
        CloseForgeMenu();

        if (forgeLight != null) forgeLight.color = usedCyan;
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 1f, 0.02f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position + Vector3.up * 2.5f, usedCyan, 18, 16f);

        if (PlayerStats2D.Instance != null)
        {
            PlayerStats2D.Instance.ApplyForgeUpgrade(index);
        }
    }

    private void BuildForgeVisual()
    {
        Texture2D tex = new Texture2D(16, 20, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color dark = new Color(0.12f, 0.14f, 0.18f, 1f);
        Color steel = new Color(0.24f, 0.28f, 0.35f, 1f);

        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                bool basePlinth = y < 4;
                bool body = x >= 2 && x <= 13 && y >= 4 && y <= 18;
                bool screen = x >= 4 && x <= 11 && y >= 10 && y <= 15;

                if (screen) tex.SetPixel(x, y, forgeOrange);
                else if (basePlinth) tex.SetPixel(x, y, dark);
                else if (body) tex.SetPixel(x, y, (y % 4 == 0) ? dark : steel);
                else tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();
        Sprite kioskSprite = Sprite.Create(tex, new Rect(0, 0, 16, 20), new Vector2(0.5f, 0f), 4.5f);

        GameObject kiosk = new GameObject("ForgeKioskPixel");
        kiosk.transform.SetParent(transform, false);
        SpriteRenderer sr = kiosk.AddComponent<SpriteRenderer>();
        sr.sprite = kioskSprite;
        sr.sortingOrder = -1;

        GameObject lightObj = new GameObject("ForgeLight2D");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 3.0f, 0f);
        forgeLight = lightObj.AddComponent<Light2D>();
        forgeLight.lightType = Light2D.LightType.Point;
        forgeLight.pointLightOuterRadius = 8f;
        forgeLight.color = forgeOrange;
        forgeLight.intensity = 1.75f;
    }

    private void BuildPrompt()
    {
        GameObject obj = new GameObject("ForgePrompt");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 5.2f, 0f);

        promptText = obj.AddComponent<TextMesh>();
        promptText.text = "[E] FORJA TÉRMICA // MEJORAR";
        promptText.fontSize = 38;
        promptText.characterSize = 0.12f;
        promptText.fontStyle = FontStyle.Bold;
        promptText.anchor = TextAnchor.MiddleCenter;
        promptText.color = forgeOrange;

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 26;
        obj.SetActive(false);
    }

    private void BuildForgeUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        forgeCanvasObj = new GameObject("ThermalForge_Canvas");
        forgeCanvasObj.transform.SetParent(transform, false);

        Canvas canvas = forgeCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 135;

        CanvasScaler scaler = forgeCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        forgeCanvasObj.AddComponent<GraphicRaycaster>();

        RectTransform panel = CreateBlock(forgeCanvasObj.transform, new Vector2(0.14f, 0.22f), new Vector2(0.86f, 0.78f), new Color(0.05f, 0.06f, 0.09f, 0.97f));
        CreateBlock(panel, new Vector2(0f, 0.98f), new Vector2(1f, 1f), forgeOrange);

        Text title = CreateLabel(panel, "FORJA TÉRMICA TR-07 // SELECCIONA UN MÓDULO DE COMBATE", font, 28, FontStyle.Bold, TextAnchor.MiddleCenter, forgeOrange);
        SetAnchors(title.rectTransform, new Vector2(0.04f, 0.82f), new Vector2(0.96f, 0.95f));

        CreateUpgradeCard(
            panel,
            font,
            new Vector2(0.04f, 0.14f),
            new Vector2(0.32f, 0.77f),
            "[1] FILO DE MAGMA",
            "▪ +30% Daño permanente en Hoja Térmica\n▪ Recarga inmediata de +40 Energía",
            forgeOrange,
            () => SelectUpgrade(0));

        CreateUpgradeCard(
            panel,
            font,
            new Vector2(0.36f, 0.14f),
            new Vector2(0.64f, 0.77f),
            "[2] CONDENSADOR TURBO",
            "▪ +45% Regeneración de Energía Térmica\n▪ Carga al 100% lista para Modo Fusión [Q]",
            usedCyan,
            () => SelectUpgrade(1));

        CreateUpgradeCard(
            panel,
            font,
            new Vector2(0.68f, 0.14f),
            new Vector2(0.96f, 0.77f),
            "[3] CORAZA REACTIVA",
            "▪ +35 HP Máximos y curación inmediata\n▪ Descarga eléctrica al hacer Evasión Térmica",
            new Color(0.28f, 0.95f, 0.56f, 1f),
            () => SelectUpgrade(2));
    }

    private static void CreateUpgradeCard(Transform parent, Font font, Vector2 min, Vector2 max, string title, string desc, Color accent, UnityAction onClick)
    {
        RectTransform card = CreateBlock(parent, min, max, new Color(0.10f, 0.12f, 0.17f, 1f));
        CreateBlock(card, new Vector2(0f, 0.96f), new Vector2(1f, 1f), accent);

        Button btn = card.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        Text t = CreateLabel(card, title, font, 22, FontStyle.Bold, TextAnchor.MiddleCenter, accent);
        SetAnchors(t.rectTransform, new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.92f));

        Text body = CreateLabel(card, desc, font, 18, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.88f, 0.91f, 0.96f, 1f));
        body.lineSpacing = 1.3f;
        SetAnchors(body.rectTransform, new Vector2(0.08f, 0.24f), new Vector2(0.92f, 0.66f));

        Text prompt = CreateLabel(card, "INSTALAR MÓDULO ▸", font, 17, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        SetAnchors(prompt.rectTransform, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.20f));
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
