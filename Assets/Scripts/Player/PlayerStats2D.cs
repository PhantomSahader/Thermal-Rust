using System;
using System.Collections;
using UnityEngine;

public class PlayerStats2D : MonoBehaviour
{
    public static PlayerStats2D Instance { get; private set; }

    [Header("Salud e Integridad")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float invulnerabilityDuration = 0.9f;
    [SerializeField] private float damageKnockbackX = 13f;
    [SerializeField] private float damageKnockbackY = 11f;
    [SerializeField] private float killPlaneY = -22f;

    [Header("Energía Térmica y Sobrecarga")]
    [SerializeField] private float maxThermalEnergy = 100f;
    [SerializeField] private float passiveEnergyRegenPerSec = 9f;
    [SerializeField] private float energyGainOnMeleeHit = 16f;
    [SerializeField] private float energyGainOnThermalDodge = 32f;

    [Header("Sistema de Combo")]
    [SerializeField] private float comboWindowSeconds = 4.5f;

    [Header("Misión y Objetivo Inicial")]
    [SerializeField] private string initialObjectiveText = "EXPLORA EL SECTOR 02: LAS CALDERAS TÉRMICAS";

    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public float MaxThermalEnergy => maxThermalEnergy;
    public float CurrentThermalEnergy { get; private set; }

    public int CurrentCombo { get; private set; }
    public int MaxCombo { get; private set; }
    public float ComboRemainingNormalized => CurrentCombo > 0 ? Mathf.Clamp01(comboTimer / comboWindowSeconds) : 0f;

    public int EnemiesDefeated { get; private set; }
    public int DataCoresCollected { get; private set; }
    public int TotalDataCoresInSector { get; set; } = 3;
    public int ScrapCollected { get; private set; }
    public float MeleeUpgradeMultiplier { get; private set; } = 1f;
    public float EnergyRegenUpgradeMultiplier { get; private set; } = 1f;
    public float ContractScoreMultiplier { get; private set; } = 1f;
    public float ContractIncomingDamageMultiplier { get; private set; } = 1f;
    public bool HasReactiveDodgeDischarge { get; private set; }
    public int RespawnCount { get; private set; }
    public float TotalDamageTaken { get; private set; }
    public float MissionElapsedTime { get; private set; }
    public int Score { get; private set; }
    public bool IsMissionCompleted { get; private set; }
    public bool ComfortAssistMode { get; set; }
    public string CurrentObjectiveText { get; private set; } = "EXPLORA EL SECTOR 02: LAS CALDERAS TÉRMICAS";

    public event Action OnStatsChanged;
    public event Action<float> OnDamaged;
    public event Action OnThermalDodgeTriggered;
    public event Action<string> OnObjectiveUpdated;

    private PlayerMovement2D playerMovement;
    private PlayerHealth2D legacyPlayerHealth;
    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Vector3 checkpointPosition;
    private float invulnerableUntil;
    private float nextDodgeRewardTime;
    private float comboTimer;
    private bool isRespawning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        playerMovement = GetComponent<PlayerMovement2D>();
        legacyPlayerHealth = GetComponent<PlayerHealth2D>();
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        CurrentHealth = maxHealth;
        CurrentThermalEnergy = maxThermalEnergy * 0.5f;
        checkpointPosition = transform.position;
        if (!string.IsNullOrWhiteSpace(initialObjectiveText))
        {
            CurrentObjectiveText = initialObjectiveText.ToUpper();
        }
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        OnStatsChanged = null;
        OnDamaged = null;
        OnThermalDodgeTriggered = null;
        OnObjectiveUpdated = null;
        playerMovement = null;
        legacyPlayerHealth = null;
        rb = null;
        spriteRenderer = null;
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // Si ThermalHUD2D está activo, desactivamos PlayerHealth2D duplicado para que solo haya una barra de vida limpia
        if (ThermalHUD2D.Instance != null && legacyPlayerHealth != null)
        {
            legacyPlayerHealth.enabled = false;
            GameObject oldHud = GameObject.Find("Vesper_CombatHUD");
            if (oldHud != null) oldHud.SetActive(false);
        }
    }

