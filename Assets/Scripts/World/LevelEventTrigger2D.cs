using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(BoxCollider2D))]
public class LevelEventTrigger2D : MonoBehaviour
{
    public enum TriggerChainOrder
    {
        LightsThenCutsceneThenEnemiesThenGates,
        LightsThenEnemiesThenCutsceneThenGates,
        CutsceneThenLightsThenEnemiesThenGates,
        LightsThenEnemiesThenGatesThenCutscene,
        AllSimultaneous
    }

    public enum GateOperation
    {
        SlideOpen,
        SlideClose,
        DisableGameObject,
        EnableGameObject,
        AnimatorTriggerOnly
    }

    private enum ChainPhase
    {
        Lights,
        Cutscene,
        Enemies,
        Gates
    }

    [Serializable]
    public class EnemyWaveEntry
    {
        public string waveName = "Oleada 1";
        public GameObject[] hiddenEnemies;
        [Min(0f)] public float delayBeforeWave = 0f;
        [Min(0f)] public float staggerBetweenEnemies = 0.15f;
        [Tooltip("Activa scripts MonoBehaviour y Collider2D deshabilitados en enemigos que ya estaban activos.")]
        public bool enableDisabledComponents = true;
        public GameObject spawnVfxPrefab;
        public bool waitUntilWaveCleared = false;
        [Tooltip("Si está activo, un enemigo con Collider2D desactivado cuenta como derrotado aunque siga en escena.")]
        public bool treatDisabledColliderAsCleared = false;
        public UnityEvent onWaveActivated;
    }

    [Serializable]
    public class GateControlEntry
    {
        public string gateName = "Compuerta";
        public GameObject gateObject;
        public GateOperation operation = GateOperation.SlideOpen;
        public Vector3 slideOffset = new Vector3(0f, 5f, 0f);
        [Min(0f)] public float slideDuration = 0.85f;
        public bool disableCollidersOnOpen = true;
        public bool enableCollidersOnClose = true;
        public bool deactivateObjectAfterSlideOpen = false;
        public string animatorTrigger = "Open";
        public Light2D[] gateIndicatorLights;
        public Color gateIndicatorTargetColor = new Color(0.15f, 1f, 0.45f, 1f);
        [Min(0f)] public float delayBeforeGate = 0f;
        public UnityEvent onGateActivated;
    }

    [Header("Detección y Cadena de Ejecución")]
    [SerializeField] private bool triggerOnce = true;
    [Min(0f)]
    [SerializeField] private float triggerCooldown = 1f;
    [Tooltip("Etiqueta opcional de respaldo si el collider del jugador no contiene PlayerMovement2D.")]
    [SerializeField] private string playerTag = "Player";
    [Min(0f)]
    [SerializeField] private float initialDelay = 0f;
    [SerializeField] private TriggerChainOrder chainOrder = TriggerChainOrder.LightsThenCutsceneThenEnemiesThenGates;

    [Header("1. Luces 2D (Encendido / Alerta Roja)")]
    [SerializeField] private bool triggerLights = false;
    [SerializeField] private Light2D[] targetLights;
    [SerializeField] private bool enableLights = true;
    [SerializeField] private bool changeLightColor = true;
    [SerializeField] private Color targetLightColor = new Color(1f, 0.14f, 0.08f, 1f);
    [SerializeField] private bool changeLightIntensity = true;
    [Min(0f)]
    [SerializeField] private float targetLightIntensity = 2.2f;
    [Min(0f)]
    [SerializeField] private float lightTransitionDuration = 0.45f;
    [SerializeField] private bool pulseLightsAsAlert = false;
    [Min(0.1f)]
    [SerializeField] private float alertPulseSpeed = 4.5f;
    [Range(0.05f, 1f)]
    [SerializeField] private float alertPulseMinMultiplier = 0.45f;
    [SerializeField] private bool waitForLightTransition = true;
    [Min(0f)]
    [SerializeField] private float delayAfterLights = 0.2f;

    [Header("2. Oleadas de Enemigos Ocultos")]
    [SerializeField] private bool triggerEnemyWaves = false;
    [SerializeField] private EnemyWaveEntry[] enemyWaves = new EnemyWaveEntry[] { new EnemyWaveEntry() };
    [Min(0f)]
    [SerializeField] private float delayAfterWaves = 0.2f;

