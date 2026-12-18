#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class ThermalRustEditorTools
{
    private const string SceneSystemsObjectName = "ThermalRust_SceneSystems";
    private const string ManualDemoObjectName = "Sector02_LasCalderas_DemoDirector";
    private const string Sector02ScenePath = "Assets/Scenes/02_LasCalderas.unity";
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
        EnsureSinglePostProcessInScene(systemsRoot);
        EnsureComponent<ThermalAudioSFX2D>(systemsRoot);
        EnsureComponent<CharacterVoiceSystem2D>(systemsRoot);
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

        EnsureOrderedDemoBuildSettings();
        Selection.activeGameObject = systemsRoot;
        Debug.Log("[ThermalRust] Sistemas de cinemáticas, filtro Pixel-Art [F2], audio, voces, HUD, dron CHISPA-02 y mejoras de Vesper listos en tu escena sin alterar tus plataformas ni enemigos.");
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
        Sprite skylineSilhouetteSprite = EnsurePixelTileAsset(Sector03TileFolder + "/Sector03_SkylineSilhouette.png", TileVisualKind.SkylineSilhouette);
        Sprite energyFieldSprite = EnsurePixelTileAsset(Sector03TileFolder + "/Sector03_EnergyGateField.png", TileVisualKind.EnergyField);

        Sprite vesperIdleSprite = LoadSpriteByGuidOrPath("f543166f2d1b88147b4a9f71164190dc", "Assets/Sprites/Characters/Sprite_Vesper_Idle.png");
        Sprite vesperWalkSprite = LoadSpriteByGuidOrPath("77837488fde3cb34eb366c45c1ad2e9d", "Assets/Sprites/Characters/Sprite_Vesper_Walk.png.png");
        Sprite vesperRunASprite = LoadSpriteByGuidOrPath("b70374fdf66627542aca2b13effea7d7", "Assets/Sprites/Characters/Sprite_Vesper.png.png");
        Sprite vesperRunBSprite = LoadSpriteByGuidOrPath("6c33af5e59eb1114c8135542c0919929", "Assets/Sprites/Characters/Sprite_Vesper_Run2.png.png");
        Sprite vesperMeleeSprite = LoadSpriteByGuidOrPath("783599efe8a745243a497e388d8a0033", "Assets/Sprites/Characters/Sprite_Vesper_Melee.png.png");
        Sprite kaelPortraitSprite = LoadSpriteByGuidOrPath("03c3a2fbdf0145f4084646e1edba4587", "Assets/Sprites/Characters/Sprite_kael_idle.png");

        // 1. Iluminación Global 2D de cielo nocturno abierto
        GameObject globalLightObj = new GameObject("Global Light 2D");
        Light2D globalLight = globalLightObj.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.color = new Color(0.62f, 0.74f, 0.92f, 1f);
        globalLight.intensity = 0.44f;

        // 2. Contenedores Principales
        GameObject levelRoot = new GameObject("Level_Geometry");
        GameObject backdropRoot = new GameObject("OpenSky_DistantBackdrop");
        backdropRoot.transform.SetParent(levelRoot.transform, false);
        GameObject lightsRoot = new GameObject("Environment_Lights");
        GameObject worldPropsRoot = new GameObject("Sector03_Interactables");
        GameObject enemiesRoot = new GameObject("Optional_Enemies");
        GameObject landmarksRoot = new GameObject("Cortometraje_PuntosClave");

        // =====================================================================
        // 3. FLUJO ABIERTO DE 3 ZONAS ESCALONADAS (Cielo libre, 0 BoxCollider2D superpuestos)
        // Nota física: Vesper mide 10.24u de alto. Todas las pasarelas elevadas son one-way
        // (PlatformEffector2D) o dejan >13.5u libres para jamás golpear ni trabar a Vesper.
        // =====================================================================

        // Límites exteriores discretos en los extremos del mundo (separación 0.05u sin solape)
        CreateSectorWall(levelRoot.transform, "WorldBoundary_WestEdge", -86.0f, -82.05f, -6.0f, 24.0f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateSectorWall(levelRoot.transform, "WorldBoundary_EastEdge", 234.05f, 238.0f, -6.0f, 24.0f, groundLayer, steelDeckSprite, litSpriteMat);

        // --- ZONA 1: OESTE (Inicio abierto, Kael, Forja y primer acceso elevado) [-82.0 .. +58.0] ---
        CreateSolidGroundDeck(levelRoot.transform, "ZonaOeste_SueloPrincipal", -82.0f, 58.0f, 0.0f, 4.0f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateVisualDeckTrim(levelRoot.transform, "ZonaOeste_TrimForja", 30.0f, 44.0f, 0.0f, 0.36f, hazardStripeSprite, litSpriteMat);

        // Escalera lateral suave (one-way) hacia la subestación elevada oeste y antena
        CreateOneWayElevatedPlatform(levelRoot.transform, "Oeste_AccesoElevado_Paso1", -36.0f, -22.0f, 6.8f, 1.2f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateOneWayElevatedPlatform(levelRoot.transform, "Oeste_Subestacion_TerrazaMedia", -56.0f, -38.0f, 13.6f, 1.3f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateOneWayElevatedPlatform(levelRoot.transform, "Oeste_Antena_MiradorAlto", -78.0f, -58.0f, 20.5f, 1.3f, groundLayer, hazardStripeSprite, litSpriteMat);

        // Mirador alto sobre el sector de la Forja (14.2u de aire libre debajo, acceso por gancho tras Kael)
        CreateOneWayElevatedPlatform(levelRoot.transform, "Oeste_MiradorForja_Alto", 26.0f, 50.0f, 15.5f, 1.3f, groundLayer, steelDeckSprite, litSpriteMat);

        // --- ZONA 2: CENTRAL (Plaza del Cortometraje en dos alturas despejadas) [+58.05 .. +142.0] ---
        CreateSolidGroundDeck(levelRoot.transform, "PlazaCentral_SueloPrincipal", 58.05f, 142.0f, 2.2f, 6.2f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateVisualDeckTrim(levelRoot.transform, "PlazaCentral_EscalonEntradaTrim", 58.0f, 62.5f, 2.2f, 0.40f, hazardStripeSprite, litSpriteMat);
        CreateVisualDeckTrim(levelRoot.transform, "PlazaCentral_CentroTrim", 84.0f, 104.0f, 2.2f, 0.36f, hazardStripeSprite, litSpriteMat);

        // Segunda altura de la Plaza: dos balcones amplios bien espaciados con el centro abierto al cielo
        CreateOneWayElevatedPlatform(levelRoot.transform, "Plaza_BalconOeste", 62.0f, 80.0f, 16.8f, 1.3f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateOneWayElevatedPlatform(levelRoot.transform, "Plaza_BalconEste", 108.0f, 126.0f, 16.8f, 1.3f, groundLayer, steelDeckSprite, litSpriteMat);

        // Compuerta energética compacta al final de la Plaza (sin muro gigante arriba; cielo libre)
        GameObject extractionGate = CreateCompactEnergyExtractionGate(
            levelRoot.transform,
            backdropRoot.transform,
            "Compuerta_RutaExtraccion",
            gateX: 135.0f,
            walkwayTopY: 2.2f,
            gateClearHeight: 11.4f,
            groundLayer,
            steelDeckSprite,
            hazardStripeSprite,
            energyFieldSprite,
            litSpriteMat,
            out Light2D gateIndicatorLight);

        // --- ZONA 3: ESTE (Asalto con ruta alta por gancho + ruta baja directa -> Extracción) [+142.05 .. +234.0] ---
        // Ruta baja de combate directo (1 solo colisionador continuo de 62u)
        CreateSolidGroundDeck(levelRoot.transform, "ZonaEste_RutaBaja_Combate", 142.05f, 204.0f, 0.0f, 4.0f, groundLayer, steelDeckSprite, litSpriteMat);

        // Ruta alta por gancho magnético (pasarelas abiertas a >14.5u sobre la ruta baja)
        CreateOneWayElevatedPlatform(levelRoot.transform, "ZonaEste_RutaAlta_PasarelaA", 154.0f, 174.0f, 15.8f, 1.3f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateOneWayElevatedPlatform(levelRoot.transform, "ZonaEste_RutaAlta_PasarelaB", 184.0f, 204.0f, 17.5f, 1.3f, groundLayer, hazardStripeSprite, litSpriteMat);

        // Explanada final donde confluyen limpiamente la ruta alta y la ruta baja
        CreateSolidGroundDeck(levelRoot.transform, "ZonaEste_ExplanadaExtraccion", 204.05f, 234.0f, 2.2f, 6.2f, groundLayer, steelDeckSprite, litSpriteMat);
        CreateVisualDeckTrim(levelRoot.transform, "ZonaEste_PadExtraccionTrim", 204.0f, 234.0f, 2.2f, 0.42f, hazardStripeSprite, litSpriteMat);

        // Horizonte urbano lejano y soportes suaves de fondo (sin BoxCollider2D, sin columnas negras ni techo)
        BuildOpenSkyHorizonBackdrop(backdropRoot.transform, skylineSilhouetteSprite, litSpriteMat);

        // 4. Luces Spot Light 2D ambientales y dramáticas (colocadas altas sin techo físico)
        CreateSectorSpotLight(lightsRoot.transform, "SpotLight_WestSubstation", new Vector3(-48f, 24f, 0f), new Color(0.28f, 0.88f, 1f, 1f), 1.75f, 28f, 84f);
        CreateSectorSpotLight(lightsRoot.transform, "SpotLight_SpawnAndKael", new Vector3(5f, 21f, 0f), new Color(1f, 0.70f, 0.38f, 1f), 2.15f, 27f, 82f);
        Light2D plazaSpotWest = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave1_TorreForja", new Vector3(38f, 22f, 0f), new Color(1f, 0.56f, 0.20f, 1f), 1.85f, 27f, 80f);

        Light2D plazaSpotCenterA = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave2_NucleoA", new Vector3(84f, 24f, 0f), new Color(0.52f, 0.78f, 1f, 1f), 1.55f, 28f, 86f);
        Light2D plazaSpotCenterB = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave2_NucleoB", new Vector3(104f, 24f, 0f), new Color(0.52f, 0.78f, 1f, 1f), 1.55f, 28f, 86f);
        Light2D plazaSpotEastGate = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_PlazaClave3_CompuertaEste", new Vector3(135f, 22f, 0f), new Color(1f, 0.28f, 0.22f, 1f), 1.55f, 26f, 82f);

        Light2D extractionSpotA = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_EastAssaultRoute", new Vector3(174f, 24f, 0f), new Color(0.28f, 0.92f, 1f, 1f), 1.85f, 28f, 84f);
        Light2D extractionSpotB = CreateSectorSpotLight(lightsRoot.transform, "SpotLight_ExtractionPad", new Vector3(220f, 22f, 0f), new Color(0.24f, 1f, 0.78f, 1f), 2.35f, 28f, 86f);

        // 5. Jugador (Vesper) en terreno inicial amplio y despejado
        GameObject playerObj = CreateOpenWorldPlayer(
            new Vector3(-4.0f, 5.20f, 0f),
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

        // 6. Main Camera con vista respirable de cielo abierto, CameraFollow2D, OST y URP PostProcessing
        Camera mainCam = ConfigureMainCameraForSector03(playerObj.transform, playerSr);
        CameraFollow2D camFollow = mainCam.GetComponent<CameraFollow2D>();

        // 7. UI_Manager (DialogueManagerZZZ)
        GameObject uiManagerObj = new GameObject("UI_Manager");
        DialogueManagerZZZ dialogueManager = uiManagerObj.AddComponent<DialogueManagerZZZ>();

        // 8. Sistemas completos de ThermalRust + Voces + CHISPA-02 + VirtropolisLivingWorld2D
        GameObject systemsRoot = new GameObject(SceneSystemsObjectName);
        CutsceneDirector2D director = systemsRoot.AddComponent<CutsceneDirector2D>();
        systemsRoot.AddComponent<PixelRetroCamera2D>();
        systemsRoot.AddComponent<ThermalPostProcess2D>();
        systemsRoot.AddComponent<ThermalAudioSFX2D>();
        systemsRoot.AddComponent<CharacterVoiceSystem2D>();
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

        ConfigureHudForSector03(hud, -82f, 222f);
        ConfigurePauseMenuForSector03(pauseMenu);

        // 9. Puntos de Gancho Magnético [F] (ThermalGrapplePoint2D) en las 3 zonas
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_Oeste_AntenaAlta", new Vector3(-60.0f, 19.2f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_Oeste_PrimerAccesoMirador", new Vector3(22.0f, 13.8f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_Plaza_ArcoAbierto", new Vector3(94.0f, 19.2f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_Este_RutaAltaInicio", new Vector3(150.0f, 15.2f, 0f));
        CreateSectorGrapplePoint(worldPropsRoot.transform, "Grapple_Este_RutaAltaPuente", new Vector3(180.0f, 18.8f, 0f));

        // 10. Terminales de Contrato Opcionales [E] (ThermalContractTerminal2D)
        CreateSectorInteractable<ThermalContractTerminal2D>(worldPropsRoot.transform, "ContractTerminal_WestSubstation", new Vector3(-47.0f, 13.6f, 0f));
        CreateSectorInteractable<ThermalContractTerminal2D>(worldPropsRoot.transform, "ContractTerminal_PlazaEast", new Vector3(117.0f, 16.8f, 0f));

        // 11. Datapads de Historia [E] (LoreDatapad2D)
        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_LlegadaSector03",
            new Vector3(-14.0f, 0.0f, 0f),
            "ARCHIVO TR-03 // DISTRITO ABIERTO",
            new[]
            {
                "BITÁCORA DE VIRTROPOLIS: El corredor exterior conecta la Subestación Oeste con la Plaza del Núcleo Central.",
                "Controles tácticos: [F] Gancho magnético, [F2] Filtro Pixel/CRT, [F3] Modo Foto y [Q] Onda de Fusión."
            },
            kaelPortraitSprite);

        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_SubestacionOeste",
            new Vector3(-74.0f, 0.0f, 0f),
            "INFORME CIBER-SEC // DRENAJE TÉRMICO",
            new[]
            {
                "REGISTRO DE RED: El vapor excedente de los barrios exteriores fue redirigido hacia la Plaza Central.",
                "Usa las terrazas y el gancho magnético [F] para alcanzar los núcleos de datos en las antenas superiores."
            },
            kaelPortraitSprite);

        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_MiradorAlto",
            new Vector3(32.0f, 15.5f, 0f),
            "NOTA DE KAEL // VÍA AÉREA DESPEJADA",
            new[]
            {
                "Desde este mirador puedes saltar directo hacia el balcón oeste de la Plaza Central sin tocar la calle.",
                "Al cruzar el centro de la plaza sincronizaré tu visor con la compuerta energética del sector este."
            },
            kaelPortraitSprite);

        CreateSectorDatapad(
            worldPropsRoot.transform,
            "Datapad_TerminalEste",
            new Vector3(210.0f, 2.2f, 0f),
            "REGISTRO DE EXTRACCIÓN // VIRTROPOLIS",
            new[]
            {
                "Ambas rutas del corredor este convergen aquí. La terminal principal está lista para extraer la telemetría [E]."
            },
            kaelPortraitSprite);

        // 12. Forja Térmica [E] (ThermalUpgradeForge2D) en espacio abierto antes de la Plaza
        CreateSectorInteractable<ThermalUpgradeForge2D>(worldPropsRoot.transform, "ThermalUpgradeForge_DistritoOeste", new Vector3(36.0f, 0.0f, 0f));

        // 13. Checkpoints, Suministros, Barril táctico y Señalética discreta
        CreateSectorCheckpoint(worldPropsRoot.transform, "Checkpoint_WestSubstation", new Vector3(-26.0f, 0.0f, 0f), "BALIZA OESTE // SUBESTACIÓN", "EXPLORA EL SECTOR O AVANZA A LA PLAZA CENTRAL");
        CreateSectorCheckpoint(worldPropsRoot.transform, "Checkpoint_PlazaCentral", new Vector3(125.0f, 2.2f, 0f), "BALIZA CENTRAL // PLAZA", "CRUZA LA COMPUERTA HACIA LA RUTA DE EXTRACCIÓN");

        CreateSectorPickup(worldPropsRoot.transform, "DataCore_WestAntenna", new Vector3(-70.0f, 22.7f, 0f), ThermalPickup2D.PickupKind.DataCore, 1f);
        CreateSectorPickup(worldPropsRoot.transform, "DataCore_HubSkywalk", new Vector3(44.0f, 17.7f, 0f), ThermalPickup2D.PickupKind.DataCore, 1f);
        CreateSectorPickup(worldPropsRoot.transform, "DataCore_EastRooftop", new Vector3(199.0f, 19.7f, 0f), ThermalPickup2D.PickupKind.DataCore, 1f);
        CreateSectorPickup(worldPropsRoot.transform, "Coolant_WestTerrace", new Vector3(-41.0f, 15.7f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 35f);
        CreateSectorPickup(worldPropsRoot.transform, "Coolant_EastBoulevard", new Vector3(171.0f, 2.2f, 0f), ThermalPickup2D.PickupKind.CoolantHeal, 40f);
        CreateSectorBarrel(worldPropsRoot.transform, "ThermalBarrel_EastAssault", new Vector3(165.0f, 0.0f, 0f));

        CreateSectorWorldSign(worldPropsRoot.transform, "Sign_EntradaPlaza", new Vector3(55.5f, 6.2f, 0f), "◄ FORJA / SUBESTACIÓN   |   PLAZA CENTRAL ▸");
        CreateSectorWorldSign(worldPropsRoot.transform, "Sign_DobleRutaEste", new Vector3(145.5f, 5.8f, 0f), "▲ RUTA ALTA [F] GANCHO\n▸ RUTA BAJA COMBATE DIRECTO");
        CreateSectorWorldSign(worldPropsRoot.transform, "Sign_ExtraccionEste", new Vector3(222.0f, 10.4f, 0f), "TERMINAL DE EXTRACCIÓN\nSECTOR 03 [E]");

        // 14. NPC_Kael.prefab activo en el inicio abierto con cielo despejado arriba
        InstantiateSectorKael(
            worldPropsRoot.transform,
            new Vector3(12.0f, 5.12f, 0f),
            kaelPortraitSprite,
            "Kael - Enlace de Virtropolis",
            new[]
            {
                "Cielo despejado, Vesper. Desde aquí tienes vía libre hacia la subestación oeste o hacia la Plaza Central.",
                "Justo adelante tienes un anclaje magnético [F] para subir a las pasarelas altas y la Forja Térmica a nivel de calle.",
                "Cuando entres al centro de la Plaza activaremos el enlace para abrir la compuerta energética del corredor este."
            });

        // 15. Guardias opcionales (Enemy_Cibersec.prefab) bien distribuidos en subestación y doble ruta este
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupWest_Ground", new Vector3(-56.0f, 5.15f, 0f), 5.0f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupWest_High", new Vector3(-66.0f, 25.65f, 0f), 3.5f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupEast_LowA", new Vector3(158.0f, 5.15f, 0f), 5.0f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupEast_LowB", new Vector3(184.0f, 5.15f, 0f), 5.0f, false);
        InstantiateSectorGuard(enemiesRoot.transform, "GuardGroupEast_HighRoute", new Vector3(191.5f, 22.65f, 0f), 3.5f, false);

        // 16. Terminal de Extracción (AdvancedExtractionTerminal2D) en la explanada final este
        GameObject extractionObj = new GameObject("AdvancedExtractionTerminal_Sector03");
        extractionObj.transform.SetParent(worldPropsRoot.transform, false);
        extractionObj.transform.position = new Vector3(222.0f, 2.2f, 0f);
        AdvancedExtractionTerminal2D extractionTerminal = extractionObj.AddComponent<AdvancedExtractionTerminal2D>();
        extractionTerminal.SetRequiredGuardians(System.Array.Empty<GameObject>());
        extractionTerminal.SetOverloadLights(new[] { plazaSpotEastGate, extractionSpotA, extractionSpotB });
        ConfigureExtractionTerminalForSector03(extractionTerminal, director);

        // 17. Cortometraje integrado en Plaza Central (Trigger 100% invisible en juego + apertura en vivo de compuerta)
        Transform keyPoint1 = CreateMarker(landmarksRoot.transform, "PuntoClave_01_TorreForja", new Vector3(38.0f, 9.5f, 0f));
        Transform keyPoint2 = CreateMarker(landmarksRoot.transform, "PuntoClave_02_NucleoPlaza", new Vector3(94.0f, 10.2f, 0f));
        Transform keyPoint3 = CreateMarker(landmarksRoot.transform, "PuntoClave_03_CompuertaRutaEste", new Vector3(137.0f, 8.2f, 0f));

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

        // Guardar escena y asegurar orden exacto en Build Settings (0: 02_LasCalderas, 1: 03_Virtropolis_SectorAbierto)
        bool saved = EditorSceneManager.SaveScene(newScene, Sector03ScenePath);
        EnsureOrderedDemoBuildSettings();
        AssetDatabase.SaveAssets();

        Selection.activeGameObject = playerObj;
        Debug.Log(saved
            ? $"[ThermalRust] Escena '{Sector03ScenePath}' rediseñada con cielo abierto, 3 zonas escalonadas sin colisionadores superpuestos, trigger invisible y compuerta energética compacta."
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

    private static void EnsureSinglePostProcessInScene(GameObject systemsRoot)
    {
        ThermalPostProcess2D[] existing = Object.FindObjectsByType<ThermalPostProcess2D>(FindObjectsSortMode.None);
        if (existing == null || existing.Length == 0)
        {
            Undo.AddComponent<ThermalPostProcess2D>(systemsRoot);
            return;
        }

        for (int i = 1; i < existing.Length; i++)
        {
            if (existing[i] != null)
            {
                Undo.DestroyObjectImmediate(existing[i]);
            }
        }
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
        SkylineSilhouette,
        EnergyField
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
                else if (kind == TileVisualKind.EnergyField)
                {
                    float centerDist = Mathf.Abs((x - 15.5f) / 15.5f);
                    bool scanline = (y % 4) == 0;
                    float core = Mathf.Clamp01(1.15f - centerDist * 0.9f);
                    float alpha = scanline ? 0.58f : 0.84f;
                    c = new Color(1f, core * 0.85f, core * 0.85f, alpha);
                }
                else
                {
                    // Silueta urbana suave de fondo con ventanillas tenues (nunca confundible con plataformas)
                    bool windowLit = (x >= 4 && x <= size - 5) && (y >= 4 && y <= size - 6) && (x % 6 >= 2 && x % 6 <= 3) && (y % 7 >= 2 && y % 7 <= 4);
                    c = windowLit
                        ? new Color(0.34f, 0.52f, 0.74f, 0.85f)
                        : new Color(0.18f, 0.22f, 0.32f, 0.92f);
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

    private static GameObject CreateSolidGroundDeck(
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
        sr.color = new Color(0.27f, 0.32f, 0.40f, 1f);
        sr.sortingOrder = -2;

        obj.AddComponent<BoxCollider2D>();
        return obj;
    }

    private static GameObject CreateOneWayElevatedPlatform(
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
        sr.color = sprite != null && sprite.name.Contains("Hazard")
            ? Color.white
            : new Color(0.31f, 0.37f, 0.46f, 1f);
        sr.sortingOrder = -1;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.usedByEffector = true;

        PlatformEffector2D effector = obj.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.useOneWayGrouping = true;
        effector.surfaceArc = 165f;
        effector.useSideFriction = false;
        effector.useSideBounce = false;

        return obj;
    }

    private static void CreateVisualDeckTrim(
        Transform parent,
        string objName,
        float minX,
        float maxX,
        float topY,
        float height,
        Sprite stripeSprite,
        Material litMat)
    {
        float width = Mathf.Max(0.5f, maxX - minX);
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        obj.transform.position = new Vector3((minX + maxX) * 0.5f, topY - height * 0.5f, 0f);
        obj.transform.localScale = new Vector3(width, height, 1f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = stripeSprite;
        if (litMat != null) sr.sharedMaterial = litMat;
        sr.color = Color.white;
        sr.sortingOrder = -1;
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
        return CreateSolidGroundDeck(parent, objName, minX, maxX, topY, Mathf.Max(1f, topY - bottomY), groundLayer, sprite, litMat);
    }

    private static GameObject CreateCompactEnergyExtractionGate(
        Transform levelParent,
        Transform decorParent,
        string gateName,
        float gateX,
        float walkwayTopY,
        float gateClearHeight,
        int groundLayer,
        Sprite steelSprite,
        Sprite stripeSprite,
        Sprite energySprite,
        Material litMat,
        out Light2D indicatorLight)
    {
        // Marco decorativo compacto acorde a la pasarela (sin BoxCollider2D para jamás bloquear el paso ni el cielo)
        GameObject frameRoot = new GameObject("Marco_CompuertaExtraccion");
        frameRoot.transform.SetParent(decorParent, false);
        frameRoot.transform.position = new Vector3(gateX, walkwayTopY, 0f);

        CreateDecorPart(frameRoot.transform, "SocketFloorPad", steelSprite, litMat, new Vector3(0f, 0.18f, 0f), new Vector3(4.4f, 0.36f, 1f), new Color(0.16f, 0.20f, 0.27f, 1f), -4);
        CreateDecorPart(frameRoot.transform, "EmitterPost_West", steelSprite, litMat, new Vector3(-1.65f, gateClearHeight * 0.5f, 0f), new Vector3(0.55f, gateClearHeight, 1f), new Color(0.14f, 0.17f, 0.23f, 0.92f), -6);
        CreateDecorPart(frameRoot.transform, "EmitterPost_East", steelSprite, litMat, new Vector3(1.65f, gateClearHeight * 0.5f, 0f), new Vector3(0.55f, gateClearHeight, 1f), new Color(0.14f, 0.17f, 0.23f, 0.92f), -6);
        CreateDecorPart(frameRoot.transform, "CompactHeaderArch", stripeSprite, litMat, new Vector3(0f, gateClearHeight + 0.42f, 0f), new Vector3(4.3f, 0.84f, 1f), new Color(0.82f, 0.85f, 0.90f, 1f), -5);

        GameObject lightObj = new GameObject("GateStatusLight2D");
        lightObj.transform.SetParent(frameRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, gateClearHeight + 0.42f, 0f);
        indicatorLight = lightObj.AddComponent<Light2D>();
        indicatorLight.lightType = Light2D.LightType.Point;
        indicatorLight.pointLightOuterRadius = 10.5f;
        indicatorLight.intensity = 2.15f;
        indicatorLight.color = new Color(1f, 0.20f, 0.16f, 1f);

        // Barrera energética retráctil: al abrirse al final del cortometraje desactiva colisionador, baja al zócalo y se oculta
        GameObject gate = new GameObject(gateName);
        gate.transform.SetParent(levelParent, false);
        gate.layer = groundLayer;
        gate.transform.position = new Vector3(gateX, walkwayTopY + gateClearHeight * 0.5f, 0f);

        CreateDecorPart(gate.transform, "EnergyShieldField", energySprite, litMat, Vector3.zero, new Vector3(1.45f, gateClearHeight, 1f), new Color(1f, 0.26f, 0.18f, 0.78f), 1);
        CreateDecorPart(gate.transform, "EnergyShieldCore", energySprite, litMat, Vector3.zero, new Vector3(0.42f, gateClearHeight, 1f), new Color(1f, 0.76f, 0.38f, 0.92f), 2);

        BoxCollider2D col = gate.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1.45f, gateClearHeight);

        return gate;
    }

    private static void CreateDecorPart(
        Transform parent,
        string name,
        Sprite sprite,
        Material litMat,
        Vector3 localPos,
        Vector3 localScale,
        Color color,
        int sortingOrder)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;

        SpriteRenderer sr = part.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (litMat != null) sr.sharedMaterial = litMat;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
    }

    private static void BuildOpenSkyHorizonBackdrop(
        Transform backdropRoot,
        Sprite skylineSprite,
        Material litMat)
    {
        // Siluetas urbanas lejanas espaciadas bajo cielo abierto (sin BoxCollider2D, orden -36..-28 y tonos suaves/oscuros)
        Vector4[] distantTowers =
        {
            // xCenter, bottomY, width, height
            new Vector4(-68f, -4f, 18f, 19f),
            new Vector4(-44f, -4f, 14f, 14f),
            new Vector4(-12f, -4f, 20f, 13f),
            new Vector4( 24f, -4f, 16f, 16f),
            new Vector4( 72f, -4f, 18f, 15f),
            new Vector4( 94f, -4f, 12f, 21f), // Aguja holográfica lejana tras el centro de la Plaza
            new Vector4(116f, -4f, 17f, 14f),
            new Vector4(162f, -4f, 19f, 15f),
            new Vector4(194f, -4f, 16f, 18f),
            new Vector4(224f, -4f, 18f, 15f)
        };

        Color farTint = new Color(0.11f, 0.15f, 0.24f, 0.34f);
        Color midTint = new Color(0.13f, 0.18f, 0.28f, 0.42f);

        for (int i = 0; i < distantTowers.Length; i++)
        {
            Vector4 t = distantTowers[i];
            bool even = (i % 2) == 0;
            CreateDecorPart(
                backdropRoot,
                $"BgSkylineVista_{i + 1:00}",
                skylineSprite,
                litMat,
                new Vector3(t.x, t.y + t.w * 0.5f, 0f),
                new Vector3(t.z, t.w, 1f),
                even ? farTint : midTint,
                even ? -36 : -33);
        }

        // Soportes delgados decorativos bajo terrazas elevadas (capa de fondo -28, muy suaves y sin colisionador)
        Color subtleStrutColor = new Color(0.09f, 0.12f, 0.18f, 0.36f);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_WestMid", -47f, 0f, 12.4f, 0.75f, skylineSprite, litMat, subtleStrutColor);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_WestHigh", -68f, 0f, 19.3f, 0.85f, skylineSprite, litMat, subtleStrutColor);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_ForgeLookout", 46f, 0f, 14.3f, 0.75f, skylineSprite, litMat, subtleStrutColor);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_PlazaWest", 66f, 2.2f, 15.6f, 0.75f, skylineSprite, litMat, subtleStrutColor);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_PlazaEast", 122f, 2.2f, 15.6f, 0.75f, skylineSprite, litMat, subtleStrutColor);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_EastHighA", 164f, 0f, 14.6f, 0.75f, skylineSprite, litMat, subtleStrutColor);
        CreateBackgroundSupportStrut(backdropRoot, "BgStrut_EastHighB", 198f, 0f, 16.3f, 0.75f, skylineSprite, litMat, subtleStrutColor);
    }

    private static void CreateBackgroundSupportStrut(
        Transform parent,
        string name,
        float x,
        float bottomY,
        float topY,
        float width,
        Sprite sprite,
        Material litMat,
        Color color)
    {
        float h = Mathf.Max(1f, topY - bottomY);
        CreateDecorPart(parent, name, sprite, litMat, new Vector3(x, bottomY + h * 0.5f, 0f), new Vector3(width, h, 1f), color, -28);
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
        light2D.pointLightInnerRadius = 2.4f;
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
        statsSo.FindProperty("initialObjectiveText").stringValue = "HABLA CON KAEL O EXPLORA HACIA LA PLAZA CENTRAL";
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
        camObj.transform.position = new Vector3(playerTransform.position.x, playerTransform.position.y + 2.8f, -10f);

        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 14.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.042f, 0.058f, 0.096f, 1f);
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
        followSo.FindProperty("baseOffset").vector3Value = new Vector3(0f, 2.8f, -10f);
        followSo.FindProperty("lookAheadX").floatValue = 2.8f;
        followSo.FindProperty("smoothTime").floatValue = 0.16f;
        followSo.FindProperty("clampY").boolValue = true;
        followSo.FindProperty("minY").floatValue = -6f;
        followSo.FindProperty("maxY").floatValue = 34f;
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
        so.FindProperty("defaultObjectiveLabel").stringValue = "HABLA CON KAEL O EXPLORA HACIA LA PLAZA CENTRAL";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigurePauseMenuForSector03(TacticalPauseMenu2D pauseMenu)
    {
        SerializedObject so = new SerializedObject(pauseMenu);
        so.FindProperty("sectorDisplayTitle").stringValue = "SECTOR 03: VIRTROPOLIS — SECTOR ABIERTO";
        SerializedProperty warps = so.FindProperty("warpPoints");
        warps.arraySize = 4;

        SetWarpPointProperty(warps.GetArrayElementAtIndex(0), "Zona Oeste: Inicio Abierto y Kael", new Vector3(-4.0f, 5.2f, 0f), "HABLA CON KAEL O EXPLORA HACIA LA PLAZA CENTRAL");
        SetWarpPointProperty(warps.GetArrayElementAtIndex(1), "Zona Oeste: Subestación Elevada", new Vector3(-47.0f, 18.8f, 0f), "EXPLORA LAS TERRAZAS Y ANTENAS DEL OESTE");
        SetWarpPointProperty(warps.GetArrayElementAtIndex(2), "Zona Central: Plaza del Cortometraje", new Vector3(76.0f, 7.4f, 0f), "AVANZA AL CENTRO DE LA PLAZA PARA INICIAR ENLACE");
        SetWarpPointProperty(warps.GetArrayElementAtIndex(3), "Zona Este: Explanada de Extracción", new Vector3(212.0f, 7.4f, 0f), "ACTIVA LA TERMINAL DE EXTRACCIÓN [E]");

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

    private static void CreateSectorBarrel(Transform parent, string name, Vector3 floorPos)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.position = floorPos;
        obj.AddComponent<BoxCollider2D>();
        obj.AddComponent<ThermalBarrel2D>();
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
        // Paso 1: Trigger 100% invisible en juego (sin SpriteRenderer, solo BoxCollider2D Is Trigger = true + gizmo discreto en Editor)
        GameObject step1Obj = new GameObject("LevelTrigger_Cortometraje_01_Torre");
        step1Obj.transform.SetParent(parent, false);
        step1Obj.transform.position = new Vector3(92.0f, 11.0f, 0f);
        BoxCollider2D col1 = step1Obj.AddComponent<BoxCollider2D>();
        col1.isTrigger = true;
        col1.size = new Vector2(7.0f, 17.5f);
        LevelEventTrigger2D trig1 = step1Obj.AddComponent<LevelEventTrigger2D>();

        // Paso 2: Sub-etapa encadenada sin presencia visual en la plaza
        GameObject step2Obj = new GameObject("LevelTrigger_Cortometraje_02_NucleoPlaza");
        step2Obj.transform.SetParent(parent, false);
        step2Obj.transform.position = new Vector3(92.0f, -14.0f, 0f);
        BoxCollider2D col2 = step2Obj.AddComponent<BoxCollider2D>();
        col2.isTrigger = true;
        col2.enabled = false;
        col2.size = new Vector2(0.5f, 0.5f);
        LevelEventTrigger2D trig2 = step2Obj.AddComponent<LevelEventTrigger2D>();

        // Paso 3: Sub-etapa final enfocando directamente Compuerta_RutaExtraccion mientras se desbloquea y retrae
        GameObject step3Obj = new GameObject("LevelTrigger_Cortometraje_03_Extraccion");
        step3Obj.transform.SetParent(parent, false);
        step3Obj.transform.position = new Vector3(94.0f, -14.0f, 0f);
        BoxCollider2D col3 = step3Obj.AddComponent<BoxCollider2D>();
        col3.isTrigger = true;
        col3.enabled = false;
        col3.size = new Vector2(0.5f, 0.5f);
        LevelEventTrigger2D trig3 = step3Obj.AddComponent<LevelEventTrigger2D>();

        ConfigureCutsceneTriggerStep(
            trig1,
            director,
            LevelEventTrigger2D.TriggerChainOrder.LightsThenCutsceneThenEnemiesThenGates,
            new Color(0.20f, 0.92f, 1f, 0.08f),
            waitIfBusy: true,
            new[] { spot1 },
            new Color(1f, 0.48f, 0.12f, 1f),
            3.1f,
            0.55f,
            keyPoint1,
            1.15f,
            0.45f,
            12.8f,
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
            LevelEventTrigger2D.TriggerChainOrder.LightsThenCutsceneThenEnemiesThenGates,
            new Color(0.20f, 0.92f, 1f, 0.0f),
            waitIfBusy: false,
            new[] { spot2A, spot2B },
            new Color(0.20f, 0.92f, 1f, 1f),
            3.25f,
            0.50f,
            keyPoint2,
            1.15f,
            0.45f,
            12.5f,
            returnToPlayer: false,
            showBanner: false,
            "",
            "",
            "",
            "KAEL // ENLACE VIRTROPOLIS",
            kaelPortrait,
            new[]
            {
                "Por eso mantienen bloqueada la salida de esta plaza, Vesper. Desde aquí racionan la red de todo el distrito.",
                "Acabo de puentear el arco energético del extremo este. Observa la compuerta: bajando escudo ahora."
            },
            seamlessKeepState: true,
            openGate: null,
            gateLight: null,
            nextTriggerToInvoke: trig3,
            completionPlayerStats: null,
            completionObjective: null);

        // Paso 3: AllSimultaneous para que la cámara enfoque Compuerta_RutaExtraccion y el jugador vea la barrera retraerse y apagarse en vivo
        ConfigureCutsceneTriggerStep(
            trig3,
            director,
            LevelEventTrigger2D.TriggerChainOrder.AllSimultaneous,
            new Color(0.20f, 0.92f, 1f, 0.0f),
            waitIfBusy: false,
            new[] { spot3, extSpotA, extSpotB },
            new Color(0.22f, 1f, 0.62f, 1f),
            3.35f,
            0.55f,
            keyPoint3,
            1.15f,
            0.65f,
            13.2f,
            returnToPlayer: true,
            showBanner: false,
            "",
            "",
            "",
            "VESPER // TR-07",
            vesperPortrait,
            new[]
            {
                "Compuerta energética desactivada. Tengo vía libre por las pasarelas altas con gancho o por la avenida inferior.",
                "Aseguraré los datos restantes del sector y activaré la Terminal de Extracción."
            },
            seamlessKeepState: false,
            openGate: extractionGate,
            gateLight: gateIndicatorLight,
            nextTriggerToInvoke: null,
            completionPlayerStats: playerStats,
            completionObjective: "COMPUERTA ABIERTA — ELIGE RUTA ALTA [F] O BAJA HACIA EXTRACCIÓN [E]");
    }

    private static void ConfigureCutsceneTriggerStep(
        LevelEventTrigger2D trigger,
        CutsceneDirector2D director,
        LevelEventTrigger2D.TriggerChainOrder chainOrder,
        Color editorGizmoColor,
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
        so.FindProperty("chainOrder").enumValueIndex = (int)chainOrder;
        so.FindProperty("gizmoColor").colorValue = editorGizmoColor;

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
            gateProp.FindPropertyRelative("gateName").stringValue = "Compuerta Energetica Ruta Extraccion";
            gateProp.FindPropertyRelative("gateObject").objectReferenceValue = openGate;
            gateProp.FindPropertyRelative("operation").enumValueIndex = (int)LevelEventTrigger2D.GateOperation.SlideOpen;
            gateProp.FindPropertyRelative("slideOffset").vector3Value = new Vector3(0f, -11.8f, 0f);
            gateProp.FindPropertyRelative("slideDuration").floatValue = 1.05f;
            gateProp.FindPropertyRelative("delayBeforeGate").floatValue = 0.70f;
            gateProp.FindPropertyRelative("disableCollidersOnOpen").boolValue = true;
            gateProp.FindPropertyRelative("deactivateObjectAfterSlideOpen").boolValue = true;
            SerializedProperty indLights = gateProp.FindPropertyRelative("gateIndicatorLights");
            indLights.arraySize = gateLight != null ? 1 : 0;
            if (gateLight != null) indLights.GetArrayElementAtIndex(0).objectReferenceValue = gateLight;
            gateProp.FindPropertyRelative("gateIndicatorTargetColor").colorValue = new Color(0.20f, 1f, 0.58f, 1f);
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
        so.FindProperty("cameraMinY").floatValue = -6f;
        so.FindProperty("cameraMaxY").floatValue = 34f;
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

    private static void EnsureOrderedDemoBuildSettings()
    {
        List<EditorBuildSettingsScene> ordered = new List<EditorBuildSettingsScene>();
        if (File.Exists(Sector02ScenePath))
        {
            ordered.Add(new EditorBuildSettingsScene(Sector02ScenePath, true));
        }
        if (File.Exists(Sector03ScenePath))
        {
            ordered.Add(new EditorBuildSettingsScene(Sector03ScenePath, true));
        }

        EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
        for (int i = 0; i < existing.Length; i++)
        {
            string p = existing[i].path;
            if (p == Sector02ScenePath || p == Sector03ScenePath) continue;
            ordered.Add(existing[i]);
        }

        bool needsUpdate = existing.Length != ordered.Count;
        if (!needsUpdate)
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                if (existing[i].path != ordered[i].path || existing[i].enabled != ordered[i].enabled)
                {
                    needsUpdate = true;
                    break;
                }
            }
        }

        if (needsUpdate)
        {
            EditorBuildSettings.scenes = ordered.ToArray();
        }
    }
}
#endif
