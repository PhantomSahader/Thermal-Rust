using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public class LoreDatapad2D : MonoBehaviour
{
    [Header("Registro de Virtropolis")]
    [SerializeField] private string logTitle = "ARCHIVO TR-LOG // LAS CALDERAS";
    [SerializeField] private Sprite logIcon;
    [TextArea(2, 4)]
    [SerializeField] private string[] logLines = new string[]
    {
        "MEMORANDO INTERNO: CIBER-SEC redirigió el 80% del vapor de Las Calderas para refrigerar sus servidores centrales.",
        "Nota al margen de Kael: Si ves un nodo regulador naranja cerca de una fuga, golpéalo para purgar la tubería."
    };
    [SerializeField] private float interactRadius = 5.0f;

    private Transform playerTransform;
    private TextMesh promptText;
    private Transform holoScreen;
    private Light2D padLight;
    private bool alreadyRead;

    private readonly Color unreadGold = new Color(1f, 0.76f, 0.22f, 1f);
    private readonly Color readCyan = new Color(0.24f, 0.90f, 1f, 0.75f);

    private void Awake()
    {
        BuildDatapadVisual();
        BuildPrompt();
    }

    private void Start()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null) playerTransform = pm.transform;
    }

    private void Update()
    {
        if (holoScreen != null)
        {
            holoScreen.localPosition = new Vector3(0f, 2.8f + Mathf.Sin(Time.time * 3.8f) * 0.18f, 0f);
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
                promptText.transform.localPosition = new Vector3(0f, 4.3f + Mathf.Sin(Time.time * 5f) * 0.1f, 0f);
            }
        }

        if (!inRange || busy) return;

        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool interact =
            (kb != null && kb.eKey.wasPressedThisFrame) ||
            (pad != null && (pad.buttonNorth.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame));

        DialogueManagerZZZ dlg = DialogueManagerZZZ.Instance ?? FindFirstObjectByType<DialogueManagerZZZ>();
        if (interact && dlg != null)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.TerminalInteract, 0.75f, 0.04f);
            dlg.StartDialogue(logTitle, logIcon, logLines);

            if (!alreadyRead)
            {
                alreadyRead = true;
                UpdateVisualTint();
                if (PlayerStats2D.Instance != null)
                {
                    PlayerStats2D.Instance.AddThermalEnergy(20f);
                }
            }
        }
    }

    public void ConfigureLog(string title, string[] lines, Sprite icon = null)
    {
        logTitle = title;
        logLines = lines;
        logIcon = icon;
    }

    private void UpdateVisualTint()
    {
        Color c = alreadyRead ? readCyan : unreadGold;
        if (padLight != null) padLight.color = c;
        if (holoScreen != null)
        {
            SpriteRenderer sr = holoScreen.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = c;
        }
    }

    private void BuildDatapadVisual()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        Sprite sq = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        GameObject stand = new GameObject("DatapadStand");
        stand.transform.SetParent(transform, false);
        stand.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        stand.transform.localScale = new Vector3(0.75f, 2.2f, 1f);
        SpriteRenderer sSr = stand.AddComponent<SpriteRenderer>();
        sSr.sprite = sq;
        sSr.color = new Color(0.16f, 0.19f, 0.24f, 1f);
        sSr.sortingOrder = -2;

        GameObject holo = new GameObject("HoloLogPage");
        holo.transform.SetParent(transform, false);
        holo.transform.localPosition = new Vector3(0f, 2.8f, 0f);
        holo.transform.localScale = new Vector3(1.55f, 1.1f, 1f);
        holoScreen = holo.transform;
        SpriteRenderer hSr = holo.AddComponent<SpriteRenderer>();
        hSr.sprite = sq;
        hSr.color = unreadGold;
        hSr.sortingOrder = -1;

        GameObject lObj = new GameObject("DatapadLight2D");
        lObj.transform.SetParent(holo.transform, false);
        padLight = lObj.AddComponent<Light2D>();
        padLight.lightType = Light2D.LightType.Point;
        padLight.pointLightOuterRadius = 5.2f;
        padLight.color = unreadGold;
        padLight.intensity = 1.25f;
    }

    private void BuildPrompt()
    {
        GameObject obj = new GameObject("ReadPrompt");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 4.3f, 0f);

        promptText = obj.AddComponent<TextMesh>();
        promptText.text = "[E] Leer Registro";
        promptText.fontSize = 36;
        promptText.characterSize = 0.11f;
        promptText.fontStyle = FontStyle.Bold;
        promptText.anchor = TextAnchor.MiddleCenter;
        promptText.color = unreadGold;

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 25;

        obj.SetActive(false);
    }
}