    [Header("3. Compuertas (Desbloqueo / Bloqueo)")]
    [SerializeField] private bool triggerGates = false;
    [SerializeField] private bool waitForAllWavesClearedBeforeGates = false;
    [SerializeField] private GateControlEntry[] gateActions = new GateControlEntry[] { new GateControlEntry() };
    [Min(0f)]
    [SerializeField] private float delayAfterGates = 0.2f;

    [Header("4. Cinemática Corta (CutsceneDirector2D)")]
    [SerializeField] private bool triggerCutscene = false;
    [SerializeField] private CutsceneDirector2D cutsceneDirector;
    [SerializeField] private bool waitIfDirectorBusy = true;
    [SerializeField] private bool waitForCutsceneToFinish = true;
    [SerializeField] private CutsceneSequenceConfig cutsceneSequence = new CutsceneSequenceConfig();
    [Min(0f)]
    [SerializeField] private float delayAfterCutscene = 0.15f;

    [Header("Eventos Adicionales")]
    [SerializeField] private UnityEvent onTriggerActivated;
    [SerializeField] private UnityEvent onChainCompleted;

    [Header("Gizmos en Escena")]
    [SerializeField] private Color gizmoColor = new Color(1f, 0.44f, 0.08f, 0.26f);

    private readonly Dictionary<Transform, Vector3> cachedGateInitialPositions = new Dictionary<Transform, Vector3>();

    private BoxCollider2D boxCollider;
    private Coroutine activeChainRoutine;
    private Coroutine alertPulseRoutine;
    private bool hasTriggered;
    private bool isExecutingChain;
    private float lastTriggerTime = -999f;

    public bool HasTriggered => hasTriggered;
    public UnityEvent OnChainCompletedEvent
    {
        get
        {
            if (onChainCompleted == null) onChainCompleted = new UnityEvent();
            return onChainCompleted;
        }
    }

