using UnityEngine;
using UnityEngine.Rendering.Universal;

public class LasCalderasDemoSetup2D : MonoBehaviour
{
    [Header("Construcción Manual de la Demo (Desactivado por defecto al pulsar Play)")]
    [Tooltip("Desactivado por defecto para no generar plataformas ni enemigos encima de tu escena actual. Actívalo únicamente desde el menú superior ThermalRust si deseas probar el Mega-Nivel procedural.")]
    [SerializeField] private bool buildSectorOnAwake = false;
    [SerializeField] private bool showInteractiveTitleScreen = true;
    [SerializeField] private float gameplayCameraOrthoSize = 13.5f;
    [SerializeField] private Color cameraBackgroundColor = new Color(0.032f, 0.038f, 0.052f, 1f);
    [SerializeField] private Color globalAmbientColor = new Color(0.64f, 0.74f, 0.90f, 1f);
    [Range(0.05f, 1f)]
    [SerializeField] private float globalAmbientIntensity = 0.34f;

    [Header("Sprites Opcionales")]
    [SerializeField] private Sprite ciberSecSprite;
    [SerializeField] private Sprite kaelPortraitSprite;
    [SerializeField] private Sprite vesperPortraitSprite;

    private Material litSpriteMaterial;
    private Sprite steelBlockSprite;
    private Sprite hazardStripeSprite;
    private Sprite backdropPanelSprite;
    private Sprite flatWhiteSprite;
    private int groundLayer = 6;
    private bool built;

    private Transform levelRoot;
    private Camera mainCam;
    private float emberSpawnTimer;

    private void Awake()
    {
        if (!Application.isPlaying) return;

        // Inicio automático desactivado salvo que haya sido habilitado manualmente desde el menú ThermalRust
        if (!buildSectorOnAwake) return;

        Transform existingPreview = transform.Find("Sector02_WorldGeometry");
        if (existingPreview != null)
        {
            Destroy(existingPreview.gameObject);
            built = false;
        }

        if (!built)
        {
            BuildFullPlayableDemo();
        }
    }

    public void TriggerManualBuildFromMenu(bool enableOnPlay)
    {
        buildSectorOnAwake = enableOnPlay;
        if (Application.isPlaying)
        {
            Transform existing = transform.Find("Sector02_WorldGeometry");
            if (existing != null)
            {
                Destroy(existing.gameObject);
            }
            built = false;
            BuildFullPlayableDemo();
        }
        else
        {
            RebuildInEditorPreview();
        }
    }

    public void RebuildInEditorPreview()
    {
        Transform existing = transform.Find("Sector02_WorldGeometry");
        if (existing != null)
        {
            DestroyImmediate(existing.gameObject);
        }
        built = false;
        BuildFullPlayableDemo();
    }

    private void Update()
    {
        if (!built || !Application.isPlaying) return;

        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        emberSpawnTimer += Time.deltaTime;
        if (emberSpawnTimer >= 0.14f)
        {
            emberSpawnTimer = 0f;
            SpawnAmbientBackgroundEmber();
        }
    }

    public void BuildFullPlayableDemo()
    {
        if (built) return;
        built = true;

        int namedGround = LayerMask.NameToLayer("Ground");
        if (namedGround >= 0) groundLayer = namedGround;

        LoadCharacterSpritesFromSceneIfNeeded();
        CaptureLitMaterialFromScene();
        GenerateProceduralIndustrialSprites();

        levelRoot = new GameObject("Sector02_WorldGeometry").transform;
        levelRoot.SetParent(transform, false);

        SetupCoreManagersAndPlayer();
        ConfigureAtmosphereAndCamera();

        Light2D[] introSpotLights = BuildZone0_InsertionDock();
        BuildZone1_SlagFoundryWalkway();
        BuildZone2_PressureLockAmbush();
        BuildZone3_TurbineLiftShaft();
        Light2D[] coreOverloadLights = BuildZone4_ThermalCoreBossAndExtraction();

        BuildIndustrialBackdropScenery();

        CutsceneDirector2D director = CutsceneDirector2D.Instance ?? FindFirstObjectByType<CutsceneDirector2D>();
        if (director == null)
        {
            GameObject dirObj = new GameObject("CutsceneDirector2D");
            dirObj.transform.SetParent(levelRoot, false);
            director = dirObj.AddComponent<CutsceneDirector2D>();
        }

        director.ConfigureRuntimeIntroAndOutro(
            introSpotLights,
            coreOverloadLights,
            "SECTOR 02 // LAS CALDERAS",
            "LAS CALDERAS TÉRMICAS",
            "PRESIÓN CRÍTICA — BLOQUEO TÁCTICO CIBER-SEC ACTIVO");

        if (showInteractiveTitleScreen && Application.isPlaying)
        {
            director.SetDeferIntroOnStart(true);
            GameObject titleObj = new GameObject("PixelTitleScreen_Manager");
            titleObj.transform.SetParent(levelRoot, false);
            titleObj.AddComponent<PixelTitleScreen2D>();
        }
    }

