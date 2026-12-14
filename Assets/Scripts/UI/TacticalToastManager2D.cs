using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TacticalToastManager2D : MonoBehaviour
{
    public static TacticalToastManager2D Instance { get; private set; }

    private struct ToastEntry
    {
        public string title;
        public string description;
    }

    private readonly HashSet<string> unlockedIds = new HashSet<string>();
    private readonly Queue<ToastEntry> pendingQueue = new Queue<ToastEntry>();

    private CanvasGroup toastGroup;
    private RectTransform toastRect;
    private Text toastTitleText;
    private Text toastBodyText;
    private bool isShowingToast;
    private bool isDestroyed;
    private static bool applicationQuitting;

    private const string BestScoreKey = "ThermalRust_S02_BestScore";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        applicationQuitting = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject.GetComponents<Component>().Length <= 2 ? (Object)gameObject : this);
            return;
        }
        applicationQuitting = false;
        isDestroyed = false;
        Instance = this;
        BuildToastUI();
    }

    private void OnApplicationQuit()
    {
        applicationQuitting = true;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        isShowingToast = false;
        StopAllCoroutines();
        pendingQueue.Clear();
        toastGroup = null;
        toastRect = null;
        toastTitleText = null;
        toastBodyText = null;
        if (Instance == this) Instance = null;
    }

    public static void EnsureInstance()
    {
        if (applicationQuitting || !Application.isPlaying) return;
        if (Instance != null) return;
        Instance = FindFirstObjectByType<TacticalToastManager2D>();
        if (Instance == null)
        {
            GameObject obj = new GameObject("TacticalToast_Manager");
            Instance = obj.AddComponent<TacticalToastManager2D>();
        }
    }

    public static void UnlockFeat(string featId, string title, string description)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.EnqueueFeatInternal(featId, title, description);
        }
    }

    public static int RecordAndGetBestScore(int currentScore)
    {
        int best = PlayerPrefs.GetInt(BestScoreKey, 0);
        if (currentScore > best)
        {
            best = currentScore;
            PlayerPrefs.SetInt(BestScoreKey, best);
            PlayerPrefs.Save();
        }
        return best;
    }

    private void EnqueueFeatInternal(string featId, string title, string description)
    {
        if (string.IsNullOrEmpty(featId) || !unlockedIds.Add(featId)) return;

        pendingQueue.Enqueue(new ToastEntry
        {
            title = title.ToUpper(),
            description = description
        });

        if (!isShowingToast)
        {
            StartCoroutine(ProcessQueueRoutine());
        }
    }

    private IEnumerator ProcessQueueRoutine()
    {
        isShowingToast = true;

        while (pendingQueue.Count > 0 && !isDestroyed && !applicationQuitting)
        {
            if (toastGroup == null || toastRect == null) yield break;

            ToastEntry next = pendingQueue.Dequeue();
            if (toastTitleText != null) toastTitleText.text = $"★ LOGRO TÁCTICO // {next.title}";
            if (toastBodyText != null) toastBodyText.text = next.description;

            toastGroup.gameObject.SetActive(true);
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.72f, 0.02f);

            float t = 0f;
            const float slideIn = 0.28f;
            while (t < slideIn && !isDestroyed && toastGroup != null && toastRect != null)
            {
                t += Time.unscaledDeltaTime;
                float p = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / slideIn), 3f);
                toastGroup.alpha = p;
                toastRect.anchoredPosition = new Vector2(Mathf.Lerp(80f, 0f, p), 0f);
                yield return null;
            }

            if (isDestroyed || toastGroup == null || toastRect == null) yield break;

            toastGroup.alpha = 1f;
            toastRect.anchoredPosition = Vector2.zero;

            yield return new WaitForSecondsRealtime(2.5f);
            if (isDestroyed || toastGroup == null || toastRect == null) yield break;

            t = 0f;
            const float slideOut = 0.25f;
            while (t < slideOut && !isDestroyed && toastGroup != null && toastRect != null)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / slideOut);
                toastGroup.alpha = 1f - p;
                toastRect.anchoredPosition = new Vector2(Mathf.Lerp(0f, 60f, p), 0f);
                yield return null;
            }

            if (toastGroup != null)
            {
                toastGroup.alpha = 0f;
                toastGroup.gameObject.SetActive(false);
            }
            yield return new WaitForSecondsRealtime(0.12f);
        }

        isShowingToast = false;
    }

    private void BuildToastUI()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Color cyan = new Color(0.22f, 0.94f, 1f, 1f);
        Color darkBg = new Color(0.06f, 0.08f, 0.11f, 0.94f);

        GameObject canvasObj = new GameObject("TacticalToast_Canvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject card = new GameObject("FeatToastCard");
        card.transform.SetParent(canvasObj.transform, false);
        toastRect = card.AddComponent<RectTransform>();
        toastRect.anchorMin = new Vector2(0.68f, 0.07f);
        toastRect.anchorMax = new Vector2(0.978f, 0.155f);
        toastRect.offsetMin = Vector2.zero;
        toastRect.offsetMax = Vector2.zero;

        toastGroup = card.AddComponent<CanvasGroup>();
        toastGroup.interactable = false;
        toastGroup.blocksRaycasts = false;
        toastGroup.alpha = 0f;

        Image bg = card.AddComponent<Image>();
        bg.color = darkBg;
        bg.raycastTarget = false;

        GameObject border = new GameObject("CyanBorder");
        border.transform.SetParent(card.transform, false);
        RectTransform bRect = border.AddComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0f, 0f);
        bRect.anchorMax = new Vector2(0.015f, 1f);
        bRect.offsetMin = Vector2.zero;
        bRect.offsetMax = Vector2.zero;
        Image bImg = border.AddComponent<Image>();
        bImg.color = cyan;
        bImg.raycastTarget = false;

        toastTitleText = CreateText(card.transform, font, 16, FontStyle.Bold, cyan, new Vector2(0.04f, 0.54f), new Vector2(0.96f, 0.90f));
        toastBodyText = CreateText(card.transform, font, 15, FontStyle.Normal, new Color(0.88f, 0.91f, 0.96f, 1f), new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.52f));

        card.SetActive(false);
    }

    private static Text CreateText(Transform parent, Font font, int size, FontStyle style, Color col, Vector2 min, Vector2 max)
    {
        GameObject obj = new GameObject("Label");
        obj.transform.SetParent(parent, false);
        RectTransform r = obj.AddComponent<RectTransform>();
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        Text t = obj.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAnchor.MiddleLeft;
        t.color = col;
        t.raycastTarget = false;
        return t;
    }
}
