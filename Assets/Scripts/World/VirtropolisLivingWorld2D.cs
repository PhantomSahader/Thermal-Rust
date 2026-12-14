using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class VirtropolisLivingWorld2D : MonoBehaviour
{
    private struct NeonSignNode
    {
        public Light2D light;
        public TextMesh textMesh;
        public Color baseColor;
        public float flickerSeed;
    }

    [Header("Tráfico de Trenes Magnéticos de Fondo")]
    [SerializeField] private float minTrainInterval = 13f;
    [SerializeField] private float maxTrainInterval = 21f;
    [SerializeField] private float trainSpeed = 34f;

    private readonly List<NeonSignNode> neonSigns = new List<NeonSignNode>();
    private Texture2D pixelSquareTexture;
    private Texture2D trainCarTexture;
    private Sprite trainCarSprite;
    private Sprite pixelSquare;
    private PlayerMovement2D playerMovement;
    private Camera mainCamera;
    private float nextTrainTime = 3.5f;
    private bool wasPlayerDashing;
    private bool isDestroyed;

    private void Awake()
    {
        isDestroyed = false;
        BuildPixelSprites();
        BuildBackgroundNeonBillboards();
    }

    private void Start()
    {
        playerMovement = FindFirstObjectByType<PlayerMovement2D>();
        mainCamera = Camera.main;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        StopAllCoroutines();
        neonSigns.Clear();
        playerMovement = null;
        mainCamera = null;
        if (pixelSquareTexture != null)
        {
            Destroy(pixelSquareTexture);
            pixelSquareTexture = null;
        }
        if (trainCarTexture != null)
        {
            Destroy(trainCarTexture);
            trainCarTexture = null;
        }
    }

    private void Update()
    {
        if (isDestroyed) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (playerMovement == null) playerMovement = FindFirstObjectByType<PlayerMovement2D>();

        UpdateNeonSignFlicker();
        UpdateMagTrainTraffic();
        CheckPlayerDashEnvironmentalWake();
    }

    private void UpdateNeonSignFlicker()
    {
        for (int i = 0; i < neonSigns.Count; i++)
        {
            NeonSignNode node = neonSigns[i];
            if (node.light == null) continue;

            float noise = Mathf.PerlinNoise(Time.time * 7.5f, node.flickerSeed);
            bool microBlink = noise > 0.86f;
            float factor = microBlink ? 0.32f : Mathf.Lerp(0.85f, 1.2f, noise);

            node.light.intensity = 1.45f * factor;
            if (node.textMesh != null)
            {
                Color c = node.baseColor;
                c.a = microBlink ? 0.35f : 0.92f;
                node.textMesh.color = c;
            }
        }
    }

    private void UpdateMagTrainTraffic()
    {
        if (Time.time < nextTrainTime || mainCamera == null) return;

        nextTrainTime = Time.time + Random.Range(minTrainInterval, maxTrainInterval);
        bool leftToRight = Random.value > 0.4f;
        StartCoroutine(SpawnBackgroundMagTrainRoutine(leftToRight));
    }

    private void CheckPlayerDashEnvironmentalWake()
    {
        if (playerMovement == null) return;

        bool currentlyDashing = playerMovement.IsInvulnerable;
        if (currentlyDashing && !wasPlayerDashing)
        {
            Vector3 wakePos = playerMovement.transform.position + new Vector3(Random.Range(-2f, 2f), Random.Range(1f, 4.5f), 0f);
            StartCoroutine(SpawnReactiveBackgroundSteamPuff(wakePos));
        }
        wasPlayerDashing = currentlyDashing;
    }

    private IEnumerator SpawnBackgroundMagTrainRoutine(bool leftToRight)
    {
        float camX = mainCamera != null ? mainCamera.transform.position.x : 50f;
        float dir = leftToRight ? 1f : -1f;
        float startX = camX - dir * 55f;
        float endX = camX + dir * 70f;
        float railY = 12.2f;

        GameObject trainRoot = new GameObject("Virtropolis_BgMagTrain");
        trainRoot.transform.SetParent(transform, false);
        trainRoot.transform.position = new Vector3(startX, railY, 0f);

        for (int c = 0; c < 4; c++)
        {
            GameObject car = new GameObject($"MagCar_{c}");
            car.transform.SetParent(trainRoot.transform, false);
            car.transform.localPosition = new Vector3(-dir * c * 9.6f, 0f, 0f);
            car.transform.localScale = new Vector3(dir * 1.15f, 1.15f, 1f);

            SpriteRenderer sr = car.AddComponent<SpriteRenderer>();
            sr.sprite = trainCarSprite;
            sr.sortingOrder = -23;
        }

        GameObject headLightObj = new GameObject("TrainHeadlight2D");
        headLightObj.transform.SetParent(trainRoot.transform, false);
        headLightObj.transform.localPosition = new Vector3(dir * 4.5f, 0f, 0f);
        Light2D headLight = headLightObj.AddComponent<Light2D>();
        headLight.lightType = Light2D.LightType.Point;
        headLight.pointLightOuterRadius = 18f;
        headLight.color = new Color(0.32f, 0.92f, 1f, 1f);
        headLight.intensity = 1.15f;

        while (trainRoot != null && ((dir > 0f && trainRoot.transform.position.x < endX) || (dir < 0f && trainRoot.transform.position.x > endX)))
        {
            trainRoot.transform.position += new Vector3(dir * trainSpeed * Time.deltaTime, 0f, 0f);
            yield return null;
        }

        if (trainRoot != null) Destroy(trainRoot);
    }

    private IEnumerator SpawnReactiveBackgroundSteamPuff(Vector3 origin)
    {
        for (int i = 0; i < 6; i++)
        {
            GameObject puff = new GameObject("ReactiveBgSteam");
            puff.transform.position = origin + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-0.5f, 0.5f), 0f);
            float s = Random.Range(0.7f, 1.4f);
            puff.transform.localScale = new Vector3(s, s, 1f);

            SpriteRenderer sr = puff.AddComponent<SpriteRenderer>();
            sr.sprite = pixelSquare;
            sr.sortingOrder = -7;
            sr.color = new Color(0.85f, 0.92f, 1f, 0.28f);

            StartCoroutine(AnimatePuffFade(sr));
            yield return new WaitForSeconds(0.03f);
        }
    }

    private static IEnumerator AnimatePuffFade(SpriteRenderer sr)
    {
        float t = 0f;
        const float life = 0.55f;
        Vector3 startScale = sr.transform.localScale;

        while (t < life && sr != null)
        {
            t += Time.deltaTime;
            float p = t / life;
            sr.transform.position += new Vector3(0f, 4.5f * Time.deltaTime, 0f);
            sr.transform.localScale = startScale * (1f + p * 1.4f);
            Color c = sr.color;
            c.a = Mathf.Lerp(0.28f, 0f, p);
            sr.color = c;
            yield return null;
        }

        if (sr != null) Destroy(sr.gameObject);
    }

    private void BuildBackgroundNeonBillboards()
    {
        Color cyan = new Color(0.24f, 0.95f, 1f, 1f);
        Color orange = new Color(1f, 0.48f, 0.12f, 1f);
        Color crimson = new Color(1f, 0.20f, 0.24f, 1f);

        CreateNeonBillboard(new Vector3(16f, 9.8f, 0f), "VIRTROPOLIS // RED TÉRMICA", cyan, 1.7f);
        CreateNeonBillboard(new Vector3(58f, 13.5f, 0f), "CUOTA DE VAPOR: 99.4%", orange, 4.3f);
        CreateNeonBillboard(new Vector3(124f, 12.0f, 0f), "CIBER-SEC // ZONA VIGILADA", crimson, 8.1f);
        CreateNeonBillboard(new Vector3(197f, 22.2f, 0f), "CONDUCTO DE DATOS ▲", cyan, 12.6f);
        CreateNeonBillboard(new Vector3(269f, 15.0f, 0f), "REACTOR CENTRAL TR-02", orange, 17.9f);
    }

    private void CreateNeonBillboard(Vector3 worldPos, string text, Color neonColor, float seed)
    {
        GameObject board = new GameObject("BgNeonBillboard");
        board.transform.SetParent(transform, false);
        board.transform.position = worldPos;

        GameObject plate = new GameObject("Frame");
        plate.transform.SetParent(board.transform, false);
        plate.transform.localScale = new Vector3(11.5f, 2.3f, 1f);
        SpriteRenderer sr = plate.AddComponent<SpriteRenderer>();
        sr.sprite = pixelSquare;
        sr.color = new Color(0.05f, 0.06f, 0.09f, 0.85f);
        sr.sortingOrder = -15;

        GameObject txtObj = new GameObject("NeonGlyphs");
        txtObj.transform.SetParent(board.transform, false);
        TextMesh tm = txtObj.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 36;
        tm.characterSize = 0.12f;
        tm.fontStyle = FontStyle.Bold;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = neonColor;
        MeshRenderer mr = txtObj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = -14;

        GameObject lObj = new GameObject("NeonGlowLight2D");
        lObj.transform.SetParent(board.transform, false);
        Light2D l = lObj.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.pointLightOuterRadius = 10.5f;
        l.color = neonColor;
        l.intensity = 1.35f;

        neonSigns.Add(new NeonSignNode
        {
            light = l,
            textMesh = tm,
            baseColor = neonColor,
            flickerSeed = seed
        });
    }

    private void BuildPixelSprites()
    {
        pixelSquareTexture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        pixelSquareTexture.filterMode = FilterMode.Point;
        for (int i = 0; i < 16; i++) pixelSquareTexture.SetPixel(i % 4, i / 4, Color.white);
        pixelSquareTexture.Apply();
        pixelSquare = Sprite.Create(pixelSquareTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        const int w = 64;
        const int h = 18;
        trainCarTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        trainCarTexture.filterMode = FilterMode.Point;
        Color hull = new Color(0.11f, 0.13f, 0.18f, 0.95f);
        Color stripe = new Color(0.95f, 0.46f, 0.12f, 1f);
        Color win = new Color(0.28f, 0.94f, 1f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if ((x < 3 || x > w - 4) && (y < 2 || y > h - 3))
                {
                    trainCarTexture.SetPixel(x, y, Color.clear);
                    continue;
                }

                bool isStripe = y == 4 || y == 5;
                bool isWindow = y >= 9 && y <= 13 && (x % 10 >= 3 && x % 10 <= 7) && x > 5 && x < w - 6;
                trainCarTexture.SetPixel(x, y, isWindow ? win : (isStripe ? stripe : hull));
            }
        }
        trainCarTexture.Apply();
        trainCarSprite = Sprite.Create(trainCarTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 8f);
    }
}
