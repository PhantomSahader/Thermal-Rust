using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
public class ThermalPostProcess2D : MonoBehaviour
{
    public static ThermalPostProcess2D Instance { get; private set; }

    [Header("Post-Procesado URP Reactivo")]
    [SerializeField] private float baseBloomIntensity = 1.15f;
    [SerializeField] private float fusionBloomIntensity = 2.05f;
    [SerializeField] private float baseChromaticAberration = 0.04f;

    private GameObject volumeHostObject;
    private Volume globalVolume;
    private VolumeProfile runtimeProfile;
    private Bloom bloomComponent;
    private ChromaticAberration chromaticComponent;
    private ColorAdjustments colorComponent;
    private ThermalIgnitionSkill2D playerFusionSkill;
    private Camera cachedMainCamera;

    private float chromaticPulse;
    private bool isTearingDown;
    private bool isQuitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private static bool IsVolumeAlive(Volume volume)
    {
        if (ReferenceEquals(volume, null) || volume == null) return false;
        GameObject host = volume.gameObject;
        return !ReferenceEquals(host, null) && host != null;
    }

    private void Awake()
    {
        if (!ReferenceEquals(Instance, null) && Instance != null && Instance != this)
        {
            isTearingDown = true;
            enabled = false;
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
        if (!gameObject.scene.isLoaded) return;
        if (!IsVolumeAlive(globalVolume)) return;

        globalVolume.enabled = true;
    }

    private void OnDisable()
    {
        // Durante la descarga de escena o salida de Play Mode no se debe tocar el Volume:
        // puede haber sido destruido antes en el orden de teardown de Unity 6.3.
        if (isTearingDown || isQuitting) return;
        if (!gameObject.scene.isLoaded) return;

        if (!IsVolumeAlive(globalVolume))
        {
            globalVolume = null;
            return;
        }

        globalVolume.enabled = false;
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
        isTearingDown = true;
        ReleaseReferencesForTeardown(destroyRuntimeHostAndProfile: false);
    }

    private void OnDestroy()
    {
        isTearingDown = true;

        // Solo destruimos manualmente si el componente fue removido con la escena aún activa en juego;
        // si la escena ya se está descargando o cerrando Play Mode, evitamos tocar un Volume ya destruido.
        bool removedDuringLiveScene = !isQuitting && gameObject.scene.isLoaded;
        ReleaseReferencesForTeardown(destroyRuntimeHostAndProfile: removedDuringLiveScene);

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (isTearingDown || isQuitting) return;
        if (!gameObject.scene.isLoaded) return;
        if (!IsVolumeAlive(globalVolume) || runtimeProfile == null) return;
        if (!globalVolume.enabled || globalVolume.sharedProfile == null) return;

        if (playerFusionSkill == null && PlayerStats2D.Instance != null)
        {
            playerFusionSkill = PlayerStats2D.Instance.GetComponent<ThermalIgnitionSkill2D>();
        }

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
        ThermalPostProcess2D inst = Instance;
        if (ReferenceEquals(inst, null) || inst == null || inst.isTearingDown || inst.isQuitting) return;
        if (!inst.isActiveAndEnabled || !inst.gameObject.scene.isLoaded) return;
        if (!IsVolumeAlive(inst.globalVolume) || inst.runtimeProfile == null) return;

        inst.chromaticPulse = Mathf.Clamp01(Mathf.Max(inst.chromaticPulse, amount));
    }

    public static void NotifySceneTransitionStarting()
    {
        ThermalPostProcess2D inst = Instance;
        if (ReferenceEquals(inst, null) || inst == null) return;
        inst.PrepareForSceneUnload();
    }

    public void PrepareForSceneUnload()
    {
        if (isTearingDown) return;
        isTearingDown = true;

        ReleaseReferencesForTeardown(destroyRuntimeHostAndProfile: !isQuitting && gameObject.scene.isLoaded);

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    private void SetupCameraAndVolume()
    {
        if (isTearingDown || isQuitting) return;

        cachedMainCamera = Camera.main;
        if (cachedMainCamera != null && cachedMainCamera.gameObject != null)
        {
            UniversalAdditionalCameraData camData = cachedMainCamera.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
            }
        }

        // Creamos el Volume en un host hijo dedicado y oculto al Inspector para:
        // 1) No competir jamás con otros componentes en ThermalRust_SceneSystems.
        // 2) Evitar que VolumeEditor (UIToolkit IMGUIContainer en Unity 6.3) inspeccione un Volume
        //    efímero de runtime y lance MissingReferenceException al pulsar Stop.
        volumeHostObject = new GameObject("ThermalPostProcess_VolumeHost");
        volumeHostObject.transform.SetParent(transform, false);
        volumeHostObject.hideFlags = HideFlags.HideInHierarchy;

        globalVolume = volumeHostObject.AddComponent<Volume>();
        if (!IsVolumeAlive(globalVolume)) return;

        globalVolume.hideFlags = HideFlags.HideInInspector;
        globalVolume.isGlobal = true;
        globalVolume.priority = 20f;
        globalVolume.weight = 1f;

        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        if (runtimeProfile == null) return;
        runtimeProfile.name = "ThermalPostProcess_RuntimeProfile";
        runtimeProfile.hideFlags = HideFlags.HideInInspector;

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

    private void ReleaseReferencesForTeardown(bool destroyRuntimeHostAndProfile)
    {
        bloomComponent = null;
        chromaticComponent = null;
        colorComponent = null;
        playerFusionSkill = null;
        cachedMainCamera = null;

        Volume vol = globalVolume;
        GameObject host = volumeHostObject;
        VolumeProfile profile = runtimeProfile;

        globalVolume = null;
        volumeHostObject = null;
        runtimeProfile = null;

        if (destroyRuntimeHostAndProfile)
        {
            if (IsVolumeAlive(vol))
            {
                vol.enabled = false;
                vol.sharedProfile = null;
            }

            if (!ReferenceEquals(host, null) && host != null)
            {
                Destroy(host);
            }
        }

        if (!isQuitting && !ReferenceEquals(profile, null) && profile != null)
        {
            Destroy(profile);
        }
    }
}