    private void SetupCoreManagersAndPlayer()
    {
        if (!Application.isPlaying) return;

        ThermalAudioSFX2D.EnsureInstance();
        ScreenFeedback2D.EnsureInstance();
        TacticalToastManager2D.EnsureInstance();

        PlayerMovement2D player = FindFirstObjectByType<PlayerMovement2D>();
        if (player != null)
        {
            PlayerStats2D stats = player.GetComponent<PlayerStats2D>();
            if (stats == null)
            {
                stats = player.gameObject.AddComponent<PlayerStats2D>();
            }
            stats.TotalDataCoresInSector = 3;
            stats.SetObjective("HABLA CON KAEL O AVANZA POR LAS PASARELAS TÉRMICAS ▸");

            if (player.GetComponent<ThermalIgnitionSkill2D>() == null)
            {
                player.gameObject.AddComponent<ThermalIgnitionSkill2D>();
            }

            if (player.GetComponent<PlayerAcrobatics2D>() == null)
            {
                player.gameObject.AddComponent<PlayerAcrobatics2D>();
            }

            if (player.GetComponent<ThermalCombatEnhancer2D>() == null)
            {
                player.gameObject.AddComponent<ThermalCombatEnhancer2D>();
            }

            if (FindFirstObjectByType<CompanionDroneChispa2D>() == null)
            {
                GameObject chispaObj = new GameObject("CompanionDrone_CHISPA02");
                chispaObj.AddComponent<CompanionDroneChispa2D>();
            }

            if (player.transform.Find("VesperRimLight2D") == null)
            {
                GameObject rimObj = new GameObject("VesperRimLight2D");
                rimObj.transform.SetParent(player.transform, false);
                rimObj.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                Light2D rim = rimObj.AddComponent<Light2D>();
                rim.lightType = Light2D.LightType.Point;
                rim.pointLightInnerRadius = 1.5f;
                rim.pointLightOuterRadius = 9.5f;
                rim.color = new Color(1f, 0.78f, 0.56f, 1f);
                rim.intensity = 0.72f;
            }
        }

        if (FindFirstObjectByType<ThermalHUD2D>() == null)
        {
            GameObject hudObj = new GameObject("ThermalHUD_Manager");
            hudObj.AddComponent<ThermalHUD2D>();
        }

        if (FindFirstObjectByType<PixelRetroCamera2D>() == null)
        {
            GameObject pixelCamObj = new GameObject("PixelRetroCamera_Manager");
            pixelCamObj.AddComponent<PixelRetroCamera2D>();
        }

        if (FindFirstObjectByType<ThermalPostProcess2D>() == null)
        {
            GameObject postObj = new GameObject("ThermalPostProcess_Manager");
            postObj.AddComponent<ThermalPostProcess2D>();
        }

        if (FindFirstObjectByType<TacticalPhotoMode2D>() == null)
        {
            GameObject photoObj = new GameObject("TacticalPhotoMode_Manager");
            photoObj.AddComponent<TacticalPhotoMode2D>();
        }

        if (FindFirstObjectByType<VirtropolisLivingWorld2D>() == null)
        {
            GameObject worldLifeObj = new GameObject("VirtropolisLivingWorld_Manager");
            worldLifeObj.transform.SetParent(levelRoot, false);
            worldLifeObj.AddComponent<VirtropolisLivingWorld2D>();
        }

        TacticalPauseMenu2D pauseMenu = FindFirstObjectByType<TacticalPauseMenu2D>();
        if (pauseMenu == null)
        {
            GameObject pauseObj = new GameObject("TacticalPause_Manager");
            pauseMenu = pauseObj.AddComponent<TacticalPauseMenu2D>();
        }

        pauseMenu.RegisterZoneWarpPoints(new[]
        {
            new TacticalPauseMenu2D.ZoneWarpPoint
            {
                label = "Zona 0: Muelle de Inserción y Kael",
                worldPosition = new Vector3(1.0f, 2.8f, 0f),
                objectiveHint = "HABLA CON KAEL O AVANZA POR LAS PASARELAS TÉRMICAS ▸"
            },
            new TacticalPauseMenu2D.ZoneWarpPoint
            {
                label = "Zona 1: Foso de Escoria y Fundición",
                worldPosition = new Vector3(26.5f, 2.8f, 0f),
                objectiveHint = "SUPERA EL FOSO DE ESCORIA Y BUSCA NÚCLEOS DE DATOS ▸"
            },
            new TacticalPauseMenu2D.ZoneWarpPoint
            {
                label = "Zona 2: Emboscada Esclusa de Presión",
                worldPosition = new Vector3(96.0f, 2.8f, 0f),
                objectiveHint = "CRUZA LA ESCLUSA DE PRESIÓN CIBER-SEC ▸"
            },
            new TacticalPauseMenu2D.ZoneWarpPoint
            {
                label = "Zona 3: Pozo de Turbinas Hidráulicas",
                worldPosition = new Vector3(164.0f, 2.8f, 0f),
                objectiveHint = "ASCIENDE POR EL POZO DE TURBINAS HACIA EL NÚCLEO ▸"
            },
            new TacticalPauseMenu2D.ZoneWarpPoint
            {
                label = "Zona 4: Cámara del Jefe Centinela",
                worldPosition = new Vector3(236.5f, 6.8f, 0f),
                objectiveHint = "DERROTA AL CENTINELA Y ACTIVA LA EXTRACCIÓN ▸"
            }
        });
    }

    private void ConfigureAtmosphereAndCamera()
    {
        mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.backgroundColor = cameraBackgroundColor;
            if (mainCam.orthographic && gameplayCameraOrthoSize > 5f)
            {
                mainCam.orthographicSize = gameplayCameraOrthoSize;
            }
        }

