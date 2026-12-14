using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(CircleCollider2D))]
public class HackableLaserTurret2D : MonoBehaviour, IThermalReactiveTarget2D
{
    [Header("Torreta Láser Hackeable CIBER-SEC")]
    [SerializeField] private float detectionRange = 23f;
    [SerializeField] private float hackInteractRadius = 5.6f;
    [SerializeField] private float fireCooldown = 2.1f;
    [SerializeField] private float alliedFireCooldown = 0.85f;
    [SerializeField] private float alliedDuration = 16f;
    [SerializeField] private float shortcutDamageThreshold = 22f;

    private Transform barrelPivot;
    private SpriteRenderer coreEyeRenderer;
    private LineRenderer laserSight;
    private Light2D turretLight;
    private TextMesh hackPrompt;
    private Sprite pixelOrbSprite;

    private Transform playerTransform;
    private LayerMask groundMask;
    private float accumulatedHackDamage;
    private float nextFireTime;
    private float alliedRemainingTime;
    private bool isHackedAlly;
    private bool isFiring;

    private readonly Color hostileRed = new Color(1f, 0.16f, 0.14f, 1f);
    private readonly Color alliedCyan = new Color(0.24f, 0.96f, 1f, 1f);

    private void Awake()
    {
        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.radius = 1.45f;

        int mask = LayerMask.GetMask("Ground");
        groundMask = mask != 0 ? mask : (LayerMask)(1 << 6);

        BuildTurretPixelVisual();
    }

