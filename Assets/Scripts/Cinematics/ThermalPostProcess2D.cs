using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class ThermalPostProcess2D : MonoBehaviour
{
    public static ThermalPostProcess2D Instance { get; private set; }

    [Header("Post-Procesado URP Reactivo")]
    [SerializeField] private float baseBloomIntensity = 1.15f;
    [SerializeField] private float fusionBloomIntensity = 2.05f;
    [SerializeField] private float baseChromaticAberration = 0.04f;

    private Volume globalVolume;
    private VolumeProfile runtimeProfile;
    private Bloom bloomComponent;
    private ChromaticAberration chromaticComponent;
    private ColorAdjustments colorComponent;
    private ThermalIgnitionSkill2D playerFusionSkill;
    private Camera cachedMainCamera;

    private float chromaticPulse;
    private bool createdRuntimeVolume;
    private bool isTearingDown;
    private bool isQuitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (gameObject.GetComponents<Component>().Length <= 2)
            {
                Destroy(gameObject);
            }
            else
            {
                Destroy(this);
            }
            return;
        }

        isTearingDown = false;
        isQuitting = false;
        Instance = this;
        SetupCameraAndVolume();
    }

    private void OnEnable()
    {
        if (isTearingDown || isQuitting) return;
        if (globalVolume == null) return;

        globalVolume.enabled = true;
    }

    private void OnDisable()
    {
        if (globalVolume == null) return;

        globalVolume.enabled = false;
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
        isTearingDown = true;
        CleanupVolumeAndReferences();
    }

    private void OnDestroy()
    {
        isTearingDown = true;
        CleanupVolumeAndReferences();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (isTearingDown || isQuitting) return;
        if (globalVolume == null || runtimeProfile == null) return;

        if (playerFusionSkill == null && PlayerStats2D.Instance != null)
        {
            playerFusionSkill = PlayerStats2D.Instance.GetComponent<ThermalIgnitionSkill2D>();
        }

        if (globalVolume == null || !globalVolume.enabled || globalVolume.sharedProfile == null) return;

        bool fusion = playerFusionSkill != null && playerFusionSkill.IsFusionActive;
        bool outro = CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsOutroPlaying;

        if (bloomComponent != null)
        {
            float targetBloom = outro ? 3.2f : (fusion ? fusionBloomIntensity : baseBloomIntensity);
            bloomComponent.intensity.value = Mathf.Lerp(bloomComponent.intensity.value, targetBloom, Time.unscaledDeltaTime * 5f);
        }

        if (chromaticComponent != null)
        {
            chromaticPulse = Mathf.MoveTowards(chromaticPulse, 0f, Time.unscaledDeltaTime * 2.4f);
            chromaticComponent.intensity.value = Mathf.Clamp01(baseChromaticAberration + chromaticPulse);
        }

        if (colorComponent != null)
        {
            float targetSat = fusion ? 26f : 12f;
            colorComponent.saturation.value = Mathf.Lerp(colorComponent.saturation.value, targetSat, Time.unscaledDeltaTime * 5f);
        }
    }

    public static void PulseChromatic(float amount)
    {
        if (Instance == null || Instance.isTearingDown || Instance.isQuitting) return;
        if (Instance.globalVolume == null || Instance.runtimeProfile == null) return;

        Instance.chromaticPulse = Mathf.Clamp01(Mathf.Max(Instance.chromaticPulse, amount));
    }

    private void SetupCameraAndVolume()
    {
        cachedMainCamera = Camera.main;
        if (cachedMainCamera != null)
        {
            UniversalAdditionalCameraData camData = cachedMainCamera.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
            }
        }

        globalVolume = GetComponent<Volume>();
        if (globalVolume == null)
        {
            globalVolume = gameObject.AddComponent<Volume>();
            createdRuntimeVolume = true;
        }

        if (globalVolume == null) return;

        globalVolume.isGlobal = true;
        globalVolume.priority = 20f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        if (runtimeProfile == null) return;

        globalVolume.sharedProfile = runtimeProfile;

        bloomComponent = runtimeProfile.Add<Bloom>(true);
        bloomComponent.threshold.Override(0.82f);
        bloomComponent.intensity.Override(baseBloomIntensity);
        bloomComponent.scatter.Override(0.66f);

        chromaticComponent = runtimeProfile.Add<ChromaticAberration>(true);
        chromaticComponent.intensity.Override(baseChromaticAberration);

        colorComponent = runtimeProfile.Add<ColorAdjustments>(true);
        colorComponent.contrast.Override(14f);
        colorComponent.saturation.Override(12f);
    }

    private void CleanupVolumeAndReferences()
    {
        bloomComponent = null;
        chromaticComponent = null;
        colorComponent = null;
        playerFusionSkill = null;
        cachedMainCamera = null;

        if (globalVolume != null)
        {
            globalVolume.enabled = false;
            globalVolume.sharedProfile = null;
            if (createdRuntimeVolume && !isQuitting)
            {
                Destroy(globalVolume);
            }
            globalVolume = null;
        }

        createdRuntimeVolume = false;

        if (runtimeProfile != null)
        {
            Destroy(runtimeProfile);
            runtimeProfile = null;
        }
    }
}
