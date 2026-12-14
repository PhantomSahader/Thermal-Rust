using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(BoxCollider2D))]
public class ThermalHazard2D : MonoBehaviour
{
    public enum HazardKind
    {
        PeriodicSteamJet,
        MoltenSlagZone
    }

    [Header("Configuración del Peligro")]
    [SerializeField] private HazardKind hazardKind = HazardKind.PeriodicSteamJet;
    [SerializeField] private float damageAmount = 18f;
    [SerializeField] private float launchBounceVelocityY = 23f;

    [Header("Ciclo de Chorro de Vapor (PeriodicSteamJet)")]
    [SerializeField] private float idleDuration = 2.0f;
    [SerializeField] private float warningDuration = 0.85f;
    [SerializeField] private float activeBlastDuration = 1.45f;
    [SerializeField] private float cycleTimeOffset = 0f;
    [SerializeField] private Vector2 jetDirection = Vector2.up;
    [SerializeField] private float jetLength = 9f;

    [Header("Iluminación 2D Opcional")]
    [SerializeField] private Light2D hazardLight;

    private BoxCollider2D hazardCollider;
    private SpriteRenderer jetBeamVisual;
    private Sprite squareSprite;
    private bool isHazardActive = true;
    private float suppressedUntilTime;
    private float puffTimer;
    private Transform playerTransform;

    private void Awake()
    {
        hazardCollider = GetComponent<BoxCollider2D>();
        hazardCollider.isTrigger = true;
        BuildSquareSprite();

        if (hazardLight == null)
        {
            GameObject lightObj = new GameObject("HazardLight2D");
            lightObj.transform.SetParent(transform, false);
            hazardLight = lightObj.AddComponent<Light2D>();
            hazardLight.lightType = Light2D.LightType.Point;
            hazardLight.pointLightOuterRadius = hazardKind == HazardKind.MoltenSlagZone ? 12f : 7.5f;
        }

        if (hazardKind == HazardKind.PeriodicSteamJet)
        {
            BuildSteamJetVisual();
        }
        else
        {
            isHazardActive = true;
            hazardLight.color = new Color(1f, 0.36f, 0.06f, 1f);
            hazardLight.intensity = 1.85f;
        }
    }