    private void Update()
    {
        bool pausedByNarrative =
            PixelTitleScreen2D.IsTitleVisible ||
            (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen);

        if (!IsMissionCompleted && !pausedByNarrative)
        {
            MissionElapsedTime += Time.deltaTime;
        }

        if (CurrentThermalEnergy < maxThermalEnergy && !pausedByNarrative)
        {
            float baseRegen = passiveEnergyRegenPerSec * EnergyRegenUpgradeMultiplier;
            float regenRate = ComfortAssistMode ? baseRegen * 1.85f : baseRegen;
            CurrentThermalEnergy = Mathf.Min(maxThermalEnergy, CurrentThermalEnergy + regenRate * Time.deltaTime);
        }

        if (ComfortAssistMode && CurrentHealth > 0.1f && CurrentHealth < maxHealth && !pausedByNarrative)
        {
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + 3.5f * Time.deltaTime);
        }

        if (CurrentCombo > 0 && !pausedByNarrative)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                CurrentCombo = 0;
                OnStatsChanged?.Invoke();
            }
        }

        if (!isRespawning && transform.position.y < killPlaneY)
        {
            HandleOutOfBoundsFall();
        }
    }

    public bool TryConsumeThermalEnergy(float amount)
    {
        if (CurrentThermalEnergy < amount) return false;

        CurrentThermalEnergy -= amount;
        OnStatsChanged?.Invoke();
        return true;
    }

    public void AddThermalEnergy(float amount)
    {
        CurrentThermalEnergy = Mathf.Clamp(CurrentThermalEnergy + amount, 0f, maxThermalEnergy);
        OnStatsChanged?.Invoke();
    }

    public void Heal(float amount)
    {
        if (amount <= 0f) return;

        float previous = CurrentHealth;
        CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0f, maxHealth);
        float gained = CurrentHealth - previous;

        if (gained > 0.5f)
        {
            ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 4.5f, $"+{Mathf.RoundToInt(gained)} HP", new Color(0.25f, 1f, 0.55f, 1f), 1.05f);
        }

        OnStatsChanged?.Invoke();
    }

    public void AddScrap(int count)
    {
        if (count <= 0) return;
        ScrapCollected += count;
        Score += count * 25;
        OnStatsChanged?.Invoke();
    }

    public void ApplyMercenaryContract(int contractType)
    {
        ContractScoreMultiplier = 1f;
        ContractIncomingDamageMultiplier = 1f;

        switch (contractType)
        {
            case 1:
                EnergyRegenUpgradeMultiplier = Mathf.Max(EnergyRegenUpgradeMultiplier, 1.8f);
                ContractScoreMultiplier = 1.25f;
                AddThermalEnergy(maxThermalEnergy);
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.2f, "⚡ CONTRATO: SOBRECARGA CONTINUA", new Color(0.24f, 0.96f, 1f, 1f), 1.15f);
                break;

            case 2:
                MeleeUpgradeMultiplier = Mathf.Max(MeleeUpgradeMultiplier, 2.0f);
                ContractIncomingDamageMultiplier = 1.6f;
                ContractScoreMultiplier = 2.0f;
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.2f, "⚔ CONTRATO: HOJA DE CRISTAL (PUNTOS x2)", new Color(1f, 0.28f, 0.22f, 1f), 1.15f);
                break;

            default:
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.2f, "PROTOCOLO TÁCTICO ESTÁNDAR", Color.white, 1.05f);
                break;
        }

        TacticalToastManager2D.UnlockFeat("mercenary_contract", "PACTO CLANDESTINO", "Aceptaste un Contrato de Mercenaria opcional para la incursión");
        OnStatsChanged?.Invoke();
    }

    public void ApplyForgeUpgrade(int upgradeOptionIndex)
    {
        switch (upgradeOptionIndex)
        {
            case 0:
                MeleeUpgradeMultiplier += 0.30f;
                AddThermalEnergy(40f);
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.2f, "🔥 MÓDULO: FILO DE MAGMA (+30% HOJA)", new Color(1f, 0.52f, 0.12f, 1f), 1.18f);
                break;

            case 1:
                EnergyRegenUpgradeMultiplier += 0.45f;
                AddThermalEnergy(maxThermalEnergy);
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.2f, "⚡ MÓDULO: CONDENSADOR TURBO (+45% ENERGÍA)", new Color(0.24f, 0.96f, 1f, 1f), 1.18f);
                break;

            case 2:
                maxHealth += 35f;
                CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + 60f);
                HasReactiveDodgeDischarge = true;
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 5.2f, "🛡 MÓDULO: CORAZA REACTIVA (+35 HP MÁX)", new Color(0.28f, 1f, 0.58f, 1f), 1.18f);
                break;
        }

        TacticalToastManager2D.UnlockFeat("forge_upgrade", "INGENIERA DE CAMPO", "Instalaste un módulo táctico en la Forja Térmica");
        OnStatsChanged?.Invoke();
    }

    public void CollectDataCore()
    {
        DataCoresCollected++;
        Score += 500;
        AddThermalEnergy(40f);
        Heal(20f);

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.95f, 0.03f);
        ScreenFeedback2D.SpawnFloatingText(
            transform.position + Vector3.up * 5.2f,
            $"NÚCLEO DE DATOS ({DataCoresCollected}/{TotalDataCoresInSector})",
            new Color(0.2f, 0.92f, 1f, 1f),
            1.15f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position + Vector3.up * 1f, new Color(0.2f, 0.92f, 1f, 1f), 14, 15f);

        if (DataCoresCollected >= TotalDataCoresInSector)
        {
            TacticalToastManager2D.UnlockFeat("all_cores", "ARQUEÓLOGA DE DATOS", "Recuperaste todos los Núcleos de Datos ocultos del Sector 02");
        }

        OnStatsChanged?.Invoke();
    }

    public void SetCheckpoint(Vector3 worldPos, string checkpointLabel = "PUNTO DE CONTROL SINCRONIZADO")
    {
        checkpointPosition = worldPos;
        Heal(25f);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.85f, 0.02f);
        ScreenFeedback2D.SpawnFloatingText(worldPos + Vector3.up * 4.8f, checkpointLabel, new Color(0.25f, 0.95f, 1f, 1f), 1.05f);
        OnStatsChanged?.Invoke();
    }

    public void SetObjective(string objectiveText)
    {
        if (string.IsNullOrWhiteSpace(objectiveText)) return;
        CurrentObjectiveText = objectiveText.ToUpper();
        OnObjectiveUpdated?.Invoke(CurrentObjectiveText);
    }

    public void RegisterCombatHit(float damageDealt, bool isMelee, bool killedTarget)
    {
        CurrentCombo++;
        if (CurrentCombo > MaxCombo) MaxCombo = CurrentCombo;
        comboTimer = comboWindowSeconds;

        if (isMelee)
        {
            CurrentThermalEnergy = Mathf.Min(maxThermalEnergy, CurrentThermalEnergy + energyGainOnMeleeHit);
        }

        float multiplier = (1f + Mathf.Min(CurrentCombo, 20) * 0.15f) * ContractScoreMultiplier;
        int points = Mathf.RoundToInt((killedTarget ? 150f : 35f) * multiplier);
        Score += points;

        if (killedTarget)
        {
            EnemiesDefeated++;
        }

        if (CurrentCombo >= 10)
        {
            TacticalToastManager2D.UnlockFeat("combo_10", "FUSIÓN CRÍTICA", "Alcanzaste una cadena de Combo Térmico x10");
        }

        OnStatsChanged?.Invoke();
    }

    public void TakeDamage(float amount)
    {
        if (legacyPlayerHealth != null && legacyPlayerHealth.enabled)
        {
            // PlayerHealth2D sigue gestionando la barra original cuando ThermalHUD2D no fue activado
            return;
        }
        ApplyDamageFromSource(amount, transform.position + Vector3.right * (spriteRenderer != null && spriteRenderer.flipX ? -1f : 1f), ignoreInvulnerability: false);
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    public bool ApplyDamageFromSource(float amount, Vector3 sourceWorldPos, bool ignoreInvulnerability = false)
    {
        if (amount <= 0f || isRespawning || IsMissionCompleted) return false;

        if (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene)
        {
            return false;
        }

        if (!ignoreInvulnerability && playerMovement != null && playerMovement.IsInvulnerable)
        {
            if (Time.time >= nextDodgeRewardTime)
            {
                nextDodgeRewardTime = Time.time + 0.45f;
                TriggerThermalDodgeReward();
            }
            return false;
        }

        if (!ignoreInvulnerability && Time.time < invulnerableUntil)
        {
            return false;
        }

        amount *= ContractIncomingDamageMultiplier;
        if (ComfortAssistMode)
        {
            amount = Mathf.Max(1f, Mathf.Round(amount * 0.5f));
        }

        invulnerableUntil = Time.time + invulnerabilityDuration;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        TotalDamageTaken += amount;
        CurrentCombo = 0;
        comboTimer = 0f;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.PlayerHurt, 0.95f, 0.05f);
        CharacterVoiceSystem2D.PlayVesperHurt();
        ScreenFeedback2D.Shake(0.45f);
        ScreenFeedback2D.Hitstop(0.045f, 0.12f);
        ScreenFeedback2D.SpawnFloatingText(
            transform.position + Vector3.up * 4.6f,
            $"-{Mathf.RoundToInt(amount)}",
            new Color(1f, 0.25f, 0.2f, 1f),
            1.15f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(1f, 0.28f, 0.15f, 1f), 10, 13f);

        if (rb != null)
        {
            float knockDir = transform.position.x >= sourceWorldPos.x ? 1f : -1f;
            rb.linearVelocity = new Vector2(knockDir * damageKnockbackX, damageKnockbackY);
        }

        OnDamaged?.Invoke(amount);
        OnStatsChanged?.Invoke();

        if (CurrentHealth <= 0.01f)
        {
            StartCoroutine(RespawnAtCheckpointRoutine());
        }
        else
        {
            StartCoroutine(DamageFlashRoutine());
        }

        return true;
    }

    public void CompleteMission()
    {
        IsMissionCompleted = true;
        TacticalToastManager2D.RecordAndGetBestScore(Score);
        OnStatsChanged?.Invoke();
    }

    public string CalculateMissionRank()
    {
        int gradePoints = 0;
        if (MissionElapsedTime <= 180f) gradePoints += 3;
        else if (MissionElapsedTime <= 270f) gradePoints += 2;
        else gradePoints += 1;

        if (DataCoresCollected >= TotalDataCoresInSector) gradePoints += 3;
        else if (DataCoresCollected >= 1) gradePoints += 1;

        if (RespawnCount == 0 && TotalDamageTaken <= 60f) gradePoints += 3;
        else if (RespawnCount <= 1 && TotalDamageTaken <= 140f) gradePoints += 2;

        if (MaxCombo >= 8) gradePoints += 1;

        if (gradePoints >= 8) return "S";
        if (gradePoints >= 6) return "A";
        if (gradePoints >= 4) return "B";
        return "C";
    }

    private void TriggerThermalDodgeReward()
    {
        AddThermalEnergy(energyGainOnThermalDodge);
        CurrentCombo += 2;
        if (CurrentCombo > MaxCombo) MaxCombo = CurrentCombo;
        comboTimer = comboWindowSeconds;
        Score += 120;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalDodge, 0.9f, 0.03f);
        ScreenFeedback2D.Hitstop(0.04f, 0.2f);
        ScreenFeedback2D.SpawnFloatingText(
            transform.position + Vector3.up * 5.2f,
            "⚡ EVASIÓN TÉRMICA +ENERGÍA",
            new Color(0.25f, 0.95f, 1f, 1f),
            1.12f);

        TacticalToastManager2D.UnlockFeat("thermal_dodge", "FANTASMA TÉRMICO", "Esquivaste un impacto directo usando el Dash Térmico");

        if (HasReactiveDodgeDischarge)
        {
            Collider2D[] nearby = Physics2D.OverlapCircleAll(transform.position, 8.5f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (nearby[i] == null) continue;
                ThermalEnemyUnit2D unit = nearby[i].GetComponentInParent<ThermalEnemyUnit2D>();
                if (unit != null)
                {
                    unit.ApplyPlayerAttack(24f, transform.position, heavyImpact: true);
                    continue;
                }

                EnemyPatrol2D patrol = nearby[i].GetComponentInParent<EnemyPatrol2D>();
                if (patrol != null)
                {
                    patrol.TakeDamage(24f);
                }
            }
            ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(0.24f, 0.96f, 1f, 1f), 14, 16f);
        }

        OnThermalDodgeTriggered?.Invoke();
        OnStatsChanged?.Invoke();
    }

    private void HandleOutOfBoundsFall()
    {
        ApplyDamageFromSource(25f, transform.position + Vector3.down * 2f, ignoreInvulnerability: true);
        if (!isRespawning && CurrentHealth > 0.01f)
        {
            TeleportToCheckpoint();
        }
    }

    private IEnumerator RespawnAtCheckpointRoutine()
    {
        isRespawning = true;
        RespawnCount++;

        if (CutsceneDirector2D.Instance != null)
        {
            CutsceneDirector2D.Instance.LockPlayerControl();
        }

        if (spriteRenderer != null) spriteRenderer.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(1f, 0.44f, 0.1f, 1f), 20, 18f);
        yield return new WaitForSeconds(0.65f);

        CurrentHealth = maxHealth;
        CurrentThermalEnergy = maxThermalEnergy * 0.65f;
        TeleportToCheckpoint();

        if (rb != null) rb.simulated = true;
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.color = Color.white;
        }

        invulnerableUntil = Time.time + 1.4f;
        ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(0.25f, 0.95f, 1f, 1f), 16, 15f);
        ScreenFeedback2D.SpawnFloatingText(
            transform.position + Vector3.up * 5f,
            "RECONSTRUCCIÓN TÉRMICA COMPLETADA",
            new Color(1f, 0.55f, 0.15f, 1f),
            1.05f);

        if (CutsceneDirector2D.Instance != null)
        {
            CutsceneDirector2D.Instance.UnlockPlayerControl();
        }

        OnStatsChanged?.Invoke();
        isRespawning = false;
        StartCoroutine(DamageFlashRoutine());
    }

    private void TeleportToCheckpoint()
    {
        transform.position = checkpointPosition + Vector3.up * 0.8f;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    private IEnumerator DamageFlashRoutine()
    {
        if (spriteRenderer == null) yield break;

        while (Time.time < invulnerableUntil)
        {
            if (playerMovement == null || !playerMovement.IsInvulnerable)
            {
                bool redTint = Mathf.FloorToInt(Time.time * 18f) % 2 == 0;
                spriteRenderer.color = redTint ? new Color(1f, 0.45f, 0.45f, 0.8f) : Color.white;
            }
            yield return null;
        }

        if (playerMovement == null || !playerMovement.IsInvulnerable)
        {
            spriteRenderer.color = Color.white;
        }
    }
}
