#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class ThermalRustEditorTools
{
    private const string SceneSystemsObjectName = "ThermalRust_SceneSystems";
    private const string ManualDemoObjectName = "Sector02_LasCalderas_DemoDirector";
    private const string Sector03ScenePath = "Assets/Scenes/03_Virtropolis_SectorAbierto.unity";
    private const string Sector03TileFolder = "Assets/Sprites/Environment/Sector03_Tiles";

    // =========================================================================
    // 1. MEJORAR ESCENA ACTUAL SIN GENERAR PLATAFORMAS NI ENEMIGOS
    // =========================================================================
    [MenuItem("ThermalRust/1. Mejorar Escena Actual (Cinemáticas, Pixel-Art, Audio, HUD y Habilidades)", false, 10)]
    public static void EnhanceCurrentSceneNonDestructive()
    {
        GameObject systemsRoot = GameObject.Find(SceneSystemsObjectName);
        if (systemsRoot == null)
        {
            systemsRoot = new GameObject(SceneSystemsObjectName);
            Undo.RegisterCreatedObjectUndo(systemsRoot, "Agregar Sistemas ThermalRust a Escena");
        }

        EnsureComponent<CutsceneDirector2D>(systemsRoot);
        EnsureComponent<PixelRetroCamera2D>(systemsRoot);
        EnsureComponent<ThermalPostProcess2D>(systemsRoot);
        EnsureComponent<ThermalAudioSFX2D>(systemsRoot);
        EnsureComponent<ScreenFeedback2D>(systemsRoot);
        EnsureComponent<ThermalHUD2D>(systemsRoot);
        EnsureComponent<TacticalPauseMenu2D>(systemsRoot);
        EnsureComponent<TacticalToastManager2D>(systemsRoot);
        EnsureComponent<TacticalPhotoMode2D>(systemsRoot);

        if (Object.FindFirstObjectByType<CompanionDroneChispa2D>() == null)
        {
            GameObject chispaObj = new GameObject("CompanionDrone_CHISPA02");
            Undo.RegisterCreatedObjectUndo(chispaObj, "Crear Dron CHISPA-02");
            chispaObj.transform.SetParent(systemsRoot.transform, false);
            Undo.AddComponent<CompanionDroneChispa2D>(chispaObj);
        }

        PlayerMovement2D player = Object.FindFirstObjectByType<PlayerMovement2D>();
        if (player != null)
        {
            EnsureComponent<PlayerStats2D>(player.gameObject);
            EnsureComponent<ThermalIgnitionSkill2D>(player.gameObject);
            EnsureComponent<PlayerAcrobatics2D>(player.gameObject);
            EnsureComponent<ThermalCombatEnhancer2D>(player.gameObject);
        }

        Selection.activeGameObject = systemsRoot;
        Debug.Log("[ThermalRust] Sistemas de cinemáticas, filtro Pixel-Art [F2], audio, HUD, dron CHISPA-02 y mejoras de Vesper listos en tu escena sin alterar tus plataformas ni enemigos.");
    }

    // =========================================================================
    // 1B. CONSTRUIR ESCENA COMPLETA DE MUNDO ABIERTO + CORTOMETRAJE (SECTOR 03)
    // =========================================================================
    [MenuItem("ThermalRust/2. Construir Escena Mundo Abierto + Cortometraje (03_Virtropolis_SectorAbierto)", false, 11)]
    public static void BuildSector03OpenWorldAndCutsceneScene()
    {
        if (!Application.isPlaying && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        EnsureDirectoryExists("Assets/Scenes");
        EnsureDirectoryExists(Sector03TileFolder);

        Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        int groundLayer = ResolveLayerOrFallback("Ground", 6);
        int enemyLayer = ResolveLayerOrFallback("Enemy", 7);

        Material litSpriteMat = LoadLitSpriteMaterial();
        Sprite steelDeckSprite = EnsurePixelTileAsset(Sector03TileFolder + "/Sector03_SteelDeck.png", TileVisualKind.SteelDeck);
        Sprite hazardStripeSprite = EnsurePixelTileAsset(Sector03TileFolder + "/Sector03_HazardStripe.png", TileVisualKind.HazardStripe);
        Sprite backdropPanelSprite = EnsurePixelTileAsset(Sector03TileFolder + "/Sector03_BackdropPanel.png", TileVisualKind.BackdropPanel);

        Sprite vesperIdleSprite = LoadSpriteByGuidOrPath("f543166f2d1b88147b4a9f71164190dc", "Assets/Sprites/Characters/Sprite_Vesper_Idle.png");
        Sprite vesperWalkSprite = LoadSpriteByGuidOrPath("77837488fde3cb34eb366c45c1ad2e9d", "Assets/Sprites/Characters/Sprite_Vesper_Walk.png.png");
        Sprite vesperRunASprite = LoadSpriteByGuidOrPath("b70374fdf66627542aca2b13effea7d7", "Assets/Sprites/Characters/Sprite_Vesper.png.png");
        Sprite vesperRunBSprite = LoadSpriteByGuidOrPath("6c33af5e59eb1114c8135542c0919929", "Assets/Sprites/Characters/Sprite_Vesper_Run2.png.png");
        Sprite vesperMeleeSprite = LoadSpriteByGuidOrPath("783599efe8a745243a497e388d8a0033", "Assets/Sprites/Characters/Sprite_Vesper_Melee.png.png");
        Sprite kaelPortraitSprite = LoadSpriteByGuidOrPath("03c3a2fbdf0145f4084646e1edba4587", "Assets/Sprites/Characters/Sprite_kael_idle.png");

        // 1. Iluminación Global 2D
        GameObject globalLightObj = new GameObject("Global Light 2D");
        Light2D globalLight = globalLightObj.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.color = new Color(0.58f, 0.70f, 0.88f, 1f);
        globalLight.intensity = 0.38f;

        // 2. Contenedores Principales
        GameObject levelRoot = new GameObject("Level_Geometry");
        GameObject lightsRoot = new GameObject("Environment_Lights");
        GameObject worldPropsRoot = new GameObject("Sector03_Interactables");
        GameObject enemiesRoot = new GameObject("Optional_Enemies");
        GameObject landmarksRoot = new GameObject("Cortometraje_PuntosClave");

        // 3. Geometría Amplia de Mundo Abierto (Sin muros en el spawn inicial x = 0)
        // Ala Oeste: Subestación y Antenas (-76 a -16)
        CreateSectorDeck(levelRoot.transform, "WestSubstation_MainFloor", -76f, -15f, 0f, 3.0f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "WestSubstation_MidTerrace", -62f, -34f, 8.2f, 1.5f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "WestAntenna_HighDeck", -72f, -46f, 16.5f, 1.4f, groundLayer, hazardStripeSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "WestBridge_UpperConnector", -30f, -8f, 8.5f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorWall(levelRoot.transform, "WorldBoundary_WestEdge", -80f, -76f, -10f, 28f, groundLayer, steelDeckSprite, litSpriteMat);

        // Centro de Llegada Abierto (-16 a 56, totalmente conectado hacia Oeste, Este y Arriba)
        CreateSectorDeck(levelRoot.transform, "SpawnHub_MainWalkway", -16f, 56f, 0f, 3.0f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "HubOverpass_SkywayWest", 4f, 30f, 8.6f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "HubOverpass_HighCatwalk", 16f, 46f, 16.8f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "ForgeAlcove_Step", 34f, 54f, 8.2f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);

        // Plaza Central del Cortometraje (54 a 132)
        CreateSectorDeck(levelRoot.transform, "PlazaCentral_Floor", 54f, 134f, 0f, 3.2f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "PlazaBalcony_West", 58f, 76f, 8.4f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "PlazaBalcony_East", 98f, 118f, 8.4f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "PlazaObservation_ArchDeck", 74f, 102f, 16.6f, 1.4f, groundLayer, hazardStripeSprite, litSpriteMat);

        // Muro superior sobre la compuerta de extracción (desbloqueable al terminar el cortometraje)
        CreateSectorWall(levelRoot.transform, "ExtractionCorridor_UpperSeal", 125f, 132f, 13.5f, 38f, groundLayer, steelDeckSprite, litSpriteMat);
        GameObject extractionGate = CreateSectorBlastGate(levelRoot.transform, "Compuerta_RutaExtraccion", new Vector3(128.5f, 6.8f, 0f), new Vector2(3.6f, 13.6f), groundLayer, hazardStripeSprite, litSpriteMat, out Light2D gateIndicatorLight);

        // Corredor y Ala Este hacia Terminal de Extracción (132 a 214)
        CreateSectorDeck(levelRoot.transform, "EastBoulevard_Floor", 132f, 214f, 0f, 3.2f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "EastSecurity_MidGantry", 140f, 166f, 8.5f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "EastRooftop_Overlook", 156f, 184f, 16.2f, 1.4f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorDeck(levelRoot.transform, "ExtractionPad_Deck", 184f, 214f, 0f, 3.2f, groundLayer, hazardStripeSprite, litSpriteMat);
        CreateSectorWall(levelRoot.transform, "WorldBoundary_EastEdge", 214f, 218f, -10f, 28f, groundLayer, steelDeckSprite, litSpriteMat);

        // Decoración industrial de fondo en todo el distrito
        BuildSectorBackdrop(levelRoot.transform, backdropPanelSprite, steelDeckSprite, litSpriteMat, -72f, 210f);

        // 4. Luces Spot Light 2D ambientales y dramáticas
        CreateSectorSpotLight(lightsRoot.transform, "SpotLight_WestSubstation", new Vector3(-50f, 19f, 0f), new Color(0.28f, 0.88f, 1f, 1f), 1.8f, 25f, 80f);
        CreateSectorSpotLight(lightsRoot.transform, "SpotLight_SpawnHub", new Vector3(-2f, 18f, 0f), new Color(1f, 0.68f, 0.36f, 1f), 2.1f, 24f, 78f);
        CreateSectorSpotLight(lightsRoot.transform, "SpotLight_ForgeZone", new Vector3(38f, 18f, 0f), new Color(1f, 0.52f, 0.16f, 1f), 2.0f, 24f, 76f);

        Light2D plazaSpotWest = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave1_Torre", new Vector3(40f, 20f, 0f), new Color(0.45f, 0.72f, 0.95f, 1f), 1.35f, 26f, 82f);
        Light2D plazaSpotCenterA = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave2_NucleoA", new Vector3(76f, 21f, 0f), new Color(0.55f, 0.75f, 1f, 1f), 1.45f, 26f, 84f);
        Light2D plazaSpotCenterB = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave2_NucleoB", new Vector3(96f, 21f, 0f), new Color(0.55f, 0.75f, 1f, 1f), 1.45f, 26f, 84f);
        Light2D plazaSpotEastGate = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave3_RutaExtraccion", new Vector3(138f, 20f, 0f), new Color(1f, 0.25f, 0.20f, 1f), 1.4f, 25f, 80f);

        Light2D extractionSpotA = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_ExtractionA", new Vector3(172f, 20f, 0f), new Color(0.26f, 0.92f, 1f, 1f), 1.9f, 26f, 82f);
        Light2D extractionSpotB = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_ExtractionB", new Vector3(195f, 19f, 0f), new Color(0.24f, 1f, 0.78f, 1f), 2.2f, 26f, 84f);

        // 5. Jugador (Vesper) completo en spawn abierto
        GameObject playerObj = CreateOpenWorldPlayer(
            new Vector3(-2f, 5.2f, 0f),
            groundLayer,
            enemyLayer,
            litSpriteMat,
            vesperIdleSprite,
            vesperWalkSprite,
            vesperRunASprite,
            vesperRunBSprite,
            vesperMeleeSprite);

        PlayerMovement2D playerMove = playerObj.GetComponent<PlayerMovement2D>();
        PlayerCombat2D playerCombat = playerObj.GetComponent<PlayerCombat2D>();
        PlayerStats2D playerStats = playerObj.GetComponent<PlayerStats2D>();
        SpriteRenderer playerSr = playerObj.GetComponent<SpriteRenderer>();

        // 6. Main Camera con CameraFollow2D, AudioSource (OST) y URP PostProcessing
        Camera mainCam = ConfigureMainCameraForSector03(playerObj.transform, playerSr);
        CameraFollow2D camFollow = mainCam.GetComponent<CameraFollow2D>();

        // 7. UI_Manager (DialogueManagerZZZ)
        GameObject uiManagerObj = new GameObject("UI_Manager");
        DialogueManagerZZZ dialogueManager = uiManagerObj.AddComponent<DialogueManagerZZZ>();

        // 8. Sistemas completos de ThermalRust + CHISPA-02 + VirtropolisLivingWorld2D
        GameObject systemsRoot = new GameObject(SceneSystemsObjectName);
        CutsceneDirector2D director = systemsRoot.AddComponent<CutsceneDirector2D>();
        systemsRoot.AddComponent<PixelRetroCamera2D>();
        systemsRoot.AddComponent<ThermalPostProcess2D>();
        systemsRoot.AddComponent<ThermalAudioSFX2D>();
        systemsRoot.AddComponent<ScreenFeedback2D>();
        ThermalHUD2D hud = systemsRoot.AddComponent<ThermalHUD2D>();
        TacticalPauseMenu2D pauseMenu = systemsRoot.AddComponent<TacticalPauseMenu2D>();
        systemsRoot.AddComponent<TacticalToastManager2D>();
        systemsRoot.AddComponent<TacticalPhotoMode2D>();

        GameObject chispaObj = new GameObject("CompanionDrone_CHISPA02");
        chispaObj.transform.SetParent(systemsRoot.transform, false);
        chispaObj.AddComponent<CompanionDroneChispa2D>();

        GameObject livingWorldObj = new GameObject("VirtropolisLivingWorld_Manager");
        livingWorldObj.transform.SetParent(systemsRoot.transform, false);
        livingWorldObj.AddComponent<VirtropolisLivingWorld2D>();

        ConfigureHudForSector03(hud, -76f, 200f);
        ConfigurePauseMenuForSector03(pauseMenu);

        // 9. Puntos de Gancho Magnético (ThermalGrapplePoint2D)
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_WestAntenna", new Vector3(-58f, 13.5f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_HubHighCatwalk", new Vector3(12f, 14.0f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_PlazaArch", new Vector3(88f, 13.8f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_EastOverlook", new Vector3(168f, 14.2f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_WestSkywayLink", new Vector3(-18f, 14.5f, 0f));

        // 10. Plataformas Móviles (MovingPlatform2D)
        CreateSectorMovingPlatform(worldPropsRoot.transform, "MovingPlatform_WestLift", new Vector3(-39f, 2.2f, 0f), new Vector2(8.5f, 1.4f), new Vector3(0f, 10.2f, 0f), 5.0f, groundLayer, hazardStripeSprite, litSpriteMat);
        CreateSectorMovingPlatform(worldPropsRoot.transform, "MovingPlatform_SkywayShuttle", new Vector3(48f, 16.5f, 0f), new Vector2(9.0f, 1.4f), new Vector3(22f, 0f, 0f), 6.2f, groundLayer, hazardStripeSprite, litSpriteMat);
        CreateSectorMovingPlatform(worldPropsRoot.transform, "MovingPlatform_EastCargoLift", new Vector3(135f, 2.5f, 0f), new Vector2(8.0f, 1.4f), new Vector3(0f, 9.8f, 0f), 5.2f, groundLayer, hazardStripeSprite, litSpriteMat);

        // 11. Terminales de Contrato Opcionales (ThermalContractTerminal2D)
        CreateSectorInteractable<ThermalContractTerminal2D>(worldPropsRoot.transform, "ContractTerminal_WestSubstation", new Vector3(-42f, 8.2f, 0f));
        CreateSectorInteractable<ThermalContractTerminal2D>(worldPropsRoot.transform, "ContractTerminal_PlazaEast", new Vector3(111f, 8.4f, 0f));

        // 12. Datapads de Historia (LoreDatapad2D)
        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_LlegadaSector03",
            new Vector3(-11f, 0f, 0f),
            "ARCHIVO TR-03 // ACCESO ABIERTO",
            new[]
            {
                "BITÁCORA DE VIRTROPOLIS: Este distrito conecta las subestaciones periféricas con la Plaza del Núcleo Central.",
                "Controles tácticos: [F] Gancho magnético, [F2] Filtro Pixel/CRT, [F3] Modo Foto, [Q] Onda de Fusión."
            },
            kaelPortraitSprite);

        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_SubestacionOeste",
            new Vector3(-66f, 0f, 0f),
            "INFORME CIBER-SEC // DRENAJE TÉRMICO",
            new[]
            {
                "REGISTRO DE RED: Todo el vapor excedente fue desviado de los barrios exteriores hacia la Plaza Central.",
                "Hay núcleos de datos de respaldo repartidos en las pasarelas elevadas de la ciudad."
            },
            kaelPortraitSprite);

        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_MiradorAlto",
            new Vector3(28f, 16.8f, 0f),
            "NOTA DE KAEL // RUTAS ELEVADAS",
            new[]
            {
                "Las grúas magnéticas siguen operando. Desde estas vigas puedes evitar los grupos de guardia de la avenida inferior.",
                "Cuando entres en la Plaza Central te enviaré las lecturas en tiempo real."
            },
            kaelPortraitSprite);

        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_TerminalEste",
            new Vector3(182f, 0f, 0f),
            "REGISTRO DE EXTRACCIÓN // VIRTROPOLIS",
            new[]
            {
                "Compuerta de evacuación liberada. La terminal principal está lista para extraer los datos recopilados."
            },
            kaelPortraitSprite);

        // 13. Forja Térmica (ThermalUpgradeForge2D)
        CreateSectorInteractable<ThermalUpgradeForge2D>(worldPropsRoot.transform, "ThermalUpgradeForge_DistritoCentral", new Vector3(38f, 0f, 0f));

        // 14. Checkpoints y Núcleos de Datos opcionales
        CreateSectorCheckpoint(worldPropsRoot.transform, "Checkpoint_WestSubstation", new Vector3(-24f, 0f, 0f), "BALIZA OESTE // SUBESTACIÓN", "EXPLORA EL SECTOR O DIRÍGETE A LA PLAZA CENTRAL");
        CreateSectorCheckpoint(worldPropsRoot.transform, "Checkpoint_PlazaCentral", new Vector3(120f, 0f, 0f), "BALIZA CENTRAL // PLAZA", "AVANZA POR EL CORREDOR ESTE HACIA EXTRACCIÓN");
        CreateSectorPickup(worldPropsRoot.transform, "DataCore_WestAntenna", new Vector3(-62f, 18.6f, 0f), ThermalPickup2D.PickupKind.DataCore, 1f);
        CreateSectorPickup(worldPropsRoot.transform, "DataCore_HubSkywalk", new Vector3(38f, 18.8f, 0f), ThermalPickup2D.PickupKind.DataCore, 1f);
        CreateSectorPickup(worldPropsRoot.transform, "DataCore_EastRooftop", new Vector3(174f, 18.4f, 0f), ThermalPickup2D.PickupKind.DataCore, 1f);
        CreateSectorPickup(worldPropsRoot.transform, "Coolant_WestBridge", new Vector3(-20f, 10.6f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 35f);
        CreateSectorPickup(worldPropsRoot.transform, "Coolant_EastBoulevard", new Vector3(156f, 2.2f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 40f);
        CreateSectorWorldSign(worldPropsRoot.transform, "Sign_PlazaOeste", new Vector3(52f, 6.2f, 0f), "◄ ALA OESTE / FORJA   |   PLAZA CENTRAL ▸");
        CreateSectorWorldSign(worldPropsRoot.transform, "Sign_ExtraccionEste", new Vector3(186f, 7.8f, 0f), "TERMINAL DE EXTRACCIÓN\nSECTOR 03 [E]");

        // 15. NPC_Kael.prefab activo e interactuable con [E]
        InstantiateSectorKael(
            worldPropsRoot.transform,
            new Vector3(14f, 5.15f, 0f),
            kaelPortraitSprite,
            "Kael - Enlace de Virtropolis",
            new[]
            {
                "El Sector 03 está completamente interconectado, Vesper. Puedes moverte libremente hacia la subestación oeste o hacia la plaza.",
                "Si necesitas mejorar tu hoja o energía antes de explorar, usa la Forja Térmica más adelante o revisa los contratos opcionales.",
                "Cuando llegues a la Plaza Central activaremos el escáner del sector para localizar la ruta de extracción."
            });

        // 16. Grupos opcionales de guardias (Enemy_Cibersec.prefab)
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupWest_A", new Vector3(-56f, 5.15f, 0f), 4.5f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupWest_High", new Vector3(-58f, 21.65f, 0f), 5.0f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupSkyway_A", new Vector3(32f, 21.95f, 0f), 5.5f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupEast_A", new Vector3(148f, 5.15f, 0f), 5.0f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupEast_B", new Vector3(168f, 5.15f, 0f), 5.5f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupEast_Roof", new Vector3(170f, 21.35f, 0f), 5.0f, false);

        // 17. Terminal de Extracción (AdvancedExtractionTerminal2D) en la zona este tras la compuerta
        GameObject extractionObj = new GameObject("AdvancedExtractionTerminal_Sector03");
        extractionObj.transform.SetParent(worldPropsRoot.transform, false);
        extractionObj.transform.position = new Vector3(198f, 0f, 0f);
        AdvancedExtractionTerminal2D extractionTerminal = extractionObj.AddComponent<AdvancedExtractionTerminal2D>();
        extractionTerminal.SetRequiredGuardians(System.Array.Empty<GameObject>());
        extractionTerminal.SetOverloadLights(new[] { plazaSpotEastGate, extractionSpotA, extractionSpotB });
        ConfigureExtractionTerminalForSector03(extractionTerminal, director);

        // 18. Cortometraje integrado en la Plaza Central (Cadena de LevelEventTrigger2D)
        Transform keyPoint1 = CreateMarker(landmarksRoot.transform, "PuntoClave_01_TorreEnergia", new Vector3(40f, 9.5f, 0f));
        Transform keyPoint2 = CreateMarker(landmarksRoot.transform, "PuntoClave_02_NucleoPlaza", new Vector3(86f, 7.8f, 0f));
        Transform keyPoint3 = CreateMarker(landmarksRoot.transform, "PuntoClave_03_RutaExtraccion", new Vector3(156f, 6.5f, 0f));

        BuildPlazaCutsceneChain(
            landmarksRoot.transform,
            director,
            playerStats,
            keyPoint1,
            keyPoint2,
            keyPoint3,
            plazaSpotWest,
            plazaSpotCenterA,
            plazaSpotCenterB,
            plazaSpotEastGate,
            extractionSpotA,
            extractionSpotB,
            extractionGate,
            gateIndicatorLight,
            vesperIdleSprite,
            kaelPortraitSprite);

        // Conectar referencias principales de CutsceneDirector2D
        ConfigureCutsceneDirectorForSector03(
            director,
            playerMove,
            playerCombat,
            camFollow,
            mainCam,
            dialogueManager,
            new[] { plazaSpotWest, plazaSpotCenterA, plazaSpotCenterB },
            new[] { plazaSpotEastGate, extractionSpotA, extractionSpotB },
            extractionObj.transform);

        // Guardar escena y asegurar que esté registrada en Build Settings
        bool saved = EditorSceneManager.SaveScene(newScene, Sector03ScenePath);
        EnsureSceneInBuildSettings(Sector03ScenePath);
        AssetDatabase.SaveAssets();

        Selection.activeGameObject = systemsRoot;
        Debug.Log(saved
            ? $"[ThermalRust] Escena '{Sector03ScenePath}' generada y guardada con mundo abierto, Kael, CHISPA-02, guardias opcionales y cortometraje en cadena de la Plaza Central."
            : $"[ThermalRust] Advertencia: no se pudo guardar la escena en '{Sector03ScenePath}'.");
    }

    // =========================================================================
    // 2. CREAR OBJETOS TÁCTICOS INDIVIDUALES EN LA ESCENA
    // =========================================================================
    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Zona de Evento en Cadena (LevelEventTrigger2D)", false, 40)]
    public static void SpawnLevelEventTrigger()
    {
        GameObject obj = CreateAtSceneViewPivot("LevelEventTrigger_Zone");
        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(4.5f, 8f);
        obj.AddComponent<LevelEventTrigger2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Director de Cinemáticas (CutsceneDirector2D)", false, 41)]
    public static void SpawnCutsceneDirectorOnly()
    {
        CutsceneDirector2D existing = Object.FindFirstObjectByType<CutsceneDirector2D>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            return;
        }

        GameObject obj = CreateAtSceneViewPivot("CutsceneDirector2D");
        obj.AddComponent<CutsceneDirector2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Barril Volátil Térmico (ThermalBarrel2D)", false, 55)]
    public static void SpawnThermalBarrel()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalBarrel_Volatile");
        obj.AddComponent<BoxCollider2D>();
        obj.AddComponent<ThermalBarrel2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Válvula Reguladora de Vapor (ThermalConduitSwitch2D)", false, 56)]
    public static void SpawnConduitSwitch()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalConduitSwitch");
        obj.AddComponent<CircleCollider2D>();
        obj.AddComponent<ThermalConduitSwitch2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Peligro de Vapor o Escoria (ThermalHazard2D)", false, 57)]
    public static void SpawnThermalHazard()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalHazard_SteamJet");
        obj.AddComponent<BoxCollider2D>();
        obj.AddComponent<ThermalHazard2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Torreta Láser Hackeable (HackableLaserTurret2D)", false, 58)]
    public static void SpawnHackableTurret()
    {
        GameObject obj = CreateAtSceneViewPivot("HackableLaserTurret");
        obj.AddComponent<CircleCollider2D>();
        obj.AddComponent<HackableLaserTurret2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Anclaje de Gancho Magnético [F] (ThermalGrapplePoint2D)", false, 59)]
    public static void SpawnGrapplePoint()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalGrappleAnchor");
        obj.AddComponent<ThermalGrapplePoint2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Estación de Forja de Módulos [E] (ThermalUpgradeForge2D)", false, 60)]
    public static void SpawnUpgradeForge()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalUpgradeForge");
        obj.AddComponent<ThermalUpgradeForge2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Caja de Suministros Rompible (BreakableSupplyCrate2D)", false, 61)]
    public static void SpawnBreakableCrate()
    {
        GameObject obj = CreateAtSceneViewPivot("BreakableSupplyCrate");
        obj.AddComponent<SpriteRenderer>();
        obj.AddComponent<BoxCollider2D>();
        obj.AddComponent<BreakableSupplyCrate2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Datapad de Lore [E] (LoreDatapad2D)", false, 62)]
    public static void SpawnLoreDatapad()
    {
        GameObject obj = CreateAtSceneViewPivot("LoreDatapad_Virtropolis");
        obj.AddComponent<LoreDatapad2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Terminal de Contratos Opcionales [E] (ThermalContractTerminal2D)", false, 63)]
    public static void SpawnContractTerminal()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalContractTerminal");
        obj.AddComponent<ThermalContractTerminal2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Baliza Checkpoint Térmica (ThermalCheckpoint2D)", false, 64)]
    public static void SpawnThermalCheckpoint()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalCheckpoint_Beacon");
        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(4.5f, 9f);
        col.offset = new Vector2(0f, 4.5f);
        obj.AddComponent<ThermalCheckpoint2D>();
    }

    [MenuItem("ThermalRust/Crear Objeto Táctico en Escena/Unidad Enemiga Avanzada o Jefe (ThermalEnemyUnit2D)", false, 65)]
    public static void SpawnThermalEnemyUnit()
    {
        GameObject obj = CreateAtSceneViewPivot("ThermalEnemyUnit_CiberSec");
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) obj.layer = enemyLayer;
        obj.AddComponent<SpriteRenderer>();
        Rigidbody2D rb = obj.AddComponent<Rigidbody2D>();
        rb.gravityScale = 3.5f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        CapsuleCollider2D col = obj.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(4.2f, 9.6f);
        obj.AddComponent<ThermalEnemyUnit2D>();
    }

    // =========================================================================
    // 3. OPCIÓN MANUAL PARA CONSTRUIR O QUITAR EL MEGA-NIVEL PROCEDURAL
    // =========================================================================
    [MenuItem("ThermalRust/Demo Completa Manual (LasCalderasDemoSetup2D)/Construir Mega-Nivel Sector 02 (Manual)", false, 100)]
    public static void BuildManualFullSectorDemo()
    {
        if (!Application.isPlaying)
        {
            bool confirmed = EditorUtility.DisplayDialog(
                "Construir Mega-Nivel Sector 02 (Manual)",
                "Esto generará las plataformas, luces y enemigos del Mega-Nivel Sector 02 dentro del contenedor 'Sector02_LasCalderas_DemoDirector'.\n\n" +
                "Recomendación: úsalo en una escena vacía o de prueba para no superponer geometría sobre tu nivel manual (puedes quitarlo en cualquier momento con 'Eliminar Mega-Nivel Manual').\n\n" +
                "¿Deseas generarlo ahora?",
                "Sí, generar Mega-Nivel",
                "Cancelar");

            if (!confirmed) return;
        }

        LasCalderasDemoSetup2D director = Object.FindFirstObjectByType<LasCalderasDemoSetup2D>();
        if (director == null)
        {
            GameObject obj = new GameObject(ManualDemoObjectName);
            if (!Application.isPlaying)
            {
                Undo.RegisterCreatedObjectUndo(obj, "Construir Mega-Nivel Manual Sector 02");
            }
            director = obj.AddComponent<LasCalderasDemoSetup2D>();
        }

        director.TriggerManualBuildFromMenu(enableOnPlay: true);
        Selection.activeGameObject = director.gameObject;
    }

    [MenuItem("ThermalRust/Demo Completa Manual (LasCalderasDemoSetup2D)/Eliminar Mega-Nivel Manual de la Escena", false, 101)]
    public static void RemoveManualFullSectorDemo()
    {
        LasCalderasDemoSetup2D director = Object.FindFirstObjectByType<LasCalderasDemoSetup2D>();
        if (director == null)
        {
            Debug.Log("[ThermalRust] No hay ningún Mega-Nivel manual activo en esta escena.");
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(director.gameObject);
        }
        else
        {
            Undo.DestroyObjectImmediate(director.gameObject);
        }
        Debug.Log("[ThermalRust] Mega-Nivel manual eliminado limpiamente.");
    }

    private static T EnsureComponent<T>(GameObject target) where T : Component
    {
        T existing = target.GetComponent<T>();
        if (existing != null) return existing;

        T foundInScene = Object.FindFirstObjectByType<T>();
        if (foundInScene != null && target.name == SceneSystemsObjectName)
        {
            return foundInScene;
        }

        return Undo.AddComponent<T>(target);
    }

    private static GameObject CreateAtSceneViewPivot(string name)
    {
        Vector3 spawnPos = Vector3.zero;
        if (SceneView.lastActiveSceneView != null)
        {
            Vector3 pivot = SceneView.lastActiveSceneView.pivot;
            spawnPos = new Vector3(Mathf.Round(pivot.x * 2f) * 0.5f, Mathf.Round(pivot.y * 2f) * 0.5f, 0f);
        }

        GameObject obj = new GameObject(name);
        obj.transform.position = spawnPos;
        Undo.RegisterCreatedObjectUndo(obj, $"Crear {name}");
        Selection.activeGameObject = obj;
        return obj;
    }

    private enum TileVisualKind
    {
        SteelDeck,
        HazardStripe,
        BackdropPanel
    }

    private static void EnsureDirectoryExists(string assetFolderPath)
    {
        string normalized = assetFolderPath.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(normalized)) return;

        string[] parts = normalized.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static int ResolveLayerOrFallback(string layerName, int fallbackLayer)
    {
        int found = LayerMask.NameToLayer(layerName);
        return found >= 0 ? found : fallbackLayer;
    }

    private static Material LoadLitSpriteMaterial()
    {
        string guidPath = AssetDatabase.GUIDToAssetPath("a97c105638bdf8b4a8650670310a4cd3");
        Material mat = !string.IsNullOrEmpty(guidPath) ? AssetDatabase.LoadAssetAtPath<Material>(guidPath) : null;
        if (mat != null) return mat;

        return AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat");
    }

    private static Sprite LoadSpriteByGuidOrPath(string guid, string fallbackPath)
    {
        string resolvedPath = !string.IsNullOrEmpty(guid) ? AssetDatabase.GUIDToAssetPath(guid) : string.Empty;
        Sprite sprite = LoadFirstSpriteAtAssetPath(resolvedPath);
        if (sprite != null) return sprite;

        return LoadFirstSpriteAtAssetPath(fallbackPath);
    }

    private static Sprite LoadFirstSpriteAtAssetPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return null;

        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (subAssets != null)
        {
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is Sprite s) return s;
            }
        }
        return null;
    }

    private static Sprite EnsurePixelTileAsset(string assetPath, TileVisualKind kind)
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (existing != null) return existing;

        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Color c;
                if (kind == TileVisualKind.SteelDeck)
                {
                    bool topHighlight = y >= size - 3;
                    bool bottomShadow = y <= 2;
                    bool rivet = (y == size - 6 || y == 5) && (x % 8 == 4);
                    float shade = topHighlight ? 1.0f : (bottomShadow ? 0.52f : (rivet ? 0.92f : 0.76f));
                    if (y == size / 2) shade *= 0.85f;
                    c = new Color(shade, shade, shade, 1f);
                }
                else if (kind == TileVisualKind.HazardStripe)
                {
                    bool border = y <= 2 || y >= size - 3;
                    bool stripe = ((x + y) / 6) % 2 == 0;
                    Color warnOrange = new Color(0.95f, 0.48f, 0.10f, 1f);
                    Color warnDark = new Color(0.14f, 0.16f, 0.20f, 1f);
                    c = border ? new Color(0.35f, 0.38f, 0.44f, 1f) : (stripe ? warnOrange : warnDark);
                }
                else
                {
                    bool frame = x <= 2 || x >= size - 3 || (y % 8 == 0);
                    float v = frame ? 0.95f : 0.62f;
                    c = new Color(v, v, v, 1f);
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();

        File.WriteAllBytes(assetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static GameObject CreateSectorDeck(
        Transform parent,
        string objName,
        float minX,
        float maxX,
        float topY,
        float thickness,
        int groundLayer,
        Sprite sprite,
        Material litMat)
    {
        float width = Mathf.Max(1f, maxX - minX);
        float centerX = (minX + maxX) * 0.5f;
        float centerY = topY - thickness * 0.5f;

        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        obj.layer = groundLayer;
        obj.transform.position = new Vector3(centerX, centerY, 0f);
        obj.transform.localScale = new Vector3(width, thickness, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (litMat != null) sr.sharedMaterial = litMat;
        sr.color = new Color(0.24f, 0.28f, 0.35f, 1f);
        sr.sortingOrder = -2;

        obj.AddComponent<BoxCollider2D>();
        return obj;
    }

    private static GameObject CreateSectorWall(
        Transform parent,
        string objName,
        float minX,
        float maxX,
        float bottomY,
        float topY,
        int groundLayer,
        Sprite sprite,
        Material litMat)
    {
        return CreateSectorDeck(parent, objName, minX, maxX, topY, Mathf.Max(1f, topY - bottomY), groundLayer, sprite, litMat);
    }

    private static GameObject CreateSectorBlastGate(
        Transform parent,
        string gateName,
        Vector3 centerPos,
        Vector2 size,
        int groundLayer,
        Sprite stripeSprite,
        Material litMat,
        out Light2D indicatorLight)
    {
        GameObject gate = new GameObject(gateName);
        gate.transform.SetParent(parent, false);
        gate.layer = groundLayer;
        gate.transform.position = centerPos;

        GameObject plate = new GameObject("GateArmorPlate");
        plate.transform.SetParent(gate.transform, false);
        plate.layer = groundLayer;
        plate.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = plate.AddComponent<SpriteRenderer>();
        sr.sprite = stripeSprite;
        if (litMat != null) sr.sharedMaterial = litMat;
        sr.color = new Color(0.86f, 0.88f, 0.92f, 1f);
        sr.sortingOrder = 1;

        BoxCollider2D col = gate.AddComponent<BoxCollider2D>();
        col.size = size;

        GameObject lightObj = new GameObject("GateStatusLight2D");
        lightObj.transform.SetParent(gate.transform, false);
        lightObj.transform.localPosition = new Vector3(-2.4f, 1.5f, 0f);
        indicatorLight = lightObj.AddComponent<Light2D>();
        indicatorLight.lightType = Light2D.LightType.Point;
        indicatorLight.pointLightOuterRadius = 11f;
        indicatorLight.intensity = 2.0f;
        indicatorLight.color = new Color(1f, 0.16f, 0.12f, 1f);

        return gate;
    }

    private static void BuildSectorBackdrop(
        Transform levelRoot,
        Sprite backdropSprite,
        Sprite beamSprite,
        Material litMat,
        float minX,
        float maxX)
    {
        GameObject bgRoot = new GameObject("Virtropolis_DistrictBackdrop");
        bgRoot.transform.SetParent(levelRoot, false);

        for (float x = minX; x <= maxX; x += 26f)
        {
            GameObject pillar = new GameObject("BgDistrictPillar");
            pillar.transform.SetParent(bgRoot.transform, false);
            pillar.transform.position = new Vector3(x, 10f, 0f);
            pillar.transform.localScale = new Vector3(3.6f, 40f, 1f);
            SpriteRenderer sr = pillar.AddComponent<SpriteRenderer>();
            sr.sprite = backdropSprite;
            if (litMat != null) sr.sharedMaterial = litMat;
            sr.color = new Color(0.11f, 0.13f, 0.18f, 0.92f);
            sr.sortingOrder = -20;

            GameObject girder = new GameObject("BgOverheadBeam");
            girder.transform.SetParent(bgRoot.transform, false);
            girder.transform.position = new Vector3(x + 13f, 19.5f, 0f);
            girder.transform.localScale = new Vector3(26f, 1.4f, 1f);
            SpriteRenderer gSr = girder.AddComponent<SpriteRenderer>();
            gSr.sprite = beamSprite;
            if (litMat != null) gSr.sharedMaterial = litMat;
            gSr.color = new Color(0.15f, 0.18f, 0.24f, 0.88f);
            gSr.sortingOrder = -18;
        }
    }

    private static Light2D CreateSectorSpotLight(
        Transform parent,
        string lightName,
        Vector3 pos,
        Color color,
        float intensity,
        float outerRadius,
        float outerAngle)
    {
        GameObject lamp = new GameObject(lightName);
        lamp.transform.SetParent(parent, false);
        lamp.transform.position = pos;
        lamp.transform.rotation = Quaternion.Euler(0f, 0f, 180f);

        Light2D light2D = lamp.AddComponent<Light2D>();
        light2D.lightType = Light2D.LightType.Point;
        light2D.pointLightInnerAngle = outerAngle * 0.45f;
        light2D.pointLightOuterAngle = outerAngle;
        light2D.pointLightInnerRadius = 2.2f;
        light2D.pointLightOuterRadius = outerRadius;
        light2D.color = color;
        light2D.intensity = intensity;
        return light2D;
    }

    private static GameObject CreateOpenWorldPlayer(
        Vector3 spawnPos,
        int groundLayer,
        int enemyLayer,
        Material litMat,
        Sprite idleSprite,
        Sprite walkSprite,
        Sprite runSpriteA,
        Sprite runSpriteB,
        Sprite weaponSprite)
    {
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.layer = 0;
        player.transform.position = spawnPos;

        SpriteRenderer sr = player.AddComponent<SpriteRenderer>();
        sr.sprite = idleSprite != null ? idleSprite : runSpriteA;
        if (litMat != null) sr.sharedMaterial = litMat;
        sr.sortingOrder = 5;

        Rigidbody2D rb = player.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 3.5f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        CapsuleCollider2D col = player.AddComponent<CapsuleCollider2D>();
        col.direction = CapsuleDirection2D.Vertical;
        col.size = new Vector2(4.5f, 10.24f);

        GameObject groundCheckObj = new GameObject("GroundCheck");
        groundCheckObj.transform.SetParent(player.transform, false);
        groundCheckObj.transform.localPosition = new Vector3(0f, -5.0f, 0f);

        GameObject rimObj = new GameObject("VesperRimLight2D");
        rimObj.transform.SetParent(player.transform, false);
        rimObj.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        Light2D rim = rimObj.AddComponent<Light2D>();
        rim.lightType = Light2D.LightType.Point;
        rim.pointLightInnerRadius = 1.5f;
        rim.pointLightOuterRadius = 10f;
        rim.color = new Color(1f, 0.78f, 0.56f, 1f);
        rim.intensity = 0.78f;

        PlayerMovement2D movement = player.AddComponent<PlayerMovement2D>();
        SerializedObject moveSo = new SerializedObject(movement);
        moveSo.FindProperty("idleSprite").objectReferenceValue = idleSprite;
        moveSo.FindProperty("walkSprite").objectReferenceValue = walkSprite;
        SerializedProperty runArr = moveSo.FindProperty("runSprites");
        runArr.arraySize = 2;
        runArr.GetArrayElementAtIndex(0).objectReferenceValue = runSpriteA;
        runArr.GetArrayElementAtIndex(1).objectReferenceValue = runSpriteB;
        moveSo.FindProperty("jumpSprite").objectReferenceValue = runSpriteB != null ? runSpriteB : runSpriteA;
        moveSo.FindProperty("groundCheck").objectReferenceValue = groundCheckObj.transform;
        moveSo.FindProperty("groundLayer").intValue = 1 << groundLayer;
        moveSo.ApplyModifiedPropertiesWithoutUndo();

        PlayerCombat2D combat = player.AddComponent<PlayerCombat2D>();
        SerializedObject combatSo = new SerializedObject(combat);
        combatSo.FindProperty("meleeWeaponSprite").objectReferenceValue = weaponSprite;
        combatSo.FindProperty("rangedWeaponSprite").objectReferenceValue = weaponSprite;
        combatSo.FindProperty("enemyLayer").intValue = 1 << enemyLayer;
        combatSo.FindProperty("obstacleLayer").intValue = 1 << groundLayer;
        combatSo.ApplyModifiedPropertiesWithoutUndo();

        PlayerStats2D stats = player.AddComponent<PlayerStats2D>();
        SerializedObject statsSo = new SerializedObject(stats);
        statsSo.FindProperty("killPlaneY").floatValue = -28f;
        statsSo.FindProperty("initialObjectiveText").stringValue = "EXPLORA VIRTROPOLIS Y DIRÍGETE A LA PLAZA CENTRAL";
        statsSo.ApplyModifiedPropertiesWithoutUndo();

        player.AddComponent<ThermalIgnitionSkill2D>();

        PlayerAcrobatics2D acrobatics = player.AddComponent<PlayerAcrobatics2D>();
        SerializedObject acroSo = new SerializedObject(acrobatics);
        acroSo.FindProperty("wallAndGroundMask").intValue = 1 << groundLayer;
        acroSo.ApplyModifiedPropertiesWithoutUndo();

        player.AddComponent<ThermalCombatEnhancer2D>();
        return player;
    }

    private static Camera ConfigureMainCameraForSector03(Transform playerTransform, SpriteRenderer playerSr)
    {
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.position = new Vector3(playerTransform.position.x, playerTransform.position.y + 2.2f, -10f);

        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 13.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.032f, 0.038f, 0.052f, 1f);
        cam.allowMSAA = false;

        camObj.AddComponent<AudioListener>();

        UniversalAdditionalCameraData camData = camObj.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        AudioSource music = camObj.AddComponent<AudioSource>();
        string clipPath = AssetDatabase.GUIDToAssetPath("e5aeae05a434b8144913974718bd98c4");
        AudioClip ostClip = !string.IsNullOrEmpty(clipPath)
            ? AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath)
            : AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/OST/Neon Pursuit.mp3");
        music.clip = ostClip;
        music.loop = true;
        music.playOnAwake = true;
        music.volume = 0.45f;

        CameraFollow2D follow = camObj.AddComponent<CameraFollow2D>();
        SerializedObject followSo = new SerializedObject(follow);
        followSo.FindProperty("target").objectReferenceValue = playerTransform;
        followSo.FindProperty("targetSprite").objectReferenceValue = playerSr;
        followSo.FindProperty("baseOffset").vector3Value = new Vector3(0f, 2.2f, -10f);
        followSo.FindProperty("lookAheadX").floatValue = 2.5f;
        followSo.FindProperty("smoothTime").floatValue = 0.16f;
        followSo.FindProperty("clampY").boolValue = true;
        followSo.FindProperty("minY").floatValue = -8f;
        followSo.FindProperty("maxY").floatValue = 26f;
        followSo.ApplyModifiedPropertiesWithoutUndo();

        return cam;
    }

    private static void ConfigureHudForSector03(ThermalHUD2D hud, float startX, float endX)
    {
        SerializedObject so = new SerializedObject(hud);
        so.FindProperty("showControlsHintOnStart").boolValue = true;
        so.FindProperty("sectorStartX").floatValue = startX;
        so.FindProperty("sectorEndX").floatValue = endX;
        so.FindProperty("sectorHeaderCode").stringValue = "SECTOR 03";
        so.FindProperty("defaultObjectiveLabel").stringValue = "EXPLORA VIRTROPOLIS Y DIRÍGETE A LA PLAZA CENTRAL";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigurePauseMenuForSector03(TacticalPauseMenu2D pauseMenu)
    {
        SerializedObject so = new SerializedObject(pauseMenu);
        so.FindProperty("sectorDisplayTitle").stringValue = "SECTOR 03: VIRTROPOLIS — SECTOR ABIERTO";
        SerializedProperty warps = so.FindProperty("warpPoints");
        warps.arraySize = 4;

        SetWarpPointProperty(warps.GetArrayElementAtIndex(0), "Ala Oeste: Subestación y Antenas", new Vector3(-48f, 5.5f, 0f), "EXPLORA LA SUBESTACIÓN OESTE DE VIRTROPOLIS");
        SetWarpPointProperty(warps.GetArrayElementAtIndex(1), "Centro Abierto: Spawn y Kael", new Vector3(-2f, 5.2f, 0f), "EXPLORA VIRTROPOLIS Y DIRÍGETE A LA PLAZA CENTRAL");
        SetWarpPointProperty(warps.GetArrayElementAtIndex(2), "Plaza Central (Cortometraje)", new Vector3(70f, 5.2f, 0f), "ENTRA AL NÚCLEO DE LA PLAZA CENTRAL");
        SetWarpPointProperty(warps.GetArrayElementAtIndex(3), "Corredor Este y Extracción", new Vector3(186f, 5.2f, 0f), "ACTIVA LA TERMINAL DE EXTRACCIÓN [E]");

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetWarpPointProperty(SerializedProperty prop, string label, Vector3 pos, string objectiveHint)
    {
        prop.FindPropertyRelative("label").stringValue = label;
        prop.FindPropertyRelative("worldPosition").vector3Value = pos;
        prop.FindPropertyRelative("objectiveHint").stringValue = objectiveHint;
    }

    private static void CreateSectorGrapplePoint(Transform parent, string name, Vector3 pos)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = pos;
        obj.AddComponent<ThermalGrapplePoint2D>();
    }

    private static void CreateSectorMovingPlatform(
        Transform parent,
        string name,
        Vector3 startPos,
        Vector2 size,
        Vector3 moveOffset,
        float speed,
        int groundLayer,
        Sprite stripeSprite,
        Material litMat)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.layer = groundLayer;
        obj.transform.position = startPos;

        GameObject visual = new GameObject("PlatformDeck");
        visual.transform.SetParent(obj.transform, false);
        visual.layer = groundLayer;
        visual.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = stripeSprite;
        if (litMat != null) sr.sharedMaterial = litMat;
        sr.sortingOrder = 0;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = size;

        MovingPlatform2D mover = obj.AddComponent<MovingPlatform2D>();
        SerializedObject so = new SerializedObject(mover);
        so.FindProperty("localMoveOffset").vector3Value = moveOffset;
        so.FindProperty("moveSpeed").floatValue = speed;
        so.FindProperty("waitAtEnds").floatValue = 0.65f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateSectorInteractable<T>(Transform parent, string name, Vector3 pos) where T : Component
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = pos;
        obj.AddComponent<T>();
    }

    private static void CreateSectorDatapad(Transform parent, string name, Vector3 pos, string title, string[] lines, Sprite icon)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = pos;
        LoreDatapad2D pad = obj.AddComponent<LoreDatapad2D>();

        SerializedObject so = new SerializedObject(pad);
        so.FindProperty("logTitle").stringValue = title;
        so.FindProperty("logIcon").objectReferenceValue = icon;
        SerializedProperty linesProp = so.FindProperty("logLines");
        linesProp.arraySize = lines.Length;
        for (int i = 0; i < lines.Length; i++)
        {
            linesProp.GetArrayElementAtIndex(i).stringValue = lines[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateSectorCheckpoint(Transform parent, string name, Vector3 pos, string label, string nextObj)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = pos;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(4.5f, 9f);
        col.offset = new Vector2(0f, 4.5f);

        ThermalCheckpoint2D cp = obj.AddComponent<ThermalCheckpoint2D>();
        SerializedObject so = new SerializedObject(cp);
        so.FindProperty("checkpointName").stringValue = label;
        so.FindProperty("nextObjectiveText").stringValue = nextObj;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateSectorPickup(Transform parent, string name, Vector3 pos, ThermalPickup2D.PickupKind kind, float amount)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = pos;

        obj.AddComponent<SpriteRenderer>();
        CircleCollider2D col = obj.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 1.25f;

        ThermalPickup2D pickup = obj.AddComponent<ThermalPickup2D>();
        SerializedObject so = new SerializedObject(pickup);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.FindProperty("amount").floatValue = amount;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateSectorWorldSign(Transform parent, string name, Vector3 pos, string text)
    {
        GameObject sign = new GameObject(name);
        sign.transform.SetParent(parent, false);
        sign.transform.position = pos;

        TextMesh tm = sign.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 36;
        tm.characterSize = 0.13f;
        tm.fontStyle = FontStyle.Bold;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.58f, 0.18f, 0.88f);

        MeshRenderer mr = sign.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = -5;
    }

    private static void InstantiateSectorKael(Transform parent, Vector3 pos, Sprite portrait, string speakerName, string[] lines)
    {
        GameObject kaelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/NPC_Kael.prefab");
        GameObject kaelObj;
        if (kaelPrefab != null)
        {
            kaelObj = (GameObject)PrefabUtility.InstantiatePrefab(kaelPrefab, parent);
            kaelObj.name = "NPC_Kael";
        }
        else
        {
            kaelObj = new GameObject("NPC_Kael");
            kaelObj.transform.SetParent(parent, false);
            SpriteRenderer sr = kaelObj.AddComponent<SpriteRenderer>();
            sr.sprite = portrait;
            BoxCollider2D col = kaelObj.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(6f, 10f);
            kaelObj.AddComponent<NPCInteractable2D>();
        }

        kaelObj.SetActive(true);
        kaelObj.transform.position = pos;

        SpriteRenderer kSr = kaelObj.GetComponent<SpriteRenderer>();
        if (kSr != null)
        {
            kSr.sortingOrder = 5;
            if (kSr.sprite == null && portrait != null) kSr.sprite = portrait;
        }

        NPCInteractable2D npc = kaelObj.GetComponent<NPCInteractable2D>();
        if (npc != null)
        {
            SerializedObject so = new SerializedObject(npc);
            so.FindProperty("characterName").stringValue = speakerName;
            if (portrait != null) so.FindProperty("portraitSprite").objectReferenceValue = portrait;
            SerializedProperty linesProp = so.FindProperty("dialogueLines");
            linesProp.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                linesProp.GetArrayElementAtIndex(i).stringValue = lines[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void InstantiateSectorGuard(Transform parent, string name, Vector3 pos, float patrolDist, bool speakFirst)
    {
        GameObject enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_Cibersec.prefab");
        if (enemyPrefab == null) return;

        GameObject guardObj = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab, parent);
        guardObj.name = name;
        guardObj.SetActive(true);
        guardObj.transform.position = pos;

        EnemyPatrol2D patrol = guardObj.GetComponent<EnemyPatrol2D>();
        if (patrol != null)
        {
            SerializedObject so = new SerializedObject(patrol);
            so.FindProperty("patrolDistance").floatValue = patrolDist;
            so.FindProperty("speakBeforeFight").boolValue = speakFirst;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void ConfigureExtractionTerminalForSector03(AdvancedExtractionTerminal2D terminal, CutsceneDirector2D director)
    {
        SerializedObject so = new SerializedObject(terminal);
        so.FindProperty("cutsceneDirector").objectReferenceValue = director;
        so.FindProperty("sectorTitle").stringValue = "SECTOR 03: VIRTROPOLIS — SECTOR ABIERTO";
        so.FindProperty("terminalSpeakerName").stringValue = "CONSOLA CENTRAL // SECTOR 03";
        SerializedProperty lines = so.FindProperty("extractionDialogueLines");
        lines.arraySize = 2;
        lines.GetArrayElementAtIndex(0).stringValue = "ENLACE DE VIRTROPOLIS CONFIRMADO. Firma térmica de Vesper validada.";
        lines.GetArrayElementAtIndex(1).stringValue = "Transmitiendo telemetría del distrito hacia la red rebelde. Extracción iniciada.";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Transform CreateMarker(Transform parent, string name, Vector3 pos)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = pos;
        return obj.transform;
    }

    private static void BuildPlazaCutsceneChain(
        Transform parent,
        CutsceneDirector2D director,
        PlayerStats2D playerStats,
        Transform keyPoint1,
        Transform keyPoint2,
        Transform keyPoint3,
        Light2D spot1,
        Light2D spot2A,
        Light2D spot2B,
        Light2D spot3,
        Light2D extSpotA,
        Light2D extSpotB,
        GameObject extractionGate,
        Light2D gateIndicatorLight,
        Sprite vesperPortrait,
        Sprite kaelPortrait)
    {
        // Paso 1: Disparo automático al caminar libremente hacia la Plaza Central
        GameObject step1Obj = new GameObject("LevelTrigger_Cortometraje_01_Torre");
        step1Obj.transform.SetParent(parent, false);
        step1Obj.transform.position = new Vector3(76f, 5.5f, 0f);
        BoxCollider2D col1 = step1Obj.AddComponent<BoxCollider2D>();
        col1.isTrigger = true;
        col1.size = new Vector2(10f, 18f);
        LevelEventTrigger2D trig1 = step1Obj.AddComponent<LevelEventTrigger2D>();

        // Paso 2: Segundo paneo hacia el centro de la plaza y explicación de Kael
        GameObject step2Obj = new GameObject("LevelTrigger_Cortometraje_02_NucleoPlaza");
        step2Obj.transform.SetParent(parent, false);
        step2Obj.transform.position = new Vector3(86f, 5.5f, 0f);
        BoxCollider2D col2 = step2Obj.AddComponent<BoxCollider2D>();
        col2.isTrigger = true;
        col2.enabled = false;
        col2.size = new Vector2(2f, 2f);
        LevelEventTrigger2D trig2 = step2Obj.AddComponent<LevelEventTrigger2D>();

        // Paso 3: Tercer paneo hacia la compuerta de extracción, diálogo final, devolución de control y apertura de ruta
        GameObject step3Obj = new GameObject("LevelTrigger_Cortometraje_03_Extraccion");
        step3Obj.transform.SetParent(parent, false);
        step3Obj.transform.position = new Vector3(96f, 5.5f, 0f);
        BoxCollider2D col3 = step3Obj.AddComponent<BoxCollider2D>();
        col3.isTrigger = true;
        col3.enabled = false;
        col3.size = new Vector2(2f, 2f);
        LevelEventTrigger2D trig3 = step3Obj.AddComponent<LevelEventTrigger2D>();

        ConfigureCutsceneTriggerStep(
            trig1,
            director,
            waitIfBusy: true,
            new[] { spot1 },
            new Color(1f, 0.45f, 0.10f, 1f),
            3.2f,
            0.55f,
            keyPoint1,
            1.15f,
            0.45f,
            12.0f,
            returnToPlayer: false,
            showBanner: true,
            "SECTOR 03 // VIRTROPOLIS ABIERTO",
            "PLAZA DEL NÚCLEO CENTRAL",
            "TRANSMISIÓN INTERCEPTADA — ENLACE KAEL & VESPER",
            "VESPER // TR-07",
            vesperPortrait,
            new[]
            {
                "Las subestaciones periféricas de Virtropolis están operando al máximo para drenar energía hacia el centro.",
                "CIBER-SEC desvió todo el suministro térmico hacia sus servidores corporativos."
            },
            seamlessKeepState: true,
            openGate: null,
            gateLight: null,
            nextTriggerToInvoke: trig2,
            completionPlayerStats: null,
            completionObjective: null);

        ConfigureCutsceneTriggerStep(
            trig2,
            director,
            waitIfBusy: false,
            new[] { spot2A, spot2B },
            new Color(0.20f, 0.92f, 1f, 1f),
            3.35f,
            0.50f,
            keyPoint2,
            1.2f,
            0.45f,
            11.5f,
            returnToPlayer: false,
            showBanner: false,
            "",
            "",
            "",
            "KAEL // ENLACE VIRTROPOLIS",
            kaelPortrait,
            new[]
            {
                "Por eso mantienen sellada esta plaza, Vesper. Desde aquí coordinan el racionamiento de toda la ciudad.",
                "Acabo de localizar el relevo de la compuerta este. Si rompes el bloqueo ahora, tendrás paso libre hacia extracción."
            },
            seamlessKeepState: true,
            openGate: null,
            gateLight: null,
            nextTriggerToInvoke: trig3,
            completionPlayerStats: null,
            completionObjective: null);

        ConfigureCutsceneTriggerStep(
            trig3,
            director,
            waitIfBusy: false,
            new[] { spot3, extSpotA, extSpotB },
            new Color(0.22f, 1f, 0.62f, 1f),
            3.4f,
            0.55f,
            keyPoint3,
            1.25f,
            0.55f,
            12.5f,
            returnToPlayer: true,
            showBanner: false,
            "",
            "",
            "",
            "VESPER // TR-07",
            vesperPortrait,
            new[]
            {
                "Cortafuegos liberado. Veo la Terminal de Extracción al fondo del corredor este.",
                "Aseguraré los datos restantes del sector antes de activar la salida."
            },
            seamlessKeepState: false,
            openGate: extractionGate,
            gateLight: gateIndicatorLight,
            nextTriggerToInvoke: null,
            completionPlayerStats: playerStats,
            completionObjective: "RUTA HABILITADA — EXPLORA O VE A LA TERMINAL DE EXTRACCIÓN [E]");
    }

    private static void ConfigureCutsceneTriggerStep(
        LevelEventTrigger2D trigger,
        CutsceneDirector2D director,
        bool waitIfBusy,
        Light2D[] lights,
        Color lightColor,
        float lightIntensity,
        float lightDuration,
        Transform cameraTarget,
        float cameraMoveDuration,
        float holdDuration,
        float targetOrthoSize,
        bool returnToPlayer,
        bool showBanner,
        string sectorCode,
        string sectorTitle,
        string sectorSubtitle,
        string speakerName,
        Sprite speakerPortrait,
        string[] dialogueLines,
        bool seamlessKeepState,
        GameObject openGate,
        Light2D gateLight,
        LevelEventTrigger2D nextTriggerToInvoke,
        PlayerStats2D completionPlayerStats,
        string completionObjective)
    {
        SerializedObject so = new SerializedObject(trigger);
        so.FindProperty("triggerOnce").boolValue = true;
        so.FindProperty("playerTag").stringValue = "Player";
        so.FindProperty("chainOrder").enumValueIndex = (int)LevelEventTrigger2D.TriggerChainOrder.LightsThenCutsceneThenEnemiesThenGates;

        so.FindProperty("triggerLights").boolValue = lights != null && lights.Length > 0;
        SerializedProperty lightsProp = so.FindProperty("targetLights");
        lightsProp.arraySize = lights != null ? lights.Length : 0;
        if (lights != null)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                lightsProp.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
            }
        }
        so.FindProperty("enableLights").boolValue = true;
        so.FindProperty("changeLightColor").boolValue = true;
        so.FindProperty("targetLightColor").colorValue = lightColor;
        so.FindProperty("changeLightIntensity").boolValue = true;
        so.FindProperty("targetLightIntensity").floatValue = lightIntensity;
        so.FindProperty("lightTransitionDuration").floatValue = lightDuration;
        so.FindProperty("pulseLightsAsAlert").boolValue = false;
        so.FindProperty("waitForLightTransition").boolValue = true;
        so.FindProperty("delayAfterLights").floatValue = 0.05f;

        so.FindProperty("triggerEnemyWaves").boolValue = false;
        so.FindProperty("enemyWaves").arraySize = 0;

        bool hasGate = openGate != null;
        so.FindProperty("triggerGates").boolValue = hasGate;
        SerializedProperty gatesProp = so.FindProperty("gateActions");
        gatesProp.arraySize = hasGate ? 1 : 0;
        if (hasGate)
        {
            SerializedProperty gateProp = gatesProp.GetArrayElementAtIndex(0);
            gateProp.FindPropertyRelative("gateName").stringValue = "Compuerta Ruta Extracción";
            gateProp.FindPropertyRelative("gateObject").objectReferenceValue = openGate;
            gateProp.FindPropertyRelative("operation").enumValueIndex = (int)LevelEventTrigger2D.GateOperation.SlideOpen;
            gateProp.FindPropertyRelative("slideOffset").vector3Value = new Vector3(0f, 15.5f, 0f);
            gateProp.FindPropertyRelative("slideDuration").floatValue = 1.15f;
            gateProp.FindPropertyRelative("disableCollidersOnOpen").boolValue = true;
            SerializedProperty indLights = gateProp.FindPropertyRelative("gateIndicatorLights");
            indLights.arraySize = gateLight != null ? 1 : 0;
            if (gateLight != null) indLights.GetArrayElementAtIndex(0).objectReferenceValue = gateLight;
            gateProp.FindPropertyRelative("gateIndicatorTargetColor").colorValue = new Color(0.20f, 1f, 0.55f, 1f);
        }

        so.FindProperty("triggerCutscene").boolValue = true;
        so.FindProperty("cutsceneDirector").objectReferenceValue = director;
        so.FindProperty("waitIfDirectorBusy").boolValue = waitIfBusy;
        so.FindProperty("waitForCutsceneToFinish").boolValue = true;
        so.FindProperty("delayAfterCutscene").floatValue = 0f;

        SerializedProperty seq = so.FindProperty("cutsceneSequence");
        seq.FindPropertyRelative("useLetterbox").boolValue = true;
        seq.FindPropertyRelative("lockPlayerControl").boolValue = true;
        seq.FindPropertyRelative("cameraTarget").objectReferenceValue = cameraTarget;
        seq.FindPropertyRelative("cameraOffset").vector3Value = Vector3.zero;
        seq.FindPropertyRelative("cameraMoveDuration").floatValue = cameraMoveDuration;
        seq.FindPropertyRelative("holdOnTargetDuration").floatValue = holdDuration;
        seq.FindPropertyRelative("targetOrthoSize").floatValue = targetOrthoSize;
        seq.FindPropertyRelative("returnCameraToPlayer").boolValue = returnToPlayer;
        seq.FindPropertyRelative("cameraReturnDuration").floatValue = 0.85f;
        seq.FindPropertyRelative("showBanner").boolValue = showBanner;
        seq.FindPropertyRelative("sectorCode").stringValue = sectorCode;
        seq.FindPropertyRelative("sectorTitle").stringValue = sectorTitle;
        seq.FindPropertyRelative("sectorSubtitle").stringValue = sectorSubtitle;
        seq.FindPropertyRelative("bannerHoldDuration").floatValue = 1.85f;
        seq.FindPropertyRelative("playDialogue").boolValue = dialogueLines != null && dialogueLines.Length > 0;
        seq.FindPropertyRelative("speakerName").stringValue = speakerName;
        seq.FindPropertyRelative("speakerPortrait").objectReferenceValue = speakerPortrait;
        SerializedProperty linesProp = seq.FindPropertyRelative("dialogueLines");
        linesProp.arraySize = dialogueLines != null ? dialogueLines.Length : 0;
        if (dialogueLines != null)
        {
            for (int i = 0; i < dialogueLines.Length; i++)
            {
                linesProp.GetArrayElementAtIndex(i).stringValue = dialogueLines[i];
            }
        }
        seq.FindPropertyRelative("waitForDialogueToClose").boolValue = true;
        seq.FindPropertyRelative("seamlessKeepStateForNextSequence").boolValue = seamlessKeepState;

        so.ApplyModifiedPropertiesWithoutUndo();

        // Eventos persistentes serializados para enlazar la cadena en Play Mode
        if (nextTriggerToInvoke != null)
        {
            UnityEventTools.AddVoidPersistentListener(trigger.OnChainCompletedEvent, nextTriggerToInvoke.TriggerManually);
        }
        else if (completionPlayerStats != null && !string.IsNullOrEmpty(completionObjective))
        {
            UnityEventTools.AddStringPersistentListener(trigger.OnChainCompletedEvent, completionPlayerStats.SetObjective, completionObjective);
        }
        EditorUtility.SetDirty(trigger);
    }

    private static void ConfigureCutsceneDirectorForSector03(
        CutsceneDirector2D director,
        PlayerMovement2D playerMove,
        PlayerCombat2D playerCombat,
        CameraFollow2D camFollow,
        Camera targetCam,
        DialogueManagerZZZ dialogueMgr,
        Light2D[] introLights,
        Light2D[] outroLights,
        Transform outroFocus)
    {
        SerializedObject so = new SerializedObject(director);
        so.FindProperty("playerMovement").objectReferenceValue = playerMove;
        so.FindProperty("playerCombat").objectReferenceValue = playerCombat;
        so.FindProperty("cameraFollow").objectReferenceValue = camFollow;
        so.FindProperty("targetCamera").objectReferenceValue = targetCam;
        so.FindProperty("dialogueManager").objectReferenceValue = dialogueMgr;
        so.FindProperty("playIntroOnStart").boolValue = false;
        so.FindProperty("initializeIntroLightsOff").boolValue = false;
        so.FindProperty("autoFindSceneSpotLightsIfEmpty").boolValue = false;
        so.FindProperty("introSectorCode").stringValue = "SECTOR 03 // VIRTROPOLIS";
        so.FindProperty("introSectorTitle").stringValue = "SECTOR ABIERTO VIRTROPOLIS";
        so.FindProperty("introSectorSubtitle").stringValue = "RED URBANA INTERVENIDA POR CIBER-SEC";
        so.FindProperty("clampCameraY").boolValue = true;
        so.FindProperty("cameraMinY").floatValue = -8f;
        so.FindProperty("cameraMaxY").floatValue = 26f;
        so.FindProperty("outroCameraTarget").objectReferenceValue = outroFocus;

        SerializedProperty introArr = so.FindProperty("introSpotLights");
        introArr.arraySize = introLights != null ? introLights.Length : 0;
        if (introLights != null)
        {
            for (int i = 0; i < introLights.Length; i++)
            {
                introArr.GetArrayElementAtIndex(i).objectReferenceValue = introLights[i];
            }
        }

        SerializedProperty outroArr = so.FindProperty("outroOverloadLights");
        outroArr.arraySize = outroLights != null ? outroLights.Length : 0;
        if (outroLights != null)
        {
            for (int i = 0; i < outroLights.Length; i++)
            {
                outroArr.GetArrayElementAtIndex(i).objectReferenceValue = outroLights[i];
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].path == scenePath)
            {
                if (!existing[i].enabled)
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing;
                }
                return;
            }
        }

        List<EditorBuildSettingsScene> updated = new List<EditorBuildSettingsScene>(existing)
        {
            new EditorBuildSettingsScene(scenePath, true)
        };
        EditorBuildSettings.scenes = updated.ToArray();
    }
}
#endif