    private void Start()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null) playerTransform = pm.transform;

        if (hazardKind == HazardKind.PeriodicSteamJet)
        {
            StartCoroutine(SteamCycleRoutine());
        }
    }

    private void Update()
    {
        if (hazardKind == HazardKind.MoltenSlagZone)
        {
            if (hazardLight != null)
            {
                hazardLight.intensity = 1.65f + Mathf.PerlinNoise(Time.time * 4f, transform.position.x) * 0.65f;
            }

            puffTimer += Time.deltaTime;
            if (puffTimer >= 0.25f)
            {
                puffTimer = 0f;
                SpawnSlagEmber();
            }
        }
        else if (isHazardActive && Time.time >= suppressedUntilTime)
        {
            puffTimer += Time.deltaTime;
            if (puffTimer >= 0.07f)
            {
                puffTimer = 0f;
                SpawnSteamPuff();
            }
        }
        else if (Time.time < suppressedUntilTime)
        {
            if (jetBeamVisual != null && jetBeamVisual.enabled) jetBeamVisual.enabled = false;
            if (hazardLight != null)
            {
                hazardLight.color = new Color(0.22f, 0.92f, 1f, 1f);
                hazardLight.intensity = 0.8f;
            }
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!isHazardActive || Time.time < suppressedUntilTime) return;

        PlayerStats2D stats = other.GetComponentInParent<PlayerStats2D>();
        if (stats != null)
        {
            bool damaged = stats.ApplyDamageFromSource(damageAmount, transform.position);
            if (damaged && hazardKind == HazardKind.MoltenSlagZone)
            {
                Rigidbody2D playerRb = stats.GetComponent<Rigidbody2D>();
                if (playerRb != null && stats.CurrentHealth > 0.01f)
                {
                    playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x * 0.4f, launchBounceVelocityY);
                }
            }
            return;
        }

        PlayerHealth2D legacyHealth = other.GetComponentInParent<PlayerHealth2D>();
        if (legacyHealth != null)
        {
            legacyHealth.TakeDamage(damageAmount);
        }
    }

    public void SuppressTemporarily(float seconds)
    {
        suppressedUntilTime = Mathf.Max(suppressedUntilTime, Time.time + seconds);
        if (jetBeamVisual != null) jetBeamVisual.enabled = false;
    }

    public void ConfigureSteamJet(float idle, float warning, float blast, float offset, Vector2 dir, float length, float dmg = 18f)
    {
        hazardKind = HazardKind.PeriodicSteamJet;
        idleDuration = idle;
        warningDuration = warning;
        activeBlastDuration = blast;
        cycleTimeOffset = offset;
        jetDirection = dir.normalized;
        jetLength = length;
        damageAmount = dmg;

        if (hazardCollider != null)
        {
            Vector2 absDir = new Vector2(Mathf.Abs(jetDirection.x), Mathf.Abs(jetDirection.y));
            Vector2 size = absDir.y >= absDir.x ? new Vector2(2.1f, jetLength) : new Vector2(jetLength, 2.1f);
            hazardCollider.size = size;
            hazardCollider.offset = jetDirection * (jetLength * 0.5f);
        }

        if (jetBeamVisual != null)
        {
            UpdateBeamTransform();
        }
    }

    public void ConfigureMoltenSlag(Vector2 areaSize, float dmg = 22f)
    {
        hazardKind = HazardKind.MoltenSlagZone;
        damageAmount = dmg;
        isHazardActive = true;

        if (hazardCollider == null) hazardCollider = GetComponent<BoxCollider2D>();
        hazardCollider.size = areaSize;
        hazardCollider.offset = Vector2.zero;

        if (hazardLight != null)
        {
            hazardLight.pointLightOuterRadius = Mathf.Max(areaSize.x * 0.65f, 10f);
            hazardLight.color = new Color(1f, 0.36f, 0.06f, 1f);
            hazardLight.intensity = 2.1f;
        }
    }

    private IEnumerator SteamCycleRoutine()
    {
        isHazardActive = false;
        if (jetBeamVisual != null) jetBeamVisual.enabled = false;

        if (cycleTimeOffset > 0f)
        {
            yield return new WaitForSeconds(cycleTimeOffset);
        }

        while (true)
        {
            isHazardActive = false;
            if (jetBeamVisual != null) jetBeamVisual.enabled = false;
            if (hazardLight != null)
            {
                hazardLight.color = new Color(1f, 0.45f, 0.1f, 1f);
                hazardLight.intensity = 0.35f;
            }
            yield return new WaitForSeconds(idleDuration);

            float t = 0f;
            while (t < warningDuration)
            {
                t += Time.deltaTime;
                if (hazardLight != null)
                {
                    hazardLight.color = new Color(1f, 0.25f, 0.08f, 1f);
                    hazardLight.intensity = Mathf.Lerp(0.4f, 1.9f, Mathf.PingPong(t * 10f, 1f));
                }
                yield return null;
            }

            isHazardActive = true;
            if (jetBeamVisual != null) jetBeamVisual.enabled = true;
            if (hazardLight != null)
            {
                hazardLight.color = new Color(1f, 0.62f, 0.22f, 1f);
                hazardLight.intensity = 2.4f;
            }

            if (playerTransform != null && Vector2.Distance(transform.position, playerTransform.position) < 28f)
            {
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.SteamVent, 0.55f, 0.08f);
            }

            yield return new WaitForSeconds(activeBlastDuration);
        }
    }

    private void BuildSteamJetVisual()
    {
        GameObject nozzle = new GameObject("NozzleCap");
        nozzle.transform.SetParent(transform, false);
        nozzle.transform.localScale = new Vector3(2.4f, 0.9f, 1f);
        SpriteRenderer nSr = nozzle.AddComponent<SpriteRenderer>();
        nSr.sprite = squareSprite;
        nSr.color = new Color(0.22f, 0.25f, 0.30f, 1f);
        nSr.sortingOrder = 6;

        GameObject beam = new GameObject("SteamColumnVisual");
        beam.transform.SetParent(transform, false);
        jetBeamVisual = beam.AddComponent<SpriteRenderer>();
        jetBeamVisual.sprite = squareSprite;
        jetBeamVisual.color = new Color(1f, 0.76f, 0.48f, 0.42f);
        jetBeamVisual.sortingOrder = 12;
        jetBeamVisual.enabled = false;

        UpdateBeamTransform();
    }

    private void UpdateBeamTransform()
    {
        if (jetBeamVisual == null) return;

        float angle = Mathf.Atan2(jetDirection.y, jetDirection.x) * Mathf.Rad2Deg - 90f;
        jetBeamVisual.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        jetBeamVisual.transform.localPosition = (Vector3)(jetDirection.normalized * (jetLength * 0.5f));
        jetBeamVisual.transform.localScale = new Vector3(1.85f, jetLength, 1f);
    }

    private void SpawnSteamPuff()
    {
        GameObject puff = new GameObject("SteamPuff");
        puff.transform.position = transform.position + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.3f, 0.3f), 0f);
        float s = Random.Range(0.75f, 1.55f);
        puff.transform.localScale = new Vector3(s, s, 1f);

        SpriteRenderer sr = puff.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.sortingOrder = 15;
        sr.color = new Color(1f, 0.85f, 0.68f, 0.65f);

        Vector2 vel = jetDirection.normalized * (jetLength / 0.34f) + new Vector2(Random.Range(-1.8f, 1.8f), Random.Range(-1.2f, 1.2f));
        StartCoroutine(FadeParticleRoutine(sr, vel, 0.36f, 1.7f));
    }

    private void SpawnSlagEmber()
    {
        if (hazardCollider == null) return;
        float halfW = hazardCollider.size.x * 0.48f;
        GameObject ember = new GameObject("SlagEmber");
        ember.transform.position = transform.position + new Vector3(Random.Range(-halfW, halfW), Random.Range(0f, 0.7f), 0f);
        float s = Random.Range(0.22f, 0.46f);
        ember.transform.localScale = new Vector3(s, s, 1f);

        SpriteRenderer sr = ember.AddComponent<SpriteRenderer>();
        sr.sprite = squareSprite;
        sr.sortingOrder = 15;
        sr.color = new Color(1f, Random.Range(0.35f, 0.75f), 0.1f, 0.9f);

        Vector2 vel = new Vector2(Random.Range(-1.4f, 1.4f), Random.Range(2.4f, 5.6f));
        StartCoroutine(FadeParticleRoutine(sr, vel, 0.9f, 0.5f));
    }

    private static IEnumerator FadeParticleRoutine(SpriteRenderer sr, Vector2 velocity, float duration, float endScaleFactor)
    {
        float t = 0f;
        Color startCol = sr.color;
        Vector3 startScale = sr.transform.localScale;

        while (t < duration && sr != null)
        {
            t += Time.deltaTime;
            float p = t / duration;
            sr.transform.position += (Vector3)(velocity * Time.deltaTime);
            sr.transform.localScale = Vector3.Lerp(startScale, startScale * endScaleFactor, p);
            sr.color = new Color(startCol.r, startCol.g, startCol.b, Mathf.Lerp(startCol.a, 0f, p));
            yield return null;
        }

        if (sr != null) Destroy(sr.gameObject);
    }

    private void BuildSquareSprite()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
    }
}