        Light2D[] lights = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].lightType == Light2D.LightType.Global)
            {
                lights[i].color = globalAmbientColor;
                lights[i].intensity = globalAmbientIntensity;
            }
        }
    }

    private Light2D[] BuildZone0_InsertionDock()
    {
        CreateSolidDeck("DockDeck_Main", -16f, 28f, -2.5f, 2.5f);
        CreateSolidWall("WestBulkheadWall", -17.5f, -14.5f, -6f, 22f);
        CreateHazardTrim("DockEdgeTrim", 24f, 28f, -2.85f, 0.45f);
        CreateDecorBeam("DockCeilingGantry", -15f, 28f, 16.5f, 1.4f, new Color(0.14f, 0.16f, 0.20f, 1f), -4);

        float[] spotXs = { -5f, 2.5f, 10.5f, 20.5f };
        Light2D[] introSpots = new Light2D[spotXs.Length];
        for (int i = 0; i < spotXs.Length; i++)
        {
            introSpots[i] = CreateOverheadSpotLight($"DockSpotLight_{i + 1}", new Vector3(spotXs[i], 15.6f, 0f), new Color(1f, 0.72f, 0.44f, 1f), 2.15f, 24f, 76f);
        }

        CreatePointGlow("DockUnderFurnaceGlow", new Vector3(5f, -5.2f, 0f), new Color(1f, 0.38f, 0.08f, 1f), 1.6f, 14f);
        CreateWorldSign("Sign_Zone0", new Vector3(-6.5f, 5.2f, 0f), "MUELLE 02 // LAS CALDERAS\n▸ ACCESO AL NÚCLEO");

        CreateLoreDatapad(
            "Datapad_ManualTactico",
            new Vector3(-8.5f, -2.5f, 0f),
            "MANUAL TR-07 // TÁCTICAS DE CAMPO",
            new[]
            {
                "CONSEJO DE KAEL 1: Tu hoja térmica puede DESVIAR (Parry) los orbes de plasma de CIBER-SEC si golpeas justo antes del impacto.",
                "CONSEJO DE KAEL 2: Usa [F] en anclajes magnéticos aéreos, hackea torretas con [E] o golpes sobrecargados, y pulsa [F3] para el Modo Foto."
            });

        GameObject contractObj = new GameObject("MercenaryContractTerminal");
        contractObj.transform.SetParent(levelRoot, false);
        contractObj.transform.position = new Vector3(19.2f, -2.5f, 0f);
        contractObj.AddComponent<ThermalContractTerminal2D>();

        return introSpots;
    }

    private void BuildZone1_SlagFoundryWalkway()
    {
        CreateSolidDeck("SlagBasinFloor", 27f, 68f, -9.5f, 2.5f);
        CreateMoltenSlagHazard("MoltenSlagPit_Zone1", 28.5f, 66.5f, -8.2f, 2.2f, 20f);

        CreateSolidDeck("Catwalk_1A", 33f, 46f, 0.2f, 1.8f);
        CreateHazardTrim("Catwalk_1A_Trim", 33f, 46f, 0.0f, 0.35f);
        ThermalHazard2D jet1A = CreateSteamJet("SteamJet_1A", new Vector3(39.5f, 0.35f, 0f), Vector2.up, 8.5f, idle: 2.1f, warn: 0.85f, blast: 1.3f, offset: 0.4f);
        CreateConduitValveSwitch("ConduitValve_1A", new Vector3(35.5f, 7.6f, 0f), new[] { jet1A });

        CreateSolidDeck("Catwalk_1B", 51.5f, 66f, 2.4f, 1.8f);
        SpawnTrooper("CiberSec_Patrol_1B", new Vector3(59f, 7.6f, 0f), 55f, leftDist: 5.5f, rightDist: 5.5f);

        CreateSolidDeck("SecretGirder_Core1", 38f, 51f, 10.2f, 1.4f);
        CreateGrappleAnchor("Grapple_Zone1_Secret", new Vector3(45.5f, 14.2f, 0f));
        SpawnParentedPickup(new Vector3(44.5f, 12.4f, 0f), ThermalPickup2D.PickupKind.DataCore);
        SpawnParentedPickup(new Vector3(41f, 12.1f, 0f), ThermalPickup2D.PickupKind.ThermalOvercharge, 45f);

        CreateSolidDeck("FoundryLowerDeck", 66f, 95f, -2.5f, 2.8f);
        CreateOverheadSpotLight("FoundrySpot_1", new Vector3(79f, 16f, 0f), new Color(1f, 0.62f, 0.32f, 1f), 1.9f, 23f, 74f);

        SpawnTrooper("CiberSec_FoundryGuard", new Vector3(78f, 2.7f, 0f), 65f, leftDist: 8f, rightDist: 8f);
        SpawnDrone("CiberSec_FoundryDrone", new Vector3(84f, 7.5f, 0f), 45f, leftDist: 9f, rightDist: 7f);
        CreateVolatileBarrel("Barrel_FoundryDeck", new Vector3(75.5f, -2.5f, 0f));

        SpawnParentedPickup(new Vector3(91.5f, -0.5f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 30f);
        CreateUpgradeForge("ThermalForge_Zone1", new Vector3(88.0f, -2.5f, 0f));
        CreateSupplyCrateCluster(new Vector3(71.5f, -1.0f, 0f), 2);
        CreateWorldSign("Sign_Zone1", new Vector3(70f, 3.8f, 0f), "PRECAUCIÓN: VAPOR A ALTA PRESIÓN\nESCLUSA TÁCTICA A 25m ▸");
    }

    private void BuildZone2_PressureLockAmbush()
    {
        CreateSolidDeck("PressureLock_ArenaFloor", 94f, 162f, -2.5f, 3.0f);
        CreateDecorBeam("PressureLock_Ceiling", 94f, 156f, 19.5f, 1.8f, new Color(0.13f, 0.15f, 0.19f, 1f), -3);

        CreateSolidDeck("ArenaPlatform_Left", 106f, 117f, 4.2f, 1.4f);
        CreateSolidDeck("ArenaPlatform_Right", 130f, 141f, 4.2f, 1.4f);
        CreateVolatileBarrel("Barrel_ArenaLeft", new Vector3(114.5f, 4.2f, 0f));
        CreateVolatileBarrel("Barrel_ArenaRight", new Vector3(132.5f, 4.2f, 0f));
        CreateGrappleAnchor("Grapple_ArenaCenter", new Vector3(123.5f, 12.8f, 0f));
        CreateHackableTurret("Turret_ArenaSupport", new Vector3(109.0f, 5.8f, 0f));

        Light2D[] arenaLights =
        {
            CreateOverheadSpotLight("ArenaAlertLight_1", new Vector3(106f, 18.2f, 0f), new Color(0.75f, 0.85f, 1f, 1f), 1.6f, 25f, 82f),
            CreateOverheadSpotLight("ArenaAlertLight_2", new Vector3(124f, 18.2f, 0f), new Color(0.75f, 0.85f, 1f, 1f), 1.6f, 25f, 82f),
            CreateOverheadSpotLight("ArenaAlertLight_3", new Vector3(142f, 18.2f, 0f), new Color(0.75f, 0.85f, 1f, 1f), 1.6f, 25f, 82f)
        };

        GameObject blastGate = CreateBlastGate("BlastGate_EastLock", new Vector3(152f, 7.8f, 0f), new Vector2(3.2f, 20.6f), out Light2D gateStatusLight);

        GameObject w1EnemyA = SpawnTrooper("Ambush_W1_TrooperA", new Vector3(120f, 2.7f, 0f), 65f, 9f, 9f).gameObject;
        GameObject w1EnemyB = SpawnTrooper("Ambush_W1_TrooperB", new Vector3(138f, 2.7f, 0f), 65f, 8f, 8f).gameObject;
        w1EnemyA.SetActive(false);
        w1EnemyB.SetActive(false);

        GameObject w2EnemyA = SpawnTrooper("Ambush_W2_HeavyTrooper", new Vector3(135f, 9.4f, 0f), 85f, 6f, 6f).gameObject;
        GameObject w2DroneA = SpawnDrone("Ambush_W2_DroneA", new Vector3(114f, 10.5f, 0f), 50f, 8f, 10f).gameObject;
        GameObject w2DroneB = SpawnDrone("Ambush_W2_DroneB", new Vector3(140f, 11.2f, 0f), 50f, 10f, 8f).gameObject;
        w2EnemyA.SetActive(false);
        w2DroneA.SetActive(false);
        w2DroneB.SetActive(false);

        Transform gateFocus = new GameObject("AmbushCameraFocus").transform;
        gateFocus.SetParent(levelRoot, false);
        gateFocus.position = new Vector3(142f, 4.5f, 0f);

        GameObject triggerObj = new GameObject("LevelTrigger_PressureLockAmbush");
        triggerObj.transform.SetParent(levelRoot, false);
        triggerObj.transform.position = new Vector3(101f, 4.5f, 0f);
        BoxCollider2D trigCol = triggerObj.AddComponent<BoxCollider2D>();
        trigCol.isTrigger = true;
        trigCol.size = new Vector2(4.5f, 15f);

        LevelEventTrigger2D ambushTrigger = triggerObj.AddComponent<LevelEventTrigger2D>();

        var waves = new[]
        {
            new LevelEventTrigger2D.EnemyWaveEntry
            {
                waveName = "Oleada 1 - Patrulla de Bloqueo",
                hiddenEnemies = new[] { w1EnemyA, w1EnemyB },
                delayBeforeWave = 0.1f,
                staggerBetweenEnemies = 0.2f,
                enableDisabledComponents = true,
                waitUntilWaveCleared = true
            },
            new LevelEventTrigger2D.EnemyWaveEntry
            {
                waveName = "Oleada 2 - Refuerzos Aéreos",
                hiddenEnemies = new[] { w2EnemyA, w2DroneA, w2DroneB },
                delayBeforeWave = 0.35f,
                staggerBetweenEnemies = 0.2f,
                enableDisabledComponents = true,
                waitUntilWaveCleared = true
            }
        };

        var gates = new[]
        {
            new LevelEventTrigger2D.GateControlEntry
            {
                gateName = "Compuerta Esclusa Este",
                gateObject = blastGate,
                operation = LevelEventTrigger2D.GateOperation.SlideOpen,
                slideOffset = new Vector3(0f, 15.8f, 0f),
                slideDuration = 1.05f,
                disableCollidersOnOpen = true,
                gateIndicatorLights = new[] { gateStatusLight },
                gateIndicatorTargetColor = new Color(0.2f, 1f, 0.5f, 1f)
            }
        };

        var ambushCutscene = new CutsceneSequenceConfig
        {
            useLetterbox = true,
            lockPlayerControl = true,
            cameraTarget = gateFocus,
            cameraMoveDuration = 0.7f,
            holdOnTargetDuration = 0.35f,
            returnCameraToPlayer = true,
            cameraReturnDuration = 0.65f,
            playDialogue = true,
            speakerName = "KAEL // ENLACE TR-COM",
            speakerPortrait = kaelPortraitSprite,
            dialogueLines = new[]
            {
                "¡Cuidado, Vesper! CIBER-SEC acaba de sellar la esclusa de presión.",
                "Elimina a las unidades de bloqueo para liberar los pistones hidráulicos de la compuerta."
            },
            waitForDialogueToClose = true
        };

        ambushTrigger.ConfigureRuntimeTrigger(
            LevelEventTrigger2D.TriggerChainOrder.LightsThenCutsceneThenEnemiesThenGates,
            arenaLights,
            new Color(1f, 0.14f, 0.10f, 1f),
            2.35f,
            pulseAlert: true,
            waves,
            gates,
            waitWavesBeforeGates: true,
            ambushCutscene);

        ambushTrigger.AddRuntimeCallbacks(
            () => PlayerStats2D.Instance?.SetObjective("¡EMBOSCADA! ELIMINA LAS 2 OLEADAS CIBER-SEC"),
            () => PlayerStats2D.Instance?.SetObjective("COMPUERTA ABIERTA — AVANZA HACIA LAS TURBINAS ▸"));

        CreateCheckpoint("Checkpoint_PostAmbush", new Vector3(158f, -2.5f, 0f), "BALIZA 01 // ESCLUSA SUPERADA", "ASCIENDE POR EL POZO DE TURBINAS HACIA EL NÚCLEO ▸");
    }

    private void BuildZone3_TurbineLiftShaft()
    {
        CreateSolidDeck("TurbineEntryDeck", 162f, 174f, -2.5f, 2.8f);
        CreateLoreDatapad(
            "Datapad_TurbineMemo",
            new Vector3(167.5f, -2.5f, 0f),
            "REGISTRO CORPORATIVO // VIRTROPOLIS",
            new[]
            {
                "AVISO DE AUDITORÍA: Se recuerda a los operarios de Las Calderas que los Núcleos de Datos extraviados se descontarán de su ración de refrigerante.",
                "Pista de mantenimiento: Quedan dos núcleos ocultos en las cotas altas de este sector. Tu radar superior pitará cuando estés a menos de 30 metros."
            });

        CreateSolidDeck("LockUpperAlcove", 156f, 167f, 8.8f, 1.4f);
        SpawnParentedPickup(new Vector3(161.5f, 11.0f, 0f), ThermalPickup2D.PickupKind.DataCore);

        CreateSolidDeck("TurbinePitFloor", 173f, 224f, -9.5f, 2.5f);
        CreateMoltenSlagHazard("MoltenSlagPit_Zone3", 174.5f, 222.5f, -8.2f, 2.2f, 22f);

        CreateMovingPlatform("HydraulicLift_1", new Vector3(179.5f, -2.2f, 0f), new Vector2(8.5f, 1.5f), new Vector3(0f, 10.5f, 0f), 6.2f);

        CreateSolidDeck("TurbineMidCatwalk", 186f, 206f, 8.2f, 1.6f);
        CreateHazardTrim("TurbineMidTrim", 186f, 206f, 8.0f, 0.35f);
        CreateOverheadSpotLight("TurbineSpot", new Vector3(196f, 23.5f, 0f), new Color(0.55f, 0.88f, 1f, 1f), 1.85f, 24f, 75f);

        ThermalHazard2D jetTurbA = CreateSteamJet("SteamJet_TurbineA", new Vector3(191.5f, 8.35f, 0f), Vector2.up, 8.0f, idle: 1.9f, warn: 0.8f, blast: 1.25f, offset: 0f);
        ThermalHazard2D jetTurbB = CreateSteamJet("SteamJet_TurbineB", new Vector3(201.0f, 8.35f, 0f), Vector2.up, 8.0f, idle: 1.9f, warn: 0.8f, blast: 1.25f, offset: 1.4f);
        CreateConduitValveSwitch("ConduitValve_Turbines", new Vector3(188.0f, 14.5f, 0f), new[] { jetTurbA, jetTurbB });
        SpawnTrooper("CiberSec_TurbineGuard", new Vector3(196.5f, 13.4f, 0f), 70f, leftDist: 4.5f, rightDist: 4.5f);
        CreateVolatileBarrel("Barrel_TurbineCatwalk", new Vector3(198.5f, 8.2f, 0f));

        CreateSolidDeck("TurbineHighCatwalk_Core3", 190f, 204f, 17.2f, 1.3f);
        CreateGrappleAnchor("Grapple_TurbineHigh", new Vector3(197f, 21.2f, 0f));
        CreateHackableTurret("Turret_TurbineGuard", new Vector3(203.8f, 9.8f, 0f));
        SpawnParentedPickup(new Vector3(197f, 19.4f, 0f), ThermalPickup2D.PickupKind.DataCore);
        SpawnParentedPickup(new Vector3(193f, 19.0f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 35f);

        CreateMovingPlatform("CargoShuttle_2", new Vector3(209.5f, 6.2f, 0f), new Vector2(8.5f, 1.5f), new Vector3(11.5f, -4.2f, 0f), 6.5f);
        SpawnDrone("CiberSec_ShaftDrone", new Vector3(215f, 13.5f, 0f), 55f, leftDist: 8f, rightDist: 8f);

        CreateSolidDeck("CoreAntechamberDeck", 223f, 240f, 1.5f, 3.0f);
        CreateCheckpoint("Checkpoint_CoreEntry", new Vector3(229f, 1.5f, 0f), "BALIZA 02 // ANTESALA DEL NÚCLEO", "DERROTA AL CENTINELA Y ACTIVA LA EXTRACCIÓN ▸");
        CreateUpgradeForge("ThermalForge_CoreEntry", new Vector3(238.2f, 1.5f, 0f));
        CreateSupplyCrateCluster(new Vector3(163.5f, -1.0f, 0f), 2);
        CreateLoreDatapad(
            "Datapad_SentinelDossier",
            new Vector3(225.2f, 1.5f, 0f),
            "EXPEDIENTE CIBER-SEC // CENTINELA IA-09",
            new[]
            {
                "UNIDAD CENTINELA IA-09: Blindaje pesado con tres patrones: Carga de Ariete, Abanico de Plasma y Salto Sísmico.",
                "Vulnerabilidad detectada: Sus abanicos de plasma pueden devolverse con tu hoja térmica y los barriles laterales perforan su coraza."
            });
        SpawnParentedPickup(new Vector3(234f, 3.5f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 45f);
        SpawnParentedPickup(new Vector3(236.5f, 3.5f, 0f), ThermalPickup2D.PickupKind.ThermalOvercharge, 60f);
    }

    private Light2D[] BuildZone4_ThermalCoreBossAndExtraction()
    {
        CreateSolidDeck("CoreChamber_MainFloor", 238f, 302f, -2.5f, 3.5f);
        CreateSolidWall("EastReactorWall", 300.5f, 304f, -6f, 25f);
        CreateDecorBeam("CoreChamber_Roof", 238f, 302f, 22.5f, 2.0f, new Color(0.12f, 0.14f, 0.18f, 1f), -3);

        CreateSolidDeck("BossSidePlatform_West", 248f, 258f, 4.4f, 1.4f);
        CreateSolidDeck("BossSidePlatform_East", 274f, 284f, 4.4f, 1.4f);
        CreateVolatileBarrel("Barrel_BossWest", new Vector3(251.5f, 4.4f, 0f));
        CreateVolatileBarrel("Barrel_BossEast", new Vector3(280.5f, 4.4f, 0f));
        CreateGrappleAnchor("Grapple_BossArenaApex", new Vector3(266.0f, 13.8f, 0f));

        CreateDecorBeam("ReactorCorePillar_A", 263f, 269f, 19f, 21.5f, new Color(0.20f, 0.12f, 0.10f, 1f), -12);
        CreateDecorBeam("ReactorCorePillar_B", 287f, 295f, 19f, 21.5f, new Color(0.14f, 0.20f, 0.26f, 1f), -12);

        Light2D[] reactorLights =
        {
            CreateOverheadSpotLight("ReactorSpot_1", new Vector3(252f, 21f, 0f), new Color(1f, 0.56f, 0.24f, 1f), 2.0f, 27f, 84f),
            CreateOverheadSpotLight("ReactorSpot_2", new Vector3(268f, 21f, 0f), new Color(1f, 0.48f, 0.18f, 1f), 2.2f, 27f, 84f),
            CreateOverheadSpotLight("ReactorSpot_3", new Vector3(286f, 21f, 0f), new Color(0.32f, 0.88f, 1f, 1f), 2.1f, 27f, 84f),
            CreatePointGlow("ReactorHeartGlow", new Vector3(266f, 6.5f, 0f), new Color(1f, 0.40f, 0.10f, 1f), 2.0f, 18f)
        };

        ThermalEnemyUnit2D boss = SpawnCoreSentinelBoss("Boss_CoreSentinel", new Vector3(270f, 4.1f, 0f));
        boss.gameObject.SetActive(false);

        GameObject terminalObj = new GameObject("ExtractionTerminal_Core02");
        terminalObj.transform.SetParent(levelRoot, false);
        terminalObj.transform.position = new Vector3(291.5f, -2.5f, 0f);
        AdvancedExtractionTerminal2D terminal = terminalObj.AddComponent<AdvancedExtractionTerminal2D>();
        terminal.SetRequiredGuardians(new[] { boss.gameObject });
        terminal.SetOverloadLights(reactorLights);

        Transform bossFocus = new GameObject("BossCutsceneFocus").transform;
        bossFocus.SetParent(levelRoot, false);
        bossFocus.position = new Vector3(275f, 4.5f, 0f);

        GameObject bossTrigObj = new GameObject("LevelTrigger_CoreBossEncounter");
        bossTrigObj.transform.SetParent(levelRoot, false);
        bossTrigObj.transform.position = new Vector3(244f, 4.5f, 0f);
        BoxCollider2D col = bossTrigObj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(4.5f, 16f);

        LevelEventTrigger2D bossTrigger = bossTrigObj.AddComponent<LevelEventTrigger2D>();

        var bossWave = new[]
        {
            new LevelEventTrigger2D.EnemyWaveEntry
            {
                waveName = "Centinela del Núcleo CIBER-SEC",
                hiddenEnemies = new[] { boss.gameObject },
                delayBeforeWave = 0f,
                enableDisabledComponents = true,
                waitUntilWaveCleared = false
            }
        };

        var bossCutscene = new CutsceneSequenceConfig
        {
            useLetterbox = true,
            lockPlayerControl = true,
            cameraTarget = bossFocus,
            cameraMoveDuration = 0.85f,
            holdOnTargetDuration = 0.45f,
            returnCameraToPlayer = true,
            cameraReturnDuration = 0.7f,
            showBanner = true,
            sectorCode = "ALERTA OMEGA // CIBER-SEC",
            sectorTitle = "CENTINELA DEL NÚCLEO",
            sectorSubtitle = "UNIDAD DE DEFENSA PESADA — TERMINAL BLOQUEADA",
            bannerHoldDuration = 1.9f,
            playDialogue = true,
            speakerName = "CENTINELA CIBER-SEC // IA-09",
            speakerPortrait = ciberSecSprite,
            dialogueLines = new[]
            {
                "INTRUSA IDENTIFICADA: UNIDAD VESPER TR-07. Acceso a la terminal del reactor denegado.",
                "Activando protocolos de incineración térmica. No saldrás de Las Calderas."
            },
            waitForDialogueToClose = true
        };

        bossTrigger.ConfigureRuntimeTrigger(
            LevelEventTrigger2D.TriggerChainOrder.LightsThenEnemiesThenCutsceneThenGates,
            new[] { reactorLights[0], reactorLights[1] },
            new Color(1f, 0.22f, 0.14f, 1f),
            2.45f,
            pulseAlert: false,
            bossWave,
            gates: null,
            waitWavesBeforeGates: false,
            bossCutscene);

        bossTrigger.AddRuntimeCallbacks(
            () => PlayerStats2D.Instance?.SetObjective("DERROTA AL CENTINELA DEL NÚCLEO CIBER-SEC"),
            null);

        CreateWorldSign("Sign_Zone4", new Vector3(236f, 7.2f, 0f), "⚠ NÚCLEO TÉRMICO CENTRAL\nTERMINAL DE EXTRACCIÓN");
        return reactorLights;
    }

    private void BuildIndustrialBackdropScenery()
    {
        Transform bgRoot = new GameObject("IndustrialBackdrop").transform;
        bgRoot.SetParent(levelRoot, false);

        for (float x = -10f; x <= 295f; x += 22f)
        {
            GameObject pillar = new GameObject("BgGirderPillar");
            pillar.transform.SetParent(bgRoot, false);
            pillar.transform.position = new Vector3(x, 8f, 0f);
            pillar.transform.localScale = new Vector3(3.4f, 36f, 1f);
            SpriteRenderer sr = pillar.AddComponent<SpriteRenderer>();
            sr.sprite = backdropPanelSprite;
            if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
            sr.color = new Color(0.11f, 0.13f, 0.17f, 0.92f);
            sr.sortingOrder = -20;

            GameObject pipe = new GameObject("BgSteamPipe");
            pipe.transform.SetParent(bgRoot, false);
            pipe.transform.position = new Vector3(x + 11f, 13.5f, 0f);
            pipe.transform.localScale = new Vector3(22f, 1.3f, 1f);
            SpriteRenderer pSr = pipe.AddComponent<SpriteRenderer>();
            pSr.sprite = steelBlockSprite;
            if (litSpriteMaterial != null) pSr.sharedMaterial = litSpriteMaterial;
            pSr.color = new Color(0.16f, 0.18f, 0.23f, 0.88f);
            pSr.sortingOrder = -18;

            if (Mathf.RoundToInt(x) % 44 == 0)
            {
                GameObject fan = new GameObject("BgAnimatedPixelFan");
                fan.transform.SetParent(bgRoot, false);
                fan.transform.position = new Vector3(x + 11f, 6.2f, 0f);
                fan.transform.localScale = new Vector3(1.55f, 1.55f, 1f);
                SpriteRenderer fSr = fan.AddComponent<SpriteRenderer>();
                if (litSpriteMaterial != null) fSr.sharedMaterial = litSpriteMaterial;
                fSr.sortingOrder = -19;
                PixelFrameAnimator2D fAnim = fan.AddComponent<PixelFrameAnimator2D>();
                fAnim.Initialize(PixelArtSpriteFactory2D.GetIndustrialFanFrames(), 9f, shouldLoop: true, destroyWhenDone: false, randomizeStart: true);
            }
        }
    }

    private void SpawnAmbientBackgroundEmber()
    {
        Vector3 camPos = mainCam.transform.position;
        Vector3 pos = new Vector3(
            camPos.x + Random.Range(-24f, 24f),
            camPos.y + Random.Range(-14f, -4f),
            0f);

        GameObject ember = new GameObject("AmbientThermalEmber");
        ember.transform.position = pos;
        float size = Random.Range(0.16f, 0.34f);
        ember.transform.localScale = new Vector3(size, size, 1f);

        SpriteRenderer sr = ember.AddComponent<SpriteRenderer>();
        sr.sprite = flatWhiteSprite;
        sr.sortingOrder = -8;
        sr.color = new Color(1f, Random.Range(0.38f, 0.72f), 0.12f, Random.Range(0.35f, 0.75f));

        StartCoroutine(DriftAndDestroyEmberRoutine(sr));
    }

    private static System.Collections.IEnumerator DriftAndDestroyEmberRoutine(SpriteRenderer sr)
    {
        float life = Random.Range(1.8f, 3.1f);
        float t = 0f;
        Vector2 vel = new Vector2(Random.Range(-1.2f, 1.8f), Random.Range(2.2f, 4.5f));
        Color baseCol = sr.color;

        while (t < life && sr != null)
        {
            t += Time.deltaTime;
            sr.transform.position += (Vector3)(vel * Time.deltaTime);
            float a = baseCol.a * (1f - t / life);
            sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, a);
            yield return null;
        }

        if (sr != null) Destroy(sr.gameObject);
    }

    private void SpawnParentedPickup(Vector3 pos, ThermalPickup2D.PickupKind kind, float amount = 30f)
    {
        ThermalPickup2D pickup = ThermalPickup2D.SpawnRuntimePickup(pos, kind, amount);
        if (pickup != null && levelRoot != null)
        {
            pickup.transform.SetParent(levelRoot, true);
        }
    }

    private GameObject CreateSolidDeck(string objName, float minX, float maxX, float topY, float thickness)
    {
        float width = Mathf.Max(1f, maxX - minX);
        float centerX = (minX + maxX) * 0.5f;
        float centerY = topY - thickness * 0.5f;

        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(levelRoot, false);
        obj.layer = groundLayer;
        obj.transform.position = new Vector3(centerX, centerY, 0f);
        obj.transform.localScale = new Vector3(width, thickness, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = steelBlockSprite;
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.color = new Color(0.23f, 0.26f, 0.32f, 1f);
        sr.sortingOrder = -2;

        obj.AddComponent<BoxCollider2D>();
        return obj;
    }

    private GameObject CreateSolidWall(string objName, float minX, float maxX, float bottomY, float topY)
    {
        return CreateSolidDeck(objName, minX, maxX, topY, Mathf.Max(1f, topY - bottomY));
    }

    private void CreateHazardTrim(string objName, float minX, float maxX, float topY, float height)
    {
        CreateDecorBeam(objName, minX, maxX, topY, height, Color.white, -1, hazardStripeSprite);
    }

    private void CreateDecorBeam(string objName, float minX, float maxX, float topY, float thickness, Color color, int sortingOrder, Sprite customSprite = null)
    {
        float width = Mathf.Max(0.5f, maxX - minX);
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = new Vector3((minX + maxX) * 0.5f, topY - thickness * 0.5f, 0f);
        obj.transform.localScale = new Vector3(width, thickness, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = customSprite != null ? customSprite : steelBlockSprite;
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
    }

    private GameObject CreateBlastGate(string gateName, Vector3 centerPos, Vector2 size, out Light2D indicatorLight)
    {
        GameObject gate = new GameObject(gateName);
        gate.transform.SetParent(levelRoot, false);
        gate.layer = groundLayer;
        gate.transform.position = centerPos;

        GameObject plate = new GameObject("GateArmorPlate");
        plate.transform.SetParent(gate.transform, false);
        plate.layer = groundLayer;
        plate.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = plate.AddComponent<SpriteRenderer>();
        sr.sprite = hazardStripeSprite;
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.color = new Color(0.85f, 0.85f, 0.90f, 1f);
        sr.sortingOrder = 1;

        BoxCollider2D col = gate.AddComponent<BoxCollider2D>();
        col.size = size;

        GameObject lightObj = new GameObject("GateStatusLight2D");
        lightObj.transform.SetParent(gate.transform, false);
        lightObj.transform.localPosition = new Vector3(-1.2f, 2.5f, 0f);
        indicatorLight = lightObj.AddComponent<Light2D>();
        indicatorLight.lightType = Light2D.LightType.Point;
        indicatorLight.pointLightOuterRadius = 8f;
        indicatorLight.intensity = 1.9f;
        indicatorLight.color = new Color(1f, 0.16f, 0.12f, 1f);

        return gate;
    }

    private MovingPlatform2D CreateMovingPlatform(string platName, Vector3 startPos, Vector2 size, Vector3 moveOffset, float speed)
    {
        GameObject obj = new GameObject(platName);
        obj.transform.SetParent(levelRoot, false);
        obj.layer = groundLayer;
        obj.transform.position = startPos;

        GameObject visual = new GameObject("PlatformDeck");
        visual.transform.SetParent(obj.transform, false);
        visual.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = hazardStripeSprite;
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.sortingOrder = 0;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = size;

        MovingPlatform2D mover = obj.AddComponent<MovingPlatform2D>();
        mover.ConfigureRoute(moveOffset, speed, 0.6f);
        return mover;
    }

    private ThermalHazard2D CreateSteamJet(string jetName, Vector3 pos, Vector2 dir, float length, float idle, float warn, float blast, float offset)
    {
        GameObject obj = new GameObject(jetName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = pos;
        obj.AddComponent<BoxCollider2D>();

        ThermalHazard2D hazard = obj.AddComponent<ThermalHazard2D>();
        hazard.ConfigureSteamJet(idle, warn, blast, offset, dir, length, 18f);
        return hazard;
    }

    private void CreateVolatileBarrel(string barrelName, Vector3 floorPos)
    {
        GameObject obj = new GameObject(barrelName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = floorPos;
        obj.AddComponent<BoxCollider2D>();
        obj.AddComponent<ThermalBarrel2D>();
    }

    private void CreateConduitValveSwitch(string switchName, Vector3 worldPos, ThermalHazard2D[] linkedHazards)
    {
        GameObject obj = new GameObject(switchName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = worldPos;
        obj.AddComponent<CircleCollider2D>();
        ThermalConduitSwitch2D sw = obj.AddComponent<ThermalConduitSwitch2D>();
        sw.ConfigureLinkedHazards(linkedHazards, 7.5f);
    }

    private void CreateLoreDatapad(string padName, Vector3 floorPos, string title, string[] lines)
    {
        GameObject obj = new GameObject(padName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = floorPos;
        LoreDatapad2D pad = obj.AddComponent<LoreDatapad2D>();
        pad.ConfigureLog(title, lines, kaelPortraitSprite);
    }

    private void CreateUpgradeForge(string forgeName, Vector3 floorPos)
    {
        GameObject obj = new GameObject(forgeName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = floorPos;
        obj.AddComponent<ThermalUpgradeForge2D>();
    }

    private void CreateGrappleAnchor(string anchorName, Vector3 worldPos)
    {
        GameObject obj = new GameObject(anchorName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = worldPos;
        obj.AddComponent<ThermalGrapplePoint2D>();
    }

    private void CreateHackableTurret(string turretName, Vector3 worldPos)
    {
        GameObject obj = new GameObject(turretName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = worldPos;
        obj.AddComponent<CircleCollider2D>();
        obj.AddComponent<HackableLaserTurret2D>();
    }

    private void CreateSupplyCrateCluster(Vector3 basePos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject crate = new GameObject($"PixelSupplyCrate_{i + 1}");
            crate.transform.SetParent(levelRoot, false);
            crate.transform.position = basePos + new Vector3(i * 3.1f, 0f, 0f);
            SpriteRenderer sr = crate.AddComponent<SpriteRenderer>();
            if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
            crate.AddComponent<BoxCollider2D>();
            crate.AddComponent<BreakableSupplyCrate2D>();
        }
    }

    private void CreateMoltenSlagHazard(string slagName, float minX, float maxX, float centerY, float height, float dmg)
    {
        float width = Mathf.Max(2f, maxX - minX);
        GameObject obj = new GameObject(slagName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = new Vector3((minX + maxX) * 0.5f, centerY, 0f);

        GameObject glowSurface = new GameObject("MoltenSurface");
        glowSurface.transform.SetParent(obj.transform, false);
        glowSurface.transform.localScale = new Vector3(width, height, 1f);
        SpriteRenderer sr = glowSurface.AddComponent<SpriteRenderer>();
        sr.sprite = flatWhiteSprite;
        sr.color = new Color(1f, 0.34f, 0.05f, 0.95f);
        sr.sortingOrder = 4;

        obj.AddComponent<BoxCollider2D>();
        ThermalHazard2D hazard = obj.AddComponent<ThermalHazard2D>();
        hazard.ConfigureMoltenSlag(new Vector2(width, height), dmg);
    }

    private void CreateCheckpoint(string cpName, Vector3 floorPos, string bannerTitle, string nextObjective)
    {
        GameObject obj = new GameObject(cpName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = floorPos;
        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(4.5f, 9f);
        col.offset = new Vector2(0f, 4.5f);

        ThermalCheckpoint2D cp = obj.AddComponent<ThermalCheckpoint2D>();
        cp.ConfigureCheckpoint(bannerTitle, nextObjective);
    }

    private ThermalEnemyUnit2D SpawnTrooper(string enemyName, Vector3 pos, float hp, float leftDist, float rightDist)
    {
        GameObject obj = new GameObject(enemyName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = pos;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        if (ciberSecSprite != null) sr.sprite = ciberSecSprite;
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.sortingOrder = 3;

        Rigidbody2D rb = obj.AddComponent<Rigidbody2D>();
        rb.gravityScale = 3.5f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        CapsuleCollider2D col = obj.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(4.2f, 9.6f);

        ThermalEnemyUnit2D ai = obj.AddComponent<ThermalEnemyUnit2D>();
        ai.ConfigureRuntimeStats(ThermalEnemyUnit2D.EnemyArchetype.CiberSecTrooper, "PATRULLA CIBER-SEC", hp, leftDist, rightDist, ciberSecSprite);
        return ai;
    }

    private ThermalEnemyUnit2D SpawnDrone(string droneName, Vector3 pos, float hp, float leftDist, float rightDist)
    {
        GameObject obj = new GameObject(droneName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = pos;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        Sprite[] droneFrames = PixelArtSpriteFactory2D.GetAnimatedDroneFrames();
        if (droneFrames != null && droneFrames.Length > 0) sr.sprite = droneFrames[0];
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.sortingOrder = 4;

        Rigidbody2D rb = obj.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        CircleCollider2D col = obj.AddComponent<CircleCollider2D>();
        col.radius = 1.85f;

        ThermalEnemyUnit2D ai = obj.AddComponent<ThermalEnemyUnit2D>();
        ai.ConfigureRuntimeStats(ThermalEnemyUnit2D.EnemyArchetype.AerialDrone, "DRON INTERCEPTOR", hp, leftDist, rightDist);
        return ai;
    }

    private ThermalEnemyUnit2D SpawnCoreSentinelBoss(string bossName, Vector3 pos)
    {
        GameObject obj = new GameObject(bossName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = pos;
        obj.transform.localScale = new Vector3(1.28f, 1.28f, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        if (ciberSecSprite != null) sr.sprite = ciberSecSprite;
        if (litSpriteMaterial != null) sr.sharedMaterial = litSpriteMaterial;
        sr.color = new Color(1f, 0.82f, 0.78f, 1f);
        sr.sortingOrder = 5;

        Rigidbody2D rb = obj.AddComponent<Rigidbody2D>();
        rb.gravityScale = 3.5f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        CapsuleCollider2D col = obj.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(4.4f, 9.6f);

        ThermalEnemyUnit2D ai = obj.AddComponent<ThermalEnemyUnit2D>();
        ai.ConfigureRuntimeStats(ThermalEnemyUnit2D.EnemyArchetype.CoreSentinelBoss, "CENTINELA DEL NÚCLEO CIBER-SEC", 340f, 14f, 14f, ciberSecSprite);
        return ai;
    }

    private Light2D CreateOverheadSpotLight(string lightName, Vector3 pos, Color color, float intensity, float outerRadius, float outerAngle)
    {
        GameObject lamp = new GameObject(lightName);
        lamp.transform.SetParent(levelRoot, false);
        lamp.transform.position = pos;
        lamp.transform.rotation = Quaternion.Euler(0f, 0f, 180f);

        Light2D light2D = lamp.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Point;
        light2D.pointLightInnerAngle = outerAngle * 0.45f;
        light2D.pointLightOuterAngle = outerAngle;
        light2D.pointLightInnerRadius = 2f;
        light2D.pointLightOuterRadius = outerRadius;
        light2D.color = color;
        light2D.intensity = intensity;
        return light2D;
    }

    private Light2D CreatePointGlow(string lightName, Vector3 pos, Color color, float intensity, float radius)
    {
        GameObject obj = new GameObject(lightName);
        obj.transform.SetParent(levelRoot, false);
        obj.transform.position = pos;

        Light2D light2D = obj.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Point;
        light2D.pointLightInnerRadius = radius * 0.2f;
        light2D.pointLightOuterRadius = radius;
        light2D.color = color;
        light2D.intensity = intensity;
        return light2D;
    }

    private void CreateWorldSign(string signName, Vector3 pos, string label)
    {
        GameObject sign = new GameObject(signName);
        sign.transform.SetParent(levelRoot, false);
        sign.transform.position = pos;

        TextMesh tm = sign.AddComponent<TextMesh>();
        tm.text = label;
        tm.fontSize = 36;
        tm.characterSize = 0.13f;
        tm.fontStyle = FontStyle.Bold;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.56f, 0.16f, 0.85f);

        MeshRenderer mr = sign.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = -5;
    }

    private void LoadCharacterSpritesFromSceneIfNeeded()
    {
        if (ciberSecSprite == null)
        {
            EnemyPatrol2D existingEnemy = FindFirstObjectByType<EnemyPatrol2D>();
            if (existingEnemy != null)
            {
                SpriteRenderer sr = existingEnemy.GetComponent<SpriteRenderer>();
                if (sr != null) ciberSecSprite = sr.sprite;
            }
        }

        if (kaelPortraitSprite == null)
        {
            NPCInteractable2D npc = FindFirstObjectByType<NPCInteractable2D>();
            if (npc != null)
            {
                SpriteRenderer npcSr = npc.GetComponent<SpriteRenderer>();
                if (npcSr != null) kaelPortraitSprite = npcSr.sprite;
            }
        }

        if (vesperPortraitSprite == null)
        {
            PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
            if (pm != null)
            {
                SpriteRenderer sr = pm.GetComponent<SpriteRenderer>();
                if (sr != null) vesperPortraitSprite = sr.sprite;
            }
        }
    }

    private void CaptureLitMaterialFromScene()
    {
        PlayerMovement2D player = FindFirstObjectByType<PlayerMovement2D>();
        if (player != null)
        {
            SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sharedMaterial != null)
            {
                litSpriteMaterial = sr.sharedMaterial;
                return;
            }
        }

        SpriteRenderer anyRenderer = FindFirstObjectByType<SpriteRenderer>();
        if (anyRenderer != null)
        {
            litSpriteMaterial = anyRenderer.sharedMaterial;
        }
    }

    private void GenerateProceduralIndustrialSprites()
    {
        Texture2D flat = new Texture2D(4, 4);
        Color[] white = new Color[16];
        for (int i = 0; i < 16; i++) white[i] = Color.white;
        flat.SetPixels(white);
        flat.Apply();
        flatWhiteSprite = Sprite.Create(flat, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        const int s = 32;
        Texture2D steelTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        steelTex.filterMode = FilterMode.Point;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool topHighlight = y >= s - 3;
                bool bottomShadow = y <= 2;
                bool rivet = (y == s - 6 || y == 5) && (x % 8 == 4);
                float shade = topHighlight ? 1.0f : (bottomShadow ? 0.52f : (rivet ? 0.92f : 0.76f));
                if (y == s / 2) shade *= 0.85f;
                steelTex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
            }
        }
        steelTex.Apply();
        steelBlockSprite = Sprite.Create(steelTex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);

        Texture2D stripeTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        stripeTex.filterMode = FilterMode.Point;
        Color warnOrange = new Color(0.95f, 0.48f, 0.10f, 1f);
        Color warnDark = new Color(0.14f, 0.16f, 0.20f, 1f);
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool border = y <= 2 || y >= s - 3;
                bool stripe = ((x + y) / 6) % 2 == 0;
                stripeTex.SetPixel(x, y, border ? new Color(0.35f, 0.38f, 0.44f, 1f) : (stripe ? warnOrange : warnDark));
            }
        }
        stripeTex.Apply();
        hazardStripeSprite = Sprite.Create(stripeTex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);

        Texture2D bgTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        bgTex.filterMode = FilterMode.Point;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool frame = x <= 2 || x >= s - 3 || (y % 8 == 0);
                float v = frame ? 0.95f : 0.62f;
                bgTex.SetPixel(x, y, new Color(v, v, v, 1f));
            }
        }
        bgTex.Apply();
        backdropPanelSprite = Sprite.Create(bgTex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
    }
}