    private void Start()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null) playerTransform = pm.transform;
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f) return;

        bool narrativeBusy =
            PixelTitleScreen2D.IsTitleVisible ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen);

        if (narrativeBusy)
        {
            if (laserSight != null) laserSight.enabled = false;
            if (hackPrompt != null) hackPrompt.gameObject.SetActive(false);
            return;
        }

        if (playerTransform == null)
        {
            PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
            if (pm != null) playerTransform = pm.transform;
        }

        if (isHackedAlly)
        {
            UpdateAlliedState();
        }
        else
        {
            UpdateHostileState();
        }
    }

    public void OnThermalWeaponHit(float damage, Vector3 hitOrigin, bool isMelee)
    {
        if (isHackedAlly) return;

        accumulatedHackDamage += damage;
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyHit, 0.8f, 0.08f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, alliedCyan, 10, 12f);

        if (accumulatedHackDamage >= shortcutDamageThreshold)
        {
            ConvertToHackedAlly("⚡ ¡CORTOCIRCUITO IFF! TORRETA ALIADA");
        }
    }

    private void UpdateHostileState()
    {
        if (playerTransform == null) return;

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        bool canHackManually = dist <= hackInteractRadius;

        if (hackPrompt != null)
        {
            hackPrompt.gameObject.SetActive(canHackManually);
            if (canHackManually)
            {
                hackPrompt.transform.localPosition = new Vector3(0f, 3.0f + Mathf.Sin(Time.time * 5f) * 0.1f, 0f);
            }
        }

        if (canHackManually)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool hackPressed =
                (kb != null && kb.eKey.wasPressedThisFrame) ||
                (pad != null && (pad.buttonNorth.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame));

            if (hackPressed)
            {
                ConvertToHackedAlly("💻 ¡TORRETA PIRATEADA! FUEGO DE COBERTURA");
                return;
            }
        }

        if (dist <= detectionRange)
        {
            AimBarrelAndLaser(playerTransform.position, hostileRed);
            if (!isFiring && Time.time >= nextFireTime)
            {
                StartCoroutine(FireHostileLaserShotRoutine());
            }
        }
        else if (laserSight != null)
        {
            laserSight.enabled = false;
        }
    }

    private void UpdateAlliedState()
    {
        alliedRemainingTime -= Time.deltaTime;
        if (alliedRemainingTime <= 0f)
        {
            SelfDestructAfterService();
            return;
        }

        EnemyPatrol2D targetEnemy = FindNearestEnemy(detectionRange + 5f);
        if (targetEnemy != null)
        {
            AimBarrelAndLaser(targetEnemy.transform.position, alliedCyan);
            if (!isFiring && Time.time >= nextFireTime)
            {
                StartCoroutine(FireAlliedShotRoutine(targetEnemy));
            }
        }
        else if (laserSight != null)
        {
            laserSight.enabled = false;
        }
    }

    private void ConvertToHackedAlly(string bannerMessage)
    {
        if (isHackedAlly) return;
        isHackedAlly = true;
        isFiring = false;
        alliedRemainingTime = alliedDuration;
        nextFireTime = Time.time + 0.35f;

        if (hackPrompt != null) hackPrompt.gameObject.SetActive(false);
        if (coreEyeRenderer != null) coreEyeRenderer.color = alliedCyan;
        if (turretLight != null)
        {
            turretLight.color = alliedCyan;
            turretLight.intensity = 2.1f;
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.95f, 0.03f);
        ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 2.6f, bannerMessage, alliedCyan, 1.1f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, alliedCyan, 16, 15f);
        TacticalToastManager2D.UnlockFeat("turret_hack", "GUERRA ELECTRÓNICA", "Reprogramaste una torreta láser de CIBER-SEC a tu favor");
    }

    private IEnumerator FireHostileLaserShotRoutine()
    {
        isFiring = true;
        if (laserSight != null)
        {
            laserSight.startWidth = 0.18f;
            laserSight.endWidth = 0.18f;
        }

        yield return new WaitForSeconds(0.34f);

        if (laserSight != null)
        {
            laserSight.startWidth = 0.07f;
            laserSight.endWidth = 0.04f;
        }

        if (!isHackedAlly && playerTransform != null)
        {
            Vector2 dir = ((Vector2)(playerTransform.position - transform.position)).normalized;
            GameObject orb = new GameObject("TurretHostileBolt");
            orb.transform.position = transform.position + (Vector3)(dir * 1.4f);
            orb.transform.localScale = Vector3.one * 0.85f;
            SpriteRenderer sr = orb.AddComponent<SpriteRenderer>();
            sr.sprite = pixelOrbSprite;
            sr.color = hostileRed;
            sr.sortingOrder = 19;

            EnemyProjectileMover mover = orb.AddComponent<EnemyProjectileMover>();
            mover.Initialize(dir, 24f, 14f, groundMask);
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, 0.65f, 0.1f);
        }

        nextFireTime = Time.time + fireCooldown;
        isFiring = false;
    }

    private IEnumerator FireAlliedShotRoutine(EnemyPatrol2D target)
    {
        isFiring = true;
        yield return new WaitForSeconds(0.12f);

        if (target != null && !target.IsDead)
        {
            Vector2 dir = ((Vector2)(target.transform.position - transform.position)).normalized;
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, 0.7f, 0.12f);

            // Disparo aliado directo mediante proyectil desviado teledirigido
            GameObject orb = new GameObject("TurretAlliedBolt");
            orb.transform.position = transform.position + (Vector3)(dir * 1.4f);
            orb.transform.localScale = Vector3.one * 0.8f;
            SpriteRenderer sr = orb.AddComponent<SpriteRenderer>();
            sr.sprite = pixelOrbSprite;
            sr.color = alliedCyan;
            sr.sortingOrder = 20;

            EnemyProjectileMover mover = orb.AddComponent<EnemyProjectileMover>();
            mover.Initialize(-dir, 18f, 10f, groundMask);
            mover.TryDeflect(transform.position, Mathf.Sign(dir.x));
        }

        nextFireTime = Time.time + alliedFireCooldown;
        isFiring = false;
    }

    private void AimBarrelAndLaser(Vector3 targetPos, Color laserColor)
    {
        Vector2 delta = targetPos - transform.position;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        if (barrelPivot != null)
        {
            barrelPivot.rotation = Quaternion.Lerp(barrelPivot.rotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 12f);
        }

        if (laserSight != null)
        {
            laserSight.enabled = true;
            laserSight.startColor = laserColor;
            laserSight.endColor = new Color(laserColor.r, laserColor.g, laserColor.b, 0.25f);
            laserSight.SetPosition(0, transform.position);

            RaycastHit2D wallHit = Physics2D.Raycast(transform.position, delta.normalized, delta.magnitude, groundMask);
            Vector3 endPoint = wallHit.collider != null ? (Vector3)wallHit.point : targetPos;
            laserSight.SetPosition(1, endPoint);
        }
    }

    private EnemyPatrol2D FindNearestEnemy(float maxDist)
    {
        EnemyPatrol2D[] enemies = FindObjectsByType<EnemyPatrol2D>(FindObjectsSortMode.None);
        EnemyPatrol2D best = null;
        float bestD = maxDist;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyPatrol2D e = enemies[i];
            if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
            float d = Vector2.Distance(transform.position, e.transform.position);
            if (d < bestD)
            {
                bestD = d;
                best = e;
            }
        }
        return best;
    }

    private void SelfDestructAfterService()
    {
        PixelArtSpriteFactory2D.SpawnPixelExplosion(transform.position, 1.7f, alliedCyan);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyDestroyed, 0.7f, 0.08f);

        for (int i = 0; i < 3; i++)
        {
            Vector3 off = new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(-0.5f, 1.2f), 0f);
            ThermalPickup2D.SpawnRuntimePickup(transform.position + off, ThermalPickup2D.PickupKind.ScrapGear, 1f);
        }

        Destroy(gameObject);
    }

    private void BuildTurretPixelVisual()
    {
        Texture2D pxTex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        pxTex.filterMode = FilterMode.Point;
        Color steel = new Color(0.22f, 0.26f, 0.33f, 1f);
        Color dark = new Color(0.11f, 0.13f, 0.17f, 1f);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f));
                if (d <= 7.2f)
                {
                    pxTex.SetPixel(x, y, d > 5.8f ? dark : steel);
                }
                else
                {
                    pxTex.SetPixel(x, y, Color.clear);
                }
            }
        }
        pxTex.Apply();
        Sprite domeSpr = Sprite.Create(pxTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 7f);

        Texture2D flat = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        flat.filterMode = FilterMode.Point;
        for (int i = 0; i < 64; i++) flat.SetPixel(i % 8, i / 8, Color.white);
        flat.Apply();
        pixelOrbSprite = Sprite.Create(flat, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 10f);

        GameObject dome = new GameObject("TurretHousing");
        dome.transform.SetParent(transform, false);
        SpriteRenderer dSr = dome.AddComponent<SpriteRenderer>();
        dSr.sprite = domeSpr;
        dSr.sortingOrder = 5;

        GameObject pivot = new GameObject("BarrelPivot");
        pivot.transform.SetParent(transform, false);
        barrelPivot = pivot.transform;

        GameObject barrel = new GameObject("PixelBarrel");
        barrel.transform.SetParent(barrelPivot, false);
        barrel.transform.localPosition = new Vector3(1.1f, 0f, 0f);
        barrel.transform.localScale = new Vector3(1.6f, 0.55f, 1f);
        SpriteRenderer bSr = barrel.AddComponent<SpriteRenderer>();
        bSr.sprite = pixelOrbSprite;
        bSr.color = dark;
        bSr.sortingOrder = 4;

        GameObject eye = new GameObject("SensorEye");
        eye.transform.SetParent(barrelPivot, false);
        eye.transform.localPosition = new Vector3(0.35f, 0f, 0f);
        eye.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
        coreEyeRenderer = eye.AddComponent<SpriteRenderer>();
        coreEyeRenderer.sprite = pixelOrbSprite;
        coreEyeRenderer.color = hostileRed;
        coreEyeRenderer.sortingOrder = 6;

        laserSight = gameObject.AddComponent<LineRenderer>();
        Shader sh = Shader.Find("Sprites/Default");
        if (sh != null) laserSight.material = new Material(sh);
        laserSight.positionCount = 2;
        laserSight.startWidth = 0.07f;
        laserSight.endWidth = 0.04f;
        laserSight.sortingOrder = 3;
        laserSight.enabled = false;

        GameObject lObj = new GameObject("TurretLight2D");
        lObj.transform.SetParent(transform, false);
        turretLight = lObj.AddComponent<Light2D>();
        turretLight.lightType = Light2D.LightType.Point;
        turretLight.pointLightOuterRadius = 7.5f;
        turretLight.color = hostileRed;
        turretLight.intensity = 1.5f;

        GameObject pObj = new GameObject("HackPrompt");
        pObj.transform.SetParent(transform, false);
        pObj.transform.localPosition = new Vector3(0f, 3.0f, 0f);
        hackPrompt = pObj.AddComponent<TextMesh>();
        hackPrompt.text = "[E] HACKEAR TORRETA";
        hackPrompt.fontSize = 34;
        hackPrompt.characterSize = 0.11f;
        hackPrompt.fontStyle = FontStyle.Bold;
        hackPrompt.anchor = TextAnchor.MiddleCenter;
        hackPrompt.color = alliedCyan;
        MeshRenderer mr = pObj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 28;
        pObj.SetActive(false);
    }
}
