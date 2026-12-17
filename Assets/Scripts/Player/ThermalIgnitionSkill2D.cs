using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public interface IThermalReactiveTarget2D
{
    void OnThermalWeaponHit(float damage, Vector3 hitOrigin, bool isMelee);
}

public class ThermalIgnitionSkill2D : MonoBehaviour
{
    [Header("Onda Nova y Modo Fusión ([Q] / Cruceta Abajo)")]
    [SerializeField] private float energyCost = 60f;
    [SerializeField] private float novaRadius = 12.5f;
    [SerializeField] private float novaDamage = 45f;
    [SerializeField] private float fusionDuration = 8f;
    [SerializeField] private float fusionMeleeDamageMultiplier = 1.3f;

    public bool IsFusionActive { get; private set; }
    public float FusionRemainingNormalized => IsFusionActive ? Mathf.Clamp01(fusionTimer / fusionDuration) : 0f;
    public float EnergyCost => energyCost;
    public float MeleeMultiplier => IsFusionActive ? fusionMeleeDamageMultiplier : 1f;

    public bool CanActivate =>
        !IsFusionActive &&
        playerStats != null &&
        playerStats.CurrentThermalEnergy >= energyCost;

    private PlayerStats2D playerStats;
    private SpriteRenderer playerSprite;
    private Light2D fusionAuraLight;
    private Sprite ringSprite;
    private float fusionTimer;
    private float auraSparkTimer;

    private readonly Color fusionCyan = new Color(0.25f, 0.96f, 1f, 1f);
    private readonly Color fusionGold = new Color(1f, 0.72f, 0.18f, 1f);

    private void Awake()
    {
        playerStats = GetComponent<PlayerStats2D>();
        playerSprite = GetComponent<SpriteRenderer>();
        ringSprite = BuildRingSprite();
        BuildFusionAuraLight();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f) return;