    private void Reset()
    {
        boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider != null)
        {
            boxCollider.isTrigger = true;
        }
    }

    private void Awake()
    {
        boxCollider = GetComponent<BoxCollider2D>();
        if (boxCollider != null)
        {
            boxCollider.isTrigger = true;
        }

        if (cutsceneDirector == null)
        {
            cutsceneDirector = CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>();
        }

        CacheGatePositions();
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        cachedGateInitialPositions.Clear();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPlayerCollider(other)) return;
        TryActivateTrigger();
    }

    public void ConfigureRuntimeTrigger(
        TriggerChainOrder order,
        Light2D[] lights,
        Color lightColor,
        float lightIntensity,
        bool pulseAlert,
        EnemyWaveEntry[] waves,
        GateControlEntry[] gates,
        bool waitWavesBeforeGates,
        CutsceneSequenceConfig cutscene)
    {
        chainOrder = order;

        triggerLights = lights != null && lights.Length > 0;
        targetLights = lights;
        enableLights = true;
        changeLightColor = true;
        targetLightColor = lightColor;
        changeLightIntensity = true;
        targetLightIntensity = lightIntensity;
        pulseLightsAsAlert = pulseAlert;

        triggerEnemyWaves = waves != null && waves.Length > 0;
        enemyWaves = waves;

        triggerGates = gates != null && gates.Length > 0;
        gateActions = gates;
        waitForAllWavesClearedBeforeGates = waitWavesBeforeGates;
        CacheGatePositions();

        triggerCutscene = cutscene != null;
        if (cutscene != null)
        {
            cutsceneSequence = cutscene;
        }
    }

    public void AddRuntimeCallbacks(UnityAction onActivatedCallback, UnityAction onCompletedCallback)
    {
        if (onActivatedCallback != null)
        {
            if (onTriggerActivated == null) onTriggerActivated = new UnityEvent();
            onTriggerActivated.AddListener(onActivatedCallback);
        }

        if (onCompletedCallback != null)
        {
            if (onChainCompleted == null) onChainCompleted = new UnityEvent();
            onChainCompleted.AddListener(onCompletedCallback);
        }
    }

    public void TriggerManually()
    {
        TryActivateTrigger();
    }

    public void ResetTrigger()
    {
        hasTriggered = false;
        isExecutingChain = false;
    }

    public void StopAlertPulse()
    {
        if (alertPulseRoutine != null)
        {
            StopCoroutine(alertPulseRoutine);
            alertPulseRoutine = null;
        }
    }

    private void TryActivateTrigger()
    {
        if (triggerOnce && hasTriggered) return;
        if (isExecutingChain) return;
        if (!triggerOnce && Time.time - lastTriggerTime < triggerCooldown) return;

        hasTriggered = true;
        lastTriggerTime = Time.time;
        activeChainRoutine = StartCoroutine(ExecuteChainRoutine());
    }

    private bool IsPlayerCollider(Collider2D other)
    {
        if (other == null) return false;
        if (other.GetComponentInParent<PlayerMovement2D>() != null) return true;
        return !string.IsNullOrEmpty(playerTag) && other.CompareTag(playerTag);
    }

    private IEnumerator ExecuteChainRoutine()
    {
        isExecutingChain = true;
        onTriggerActivated?.Invoke();

        if (initialDelay > 0f)
        {
            yield return new WaitForSeconds(initialDelay);
        }

        if (chainOrder == TriggerChainOrder.AllSimultaneous)
        {
            yield return ExecuteAllSimultaneouslyRoutine();
        }
        else
        {
            ChainPhase[] phases = GetOrderedPhases(chainOrder);
            for (int i = 0; i < phases.Length; i++)
            {
                yield return ExecutePhaseRoutine(phases[i]);
            }
        }

        isExecutingChain = false;
        activeChainRoutine = null;
        onChainCompleted?.Invoke();
    }

    private IEnumerator ExecuteAllSimultaneouslyRoutine()
    {
        List<Coroutine> running = new List<Coroutine>();

        if (triggerLights) running.Add(StartCoroutine(ExecuteLightsPhaseRoutine()));
        if (triggerCutscene) running.Add(StartCoroutine(ExecuteCutscenePhaseRoutine()));
        if (triggerEnemyWaves) running.Add(StartCoroutine(ExecuteEnemiesPhaseRoutine()));

        if (triggerGates)
        {
            if (waitForAllWavesClearedBeforeGates && triggerEnemyWaves)
            {
                foreach (Coroutine job in running)
                {
                    yield return job;
                }
                running.Clear();
            }

            running.Add(StartCoroutine(ExecuteGatesPhaseRoutine()));
        }

        for (int i = 0; i < running.Count; i++)
        {
            yield return running[i];
        }
    }

    private IEnumerator ExecutePhaseRoutine(ChainPhase phase)
    {
        switch (phase)
        {
            case ChainPhase.Lights:
                if (triggerLights) yield return ExecuteLightsPhaseRoutine();
                break;

            case ChainPhase.Cutscene:
                if (triggerCutscene) yield return ExecuteCutscenePhaseRoutine();
                break;

            case ChainPhase.Enemies:
                if (triggerEnemyWaves) yield return ExecuteEnemiesPhaseRoutine();
                break;

            case ChainPhase.Gates:
                if (triggerGates)
                {
                    if (waitForAllWavesClearedBeforeGates && triggerEnemyWaves)
                    {
                        yield return WaitForAllWavesClearedRoutine();
                    }
                    yield return ExecuteGatesPhaseRoutine();
                }
                break;
        }
    }

    private IEnumerator ExecuteLightsPhaseRoutine()
    {
        if (targetLights == null || targetLights.Length == 0) yield break;

        StopAlertPulse();
        if (pulseLightsAsAlert)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.AlertSiren, 0.8f, 0.02f);
        }

        if (waitForLightTransition)
        {
            yield return TransitionLightsRoutine();
        }
        else
        {
            StartCoroutine(TransitionLightsRoutine());
        }

        if (delayAfterLights > 0f)
        {
            yield return new WaitForSeconds(delayAfterLights);
        }
    }

    private IEnumerator TransitionLightsRoutine()
    {
        int count = targetLights.Length;
        Color[] startColors = new Color[count];
        float[] startIntensities = new float[count];

        for (int i = 0; i < count; i++)
        {
            Light2D light2D = targetLights[i];
            if (light2D == null) continue;

            if (enableLights) light2D.enabled = true;
            startColors[i] = light2D.color;
            startIntensities[i] = light2D.intensity;
        }

        if (lightTransitionDuration > 0.001f)
        {
            float elapsed = 0f;
            while (elapsed < lightTransitionDuration)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / lightTransitionDuration));

                for (int i = 0; i < count; i++)
                {
                    Light2D light2D = targetLights[i];
                    if (light2D == null) continue;

                    if (changeLightColor)
                    {
                        light2D.color = Color.Lerp(startColors[i], targetLightColor, p);
                    }
                    if (changeLightIntensity)
                    {
                        light2D.intensity = Mathf.Lerp(startIntensities[i], targetLightIntensity, p);
                    }
                }

                yield return null;
            }
        }

        for (int i = 0; i < count; i++)
        {
            Light2D light2D = targetLights[i];
            if (light2D == null) continue;

            if (changeLightColor) light2D.color = targetLightColor;
            if (changeLightIntensity) light2D.intensity = targetLightIntensity;
        }

        if (pulseLightsAsAlert)
        {
            alertPulseRoutine = StartCoroutine(PulseAlertLightsRoutine());
        }
    }

    private IEnumerator PulseAlertLightsRoutine()
    {
        float baseIntensity = changeLightIntensity
            ? targetLightIntensity
            : GetFirstValidLightIntensity(targetLights, 1.5f);

        float timer = 0f;
        while (true)
        {
            timer += Time.deltaTime * alertPulseSpeed;
            float wave = (Mathf.Sin(timer) + 1f) * 0.5f;
            float factor = Mathf.Lerp(alertPulseMinMultiplier, 1f, wave);

            for (int i = 0; i < targetLights.Length; i++)
            {
                if (targetLights[i] != null && targetLights[i].enabled)
                {
                    targetLights[i].intensity = baseIntensity * factor;
                }
            }

            yield return null;
        }
    }

    private IEnumerator ExecuteEnemiesPhaseRoutine()
    {
        if (enemyWaves == null || enemyWaves.Length == 0) yield break;

        for (int w = 0; w < enemyWaves.Length; w++)
        {
            EnemyWaveEntry wave = enemyWaves[w];
            if (wave == null) continue;

            if (wave.delayBeforeWave > 0f)
            {
                yield return new WaitForSeconds(wave.delayBeforeWave);
            }

            wave.onWaveActivated?.Invoke();

            if (wave.hiddenEnemies != null)
            {
                for (int i = 0; i < wave.hiddenEnemies.Length; i++)
                {
                    GameObject enemy = wave.hiddenEnemies[i];
                    if (enemy == null) continue;

                    ActivateEnemyObject(enemy, wave.enableDisabledComponents, wave.spawnVfxPrefab);

                    if (wave.staggerBetweenEnemies > 0f && i < wave.hiddenEnemies.Length - 1)
                    {
                        yield return new WaitForSeconds(wave.staggerBetweenEnemies);
                    }
                }
            }

            if (wave.waitUntilWaveCleared)
            {
                yield return WaitForWaveClearedRoutine(wave);
            }
        }

        if (delayAfterWaves > 0f)
        {
            yield return new WaitForSeconds(delayAfterWaves);
        }
    }

    private void ActivateEnemyObject(GameObject enemy, bool enableComponents, GameObject vfxPrefab)
    {
        if (!enemy.activeSelf)
        {
            enemy.SetActive(true);
        }

        if (enableComponents)
        {
            MonoBehaviour[] scripts = enemy.GetComponents<MonoBehaviour>();
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] != null) scripts[i].enabled = true;
            }

            Collider2D[] colliders = enemy.GetComponents<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) colliders[i].enabled = true;
            }
        }

        if (vfxPrefab != null)
        {
            Instantiate(vfxPrefab, enemy.transform.position, Quaternion.identity);
        }
    }

    private IEnumerator WaitForAllWavesClearedRoutine()
    {
        if (enemyWaves == null) yield break;

        for (int i = 0; i < enemyWaves.Length; i++)
        {
            if (enemyWaves[i] != null)
            {
                yield return WaitForWaveClearedRoutine(enemyWaves[i]);
            }
        }
    }

    private IEnumerator WaitForWaveClearedRoutine(EnemyWaveEntry wave)
    {
        if (wave.hiddenEnemies == null || wave.hiddenEnemies.Length == 0) yield break;

        while (!IsWaveCleared(wave))
        {
            yield return null;
        }
    }

    private static bool IsWaveCleared(EnemyWaveEntry wave)
    {
        for (int i = 0; i < wave.hiddenEnemies.Length; i++)
        {
            GameObject enemy = wave.hiddenEnemies[i];
            if (enemy == null || !enemy.activeInHierarchy) continue;

            if (wave.treatDisabledColliderAsCleared)
            {
                Collider2D col = enemy.GetComponent<Collider2D>();
                if (col == null || !col.enabled) continue;
            }

            return false;
        }

        return true;
    }

    private IEnumerator ExecuteGatesPhaseRoutine()
    {
        if (gateActions == null || gateActions.Length == 0) yield break;

        List<Coroutine> gateJobs = new List<Coroutine>();
        for (int i = 0; i < gateActions.Length; i++)
        {
            GateControlEntry gate = gateActions[i];
            if (gate == null) continue;
            gateJobs.Add(StartCoroutine(ExecuteSingleGateRoutine(gate)));
        }

        for (int i = 0; i < gateJobs.Count; i++)
        {
            yield return gateJobs[i];
        }

        if (delayAfterGates > 0f)
        {
            yield return new WaitForSeconds(delayAfterGates);
        }
    }

    private IEnumerator ExecuteSingleGateRoutine(GateControlEntry gate)
    {
        if (gate.delayBeforeGate > 0f)
        {
            yield return new WaitForSeconds(gate.delayBeforeGate);
        }

        gate.onGateActivated?.Invoke();
        UpdateGateIndicatorLights(gate);

        if (gate.gateObject == null) yield break;

        if (!gate.gateObject.activeSelf && gate.operation != GateOperation.DisableGameObject)
        {
            gate.gateObject.SetActive(true);
        }

        TriggerGateAnimator(gate);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.GateSlide, 0.75f, 0.04f);

        switch (gate.operation)
        {
            case GateOperation.DisableGameObject:
                SetGateCollidersEnabled(gate.gateObject, false);
                gate.gateObject.SetActive(false);
                break;

            case GateOperation.EnableGameObject:
                gate.gateObject.SetActive(true);
                SetGateCollidersEnabled(gate.gateObject, true);
                break;

            case GateOperation.SlideOpen:
                if (gate.disableCollidersOnOpen)
                {
                    SetGateCollidersEnabled(gate.gateObject, false);
                }
                Vector3 openTarget = GetCachedInitialPosition(gate.gateObject.transform) + gate.slideOffset;
                yield return MoveTransformSmoothRoutine(gate.gateObject.transform, openTarget, gate.slideDuration);
                if (gate.deactivateObjectAfterSlideOpen && gate.gateObject != null)
                {
                    gate.gateObject.SetActive(false);
                }
                break;

            case GateOperation.SlideClose:
                Vector3 closedTarget = GetCachedInitialPosition(gate.gateObject.transform);
                yield return MoveTransformSmoothRoutine(gate.gateObject.transform, closedTarget, gate.slideDuration);
                if (gate.enableCollidersOnClose)
                {
                    SetGateCollidersEnabled(gate.gateObject, true);
                }
                break;

            case GateOperation.AnimatorTriggerOnly:
                if (gate.disableCollidersOnOpen)
                {
                    SetGateCollidersEnabled(gate.gateObject, false);
                }
                break;
        }
    }

    private IEnumerator ExecuteCutscenePhaseRoutine()
    {
        if (cutsceneDirector == null)
        {
            cutsceneDirector = CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>();
        }

        if (cutsceneDirector == null)
        {
            Debug.LogWarning("[LevelEventTrigger2D] No se encontró CutsceneDirector2D en la escena.");
            yield break;
        }

        if (waitIfDirectorBusy)
        {
            while (cutsceneDirector != null && cutsceneDirector.IsPlayingCutscene && !cutsceneDirector.IsAwaitingChainContinuation && !cutsceneDirector.IsOutroPlaying)
            {
                yield return null;
            }
        }

        if (cutsceneDirector == null || cutsceneDirector.IsOutroPlaying) yield break;

        if (waitForCutsceneToFinish)
        {
            yield return cutsceneDirector.PlaySequenceRoutine(cutsceneSequence);
        }
        else
        {
            cutsceneDirector.PlaySequence(cutsceneSequence);
        }

        if (delayAfterCutscene > 0f)
        {
            yield return new WaitForSeconds(delayAfterCutscene);
        }
    }

    private IEnumerator MoveTransformSmoothRoutine(Transform target, Vector3 destination, float duration)
    {
        if (target == null) yield break;

        Vector3 startPos = target.position;
        if (duration <= 0.001f)
        {
            target.position = destination;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && target != null)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            target.position = Vector3.Lerp(startPos, destination, p);
            yield return null;
        }

        if (target != null)
        {
            target.position = destination;
        }
    }

    private void CacheGatePositions()
    {
        cachedGateInitialPositions.Clear();
        if (gateActions == null) return;

        for (int i = 0; i < gateActions.Length; i++)
        {
            GateControlEntry gate = gateActions[i];
            if (gate != null && gate.gateObject != null)
            {
                Transform t = gate.gateObject.transform;
                if (!cachedGateInitialPositions.ContainsKey(t))
                {
                    cachedGateInitialPositions[t] = t.position;
                }
            }
        }
    }

    private Vector3 GetCachedInitialPosition(Transform gateTransform)
    {
        if (cachedGateInitialPositions.TryGetValue(gateTransform, out Vector3 cached))
        {
            return cached;
        }

        cachedGateInitialPositions[gateTransform] = gateTransform.position;
        return gateTransform.position;
    }

    private static void TriggerGateAnimator(GateControlEntry gate)
    {
        if (string.IsNullOrEmpty(gate.animatorTrigger)) return;

        Animator anim = gate.gateObject.GetComponent<Animator>();
        if (anim != null)
        {
            anim.SetTrigger(gate.animatorTrigger);
        }
    }

    private static void SetGateCollidersEnabled(GameObject gateObject, bool enabledState)
    {
        Collider2D[] colliders = gateObject.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null) colliders[i].enabled = enabledState;
        }
    }

    private static void UpdateGateIndicatorLights(GateControlEntry gate)
    {
        if (gate.gateIndicatorLights == null) return;

        for (int i = 0; i < gate.gateIndicatorLights.Length; i++)
        {
            Light2D light2D = gate.gateIndicatorLights[i];
            if (light2D != null)
            {
                light2D.enabled = true;
                light2D.color = gate.gateIndicatorTargetColor;
            }
        }
    }

    private static float GetFirstValidLightIntensity(Light2D[] lights, float fallback)
    {
        if (lights == null) return fallback;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) return lights[i].intensity;
        }
        return fallback;
    }

    private static ChainPhase[] GetOrderedPhases(TriggerChainOrder order)
    {
        switch (order)
        {
            case TriggerChainOrder.LightsThenEnemiesThenCutsceneThenGates:
                return new[] { ChainPhase.Lights, ChainPhase.Enemies, ChainPhase.Cutscene, ChainPhase.Gates };

            case TriggerChainOrder.CutsceneThenLightsThenEnemiesThenGates:
                return new[] { ChainPhase.Cutscene, ChainPhase.Lights, ChainPhase.Enemies, ChainPhase.Gates };

            case TriggerChainOrder.LightsThenEnemiesThenGatesThenCutscene:
                return new[] { ChainPhase.Lights, ChainPhase.Enemies, ChainPhase.Gates, ChainPhase.Cutscene };

            case TriggerChainOrder.LightsThenCutsceneThenEnemiesThenGates:
            default:
                return new[] { ChainPhase.Lights, ChainPhase.Cutscene, ChainPhase.Enemies, ChainPhase.Gates };
        }
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D col = boxCollider != null ? boxCollider : GetComponent<BoxCollider2D>();
        if (col == null) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = gizmoColor;
        Gizmos.DrawCube(col.offset, col.size);

        Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.9f);
        Gizmos.DrawWireCube(col.offset, col.size);

        Gizmos.matrix = previousMatrix;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position;

        if (triggerLights && targetLights != null)
        {
            Gizmos.color = Color.red;
            foreach (Light2D l in targetLights)
            {
                if (l != null) Gizmos.DrawLine(origin, l.transform.position);
            }
        }

        if (triggerEnemyWaves && enemyWaves != null)
        {
            Gizmos.color = Color.magenta;
            foreach (EnemyWaveEntry wave in enemyWaves)
            {
                if (wave?.hiddenEnemies == null) continue;
                foreach (GameObject enemy in wave.hiddenEnemies)
                {
                    if (enemy != null) Gizmos.DrawLine(origin, enemy.transform.position);
                }
            }
        }

        if (triggerGates && gateActions != null)
        {
            Gizmos.color = Color.green;
            foreach (GateControlEntry gate in gateActions)
            {
                if (gate?.gateObject != null) Gizmos.DrawLine(origin, gate.gateObject.transform.position);
            }
        }

        if (triggerCutscene && cutsceneSequence != null && cutsceneSequence.cameraTarget != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(origin, cutsceneSequence.cameraTarget.position);
        }
    }
}
