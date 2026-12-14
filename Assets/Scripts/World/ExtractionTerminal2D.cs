using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
public class ExtractionTerminal2D : MonoBehaviour
{
    [Header("Configuración de Extracción")]
    [SerializeField] private bool requireAllEnemiesDefeated = false;
    [SerializeField] private string levelTitle = "SECTOR 02: LAS CALDERAS — DESPEJADO";
    [SerializeField] private string subtitleText = "THERMAL RUST: VIRTROPOLIS PROTOCOL // FIN DE LA DEMO";

    [Header("Outro Cinematográfico Opcional (CutsceneDirector2D)")]
    [Tooltip("Si está activo y existe CutsceneDirector2D en la escena, dispara barras negras, sobrecarga de luz y fundido a negro suave antes del panel final.")]
    [SerializeField] private bool playCinematicOutro = true;
    [SerializeField] private CutsceneDirector2D cutsceneDirector;
    [SerializeField] private Light2D[] outroOverloadLights;
    [SerializeField] private Transform customOutroCameraFocus;

    private SpriteRenderer spriteRenderer;
    private bool isActivated;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;
    }

    private void Update()
    {
        if (isActivated) return;

        // Pulso luminoso entre cian táctico y naranja térmico
        float pulse = (Mathf.Sin(Time.time * 3.5f) + 1f) * 0.5f;
        spriteRenderer.color = Color.Lerp(
            new Color(0.11f, 0.91f, 1f, 1f),
            new Color(1f, 0.42f, 0.1f, 1f),
            pulse
        );
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isActivated) return;
        if (!other.CompareTag("Player") && other.GetComponent<PlayerCombat2D>() == null) return;

        if (requireAllEnemiesDefeated &&
            (FindObjectsByType<EnemyPatrol2D>(FindObjectsSortMode.None).Length > 0 ||
             FindObjectsByType<ThermalEnemyUnit2D>(FindObjectsSortMode.None).Length > 0))
        {
            StartCoroutine(LockedFlashRoutine());
            return;
        }

        isActivated = true;
        StartCoroutine(CompleteDemoRoutine(other.gameObject));
    }

    private IEnumerator LockedFlashRoutine()
    {
        spriteRenderer.color = Color.red;
        yield return new WaitForSeconds(0.25f);
    }

    private IEnumerator CompleteDemoRoutine(GameObject player)
    {
        spriteRenderer.color = Color.white;

        PlayerStats2D stats = player.GetComponent<PlayerStats2D>();
        if (stats != null)
        {
            stats.CompleteMission();
        }

        Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.simulated = false;
        }

        CutsceneDirector2D director = cutsceneDirector != null
            ? cutsceneDirector
            : (CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>());

        if (playCinematicOutro && director != null)
        {
            if (ThermalAudioSFX2D.Instance != null)
            {
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.CoreOverload, 0.95f, 0.01f);
            }

            Transform focus = customOutroCameraFocus != null ? customOutroCameraFocus : transform;
            bool outroFinished = false;
            director.PlayOutro(() => outroFinished = true, outroOverloadLights, focus);

            while (!outroFinished)
            {
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(0.35f);
        }

        BuildEndDemoOverlay();
    }

    private void BuildEndDemoOverlay()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }

        GameObject canvasObj = new GameObject("DemoCompleteCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 130;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObj.AddComponent<GraphicRaycaster>();

        // Fondo oscuro semitransparente
        GameObject bgObj = new GameObject("Backdrop");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bg = bgObj.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.06f, 0.08f, 0.92f);
        RectTransform bgRect = bg.rectTransform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        // Marco central industrial
        GameObject panelObj = new GameObject("CenterPanel");
        panelObj.transform.SetParent(bgObj.transform, false);
        Image panelImg = panelObj.AddComponent<Image>();
        panelImg.color = new Color(0.11f, 0.13f, 0.17f, 1f);
        RectTransform panelRect = panelImg.rectTransform;
        panelRect.sizeDelta = new Vector2(960f, 440f);

        Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Título principal
        CreateLabel(panelObj.transform, defaultFont, levelTitle, 40, new Color(1f, 0.45f, 0.12f, 1f), new Vector2(0f, 110f), new Vector2(880f, 70f));

        // Subtítulo
        CreateLabel(panelObj.transform, defaultFont, subtitleText, 24, new Color(0.18f, 0.92f, 1f, 1f), new Vector2(0f, 40f), new Vector2(880f, 50f));

        // Botón Reiniciar
        CreateButton(panelObj.transform, defaultFont, "REINICIAR NIVEL", new Color(1f, 0.42f, 0.1f, 1f), new Vector2(-170f, -95f), () =>
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        });

        // Botón Salir
        CreateButton(panelObj.transform, defaultFont, "SALIR", new Color(0.22f, 0.26f, 0.33f, 1f), new Vector2(170f, -95f), () =>
        {
            Application.Quit();
        });
    }

    private void CreateLabel(Transform parent, Font font, string content, int fontSize, Color color, Vector2 anchoredPos, Vector2 size)
    {
        GameObject textObj = new GameObject("Label");
        textObj.transform.SetParent(parent, false);
        Text txt = textObj.AddComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = color;

        RectTransform rect = txt.rectTransform;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
    }

    private void CreateButton(Transform parent, Font font, string label, Color bgColor, Vector2 anchoredPos, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(label);
        btnObj.transform.SetParent(parent, false);
        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        RectTransform rect = img.rectTransform;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(280f, 68f);

        CreateLabel(btnObj.transform, font, label, 22, Color.white, Vector2.zero, new Vector2(260f, 55f));
    }
}