        if (PixelTitleScreen2D.IsTitleVisible ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen))
        {
            return;
        }

        if (playerStats == null) playerStats = GetComponent<PlayerStats2D>();

        var kb = Keyboard.current;
        var pad = Gamepad.current;

        bool activatePressed =
            (kb != null && kb.qKey.wasPressedThisFrame) ||
            (pad != null && pad.dpad.down.wasPressedThisFrame);

        if (activatePressed && CanActivate)
        {
            ActivateFusionNova();
        }

        if (IsFusionActive)
        {
            UpdateActiveFusionState();
        }
    }

    private void ActivateFusionNova()
    {
        if (playerStats == null || !playerStats.TryConsumeThermalEnergy(energyCost)) return;

        IsFusionActive = true;
        fusionTimer = fusionDuration;

        if (fusionAuraLight != null)
        {
            fusionAuraLight.enabled = true;
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.HeavyFinisher, 1f, 0.02f);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalDodge, 0.95f, 0.02f);
        CharacterVoiceSystem2D.PlayVesperFusion();
        ScreenFeedback2D.Shake(0.58f);
        ScreenFeedback2D.Hitstop(0.04f, 0.08f);
        ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.6f, "🔥 ¡SOBRECARGA DE FUSIÓN!", fusionCyan, 1.3f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, fusionCyan, 24, 22f);

        StartCoroutine(AnimateNovaShockwaveRoutine());

        ThermalCombatEnhancer2D.DeflectEnemyProjectilesNear(transform.position, novaRadius + 1.5f, 1f);

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, novaRadius);
        HashSet<GameObject> processed = new HashSet<GameObject>();

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null || col.transform.root == transform.root) continue;

            ThermalEnemyUnit2D unit = col.GetComponentInParent<ThermalEnemyUnit2D>();
            if (unit != null && processed.Add(unit.gameObject))
            {
                bool killed = unit.ApplyPlayerAttack(novaDamage, transform.position, heavyImpact: true);
                playerStats.RegisterCombatHit(novaDamage, isMelee: true, killedTarget: killed);
                continue;
            }

            EnemyPatrol2D patrol = col.GetComponentInParent<EnemyPatrol2D>();
            if (patrol != null && processed.Add(patrol.gameObject))
            {
                patrol.TakeDamage(novaDamage);
                playerStats.RegisterCombatHit(novaDamage, isMelee: true, killedTarget: false);
                continue;
            }

            IThermalReactiveTarget2D reactive = col.GetComponentInParent<IThermalReactiveTarget2D>();
            if (reactive != null)
            {
                GameObject key = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
                if (processed.Add(key))
                {
                    reactive.OnThermalWeaponHit(novaDamage, transform.position, isMelee: true);
                }
            }
        }

        TacticalToastManager2D.UnlockFeat("fusion_nova", "NÚCLEO EN FUSIÓN", "Activaste la Onda Nova de Sobrecarga Térmica [Q]");
    }

    private void UpdateActiveFusionState()
    {
        fusionTimer -= Time.deltaTime;

        if (fusionAuraLight != null)
        {
            fusionAuraLight.intensity = 1.9f + Mathf.Sin(Time.time * 14f) * 0.45f;
            fusionAuraLight.color = Color.Lerp(fusionCyan, fusionGold, Mathf.PingPong(Time.time * 2.5f, 1f));
        }

        auraSparkTimer += Time.deltaTime;
        if (auraSparkTimer >= 0.09f)
        {
            auraSparkTimer = 0f;
            Vector3 offset = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(-3.5f, 2.5f), 0f);
            ScreenFeedback2D.SpawnSparkBurst(transform.position + offset, fusionCyan, 1, 6f);
        }

        if (fusionTimer <= 0f)
        {
            EndFusionState();
        }
    }

    private void EndFusionState()
    {
        IsFusionActive = false;
        fusionTimer = 0f;
        if (fusionAuraLight != null) fusionAuraLight.enabled = false;
    }

    private IEnumerator AnimateNovaShockwaveRoutine()
    {
        GameObject ringObj = new GameObject("ThermalNovaShockwave");
        ringObj.transform.position = transform.position;

        SpriteRenderer sr = ringObj.AddComponent<SpriteRenderer>();
        sr.sprite = ringSprite;
        sr.sortingOrder = (playerSprite != null ? playerSprite.sortingOrder : 0) + 5;
        sr.color = fusionCyan;

        const float duration = 0.36f;
        float t = 0f;
        float endDiameter = novaRadius * 2f;

        while (t < duration && ringObj != null)
        {
            t += Time.deltaTime;
            float p = t / duration;
            float eased = 1f - Mathf.Pow(1f - p, 3f);

            float scale = Mathf.Lerp(1.5f, endDiameter, eased);
            ringObj.transform.localScale = new Vector3(scale, scale, 1f);
            sr.color = new Color(
                Mathf.Lerp(fusionCyan.r, fusionGold.r, p),
                Mathf.Lerp(fusionCyan.g, fusionGold.g, p),
                Mathf.Lerp(fusionCyan.b, fusionGold.b, p),
                1f - p);

            yield return null;
        }

        if (ringObj != null) Destroy(ringObj);
    }

    private void BuildFusionAuraLight()
    {
        GameObject obj = new GameObject("FusionModeAuraLight2D");
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(0f, 0.5f, 0f);

        fusionAuraLight = obj.AddComponent<Light2D>();
        fusionAuraLight.lightType = Light2D.LightType.Point;
        fusionAuraLight.pointLightInnerRadius = 2.0f;
        fusionAuraLight.pointLightOuterRadius = 13f;
        fusionAuraLight.color = fusionCyan;
        fusionAuraLight.intensity = 2.0f;
        fusionAuraLight.enabled = false;
    }

    private static Sprite BuildRingSprite()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxR = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center) / maxR;
                if (d >= 0.72f && d <= 0.98f)
                {
                    float band = 1f - Mathf.Abs(d - 0.85f) / 0.13f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(band)));
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
