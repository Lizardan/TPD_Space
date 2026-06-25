using System.Reflection;
using TPD.Space.Core;
using TPD.Space.Core.Networking;
using TPD.Space.Gameplay.Camera;
using TPD.Space.Gameplay.Networking;
using TPD.Space.Gameplay.Player;
using TPD.Space.Gameplay.Ship;
using TPD.Space.UI.Controllers;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace TPD.Space.Editor
{
    public static class SpaceStationSetupEditor
    {
        private const string StationPath = "Assets/Game/Scenes/Levels/SpaceStation.unity";
        private const string GamePath = "Assets/Game/Scenes/Levels/Game.unity";
        private const string PrefabPath = "Assets/Game/Prefabs/Characters/PlayerCube.prefab";
        private const string PanelSettingsPath = "Assets/Game/Settings/UI/HudPanelSettings.asset";
        private const string StationHudUxml = "Assets/Game/UI/Runtime/UXML/StationHud.uxml";
        private const string StationHudUss = "Assets/Game/UI/Runtime/USS/StationHud.uss";
        private const string FlightHudUxml = "Assets/Game/UI/Runtime/UXML/FlightHud.uxml";

        [MenuItem("TPD/Setup Space Station Scenes")]
        public static void SetupAll()
        {
            var prefab = CreateOrUpdatePlayerPrefab();
            RegisterNetworkPrefab(prefab);
            BuildSpaceStationScene(prefab);
            BuildGameScene();
            UpdateBootstrap();
            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[TPD] Space station scenes setup complete.");
        }

        private static GameObject CreateOrUpdatePlayerPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject player;

            if (existing != null)
            {
                player = PrefabUtility.LoadPrefabContents(PrefabPath);
            }
            else
            {
                player = GameObject.CreatePrimitive(PrimitiveType.Cube);
            }

            ConfigurePlayerPrefab(player);
            var prefab = PrefabUtility.SaveAsPrefabAsset(player, PrefabPath);

            if (existing != null)
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
            else
            {
                Object.DestroyImmediate(player);
            }

            return prefab;
        }

        private static GameObject ConfigurePlayerPrefab(GameObject player)
        {
            player.name = "PlayerCube";
            player.transform.localScale = new Vector3(0.8f, 1.2f, 0.8f);

            if (player.GetComponent<BoxCollider>() is { } boxCollider)
            {
                Object.DestroyImmediate(boxCollider, true);
            }

            var capsule = player.GetComponent<CapsuleCollider>() ?? player.AddComponent<CapsuleCollider>();
            capsule.height = 1.2f;
            capsule.radius = 0.4f;
            capsule.center = new Vector3(0f, 0.6f, 0f);

            var rb = player.GetComponent<Rigidbody>() ?? player.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            if (!player.TryGetComponent<NetworkObject>(out _))
            {
                player.AddComponent<NetworkObject>();
            }

            if (!player.TryGetComponent<NetworkTransform>(out _))
            {
                player.AddComponent<NetworkTransform>();
            }

            var move = player.GetComponent<ClickToMoveController>() ?? player.AddComponent<ClickToMoveController>();
            var controller = player.GetComponent<NetworkPlayerController>() ?? player.AddComponent<NetworkPlayerController>();

            var soMove = new SerializedObject(move);
            soMove.FindProperty("_groundMask").intValue = 1 << LayerMask.NameToLayer("Ground");
            soMove.ApplyModifiedPropertiesWithoutUndo();

            var soPlayer = new SerializedObject(controller);
            soPlayer.FindProperty("_renderer").objectReferenceValue = player.GetComponent<Renderer>();
            soPlayer.ApplyModifiedPropertiesWithoutUndo();

            return player;
        }

        private static void RegisterNetworkPrefab(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (list == null || list.Contains(prefab))
            {
                return;
            }

            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
        }

        private static void BuildSpaceStationScene(GameObject playerPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateDirectionalLight();

            var level = new GameObject("--- LEVEL ---");
            var build = StationModularBuilder.BuildLevel(level.transform);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.02f, 0.05f, 0.1f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<TopDownCameraController>();
            cameraGo.transform.position = new Vector3(0f, 18f, -8f);

            var systems = new GameObject("--- SYSTEMS ---");
            var netRoot = new GameObject("StationNetworking");
            netRoot.transform.SetParent(systems.transform);
            netRoot.AddComponent<NetworkObject>();
            var session = netRoot.AddComponent<StationSessionManager>();
            var boarding = netRoot.AddComponent<ShipBoardingManager>();
            var loader = netRoot.AddComponent<NetworkPassengerLoader>();

            var spawnTransforms = build.PlayerSpawns;

            WireSessionManager(session, playerPrefab, spawnTransforms);
            WireBoardingManager(boarding, build.ShipInteriorRoot, build.StationRoot, build.DockSpawn, build.InteriorSpawn);
            WirePassengerLoader(loader, playerPrefab, build.GameSpawnPoints);

            CreateStationUi();

            EditorSceneManager.SaveScene(scene, StationPath);
            scene = EditorSceneManager.OpenScene(StationPath, OpenSceneMode.Single);
            RegenerateNetworkObjectHashes();
            EditorSceneManager.SaveScene(scene, StationPath);
        }

        private static void BuildGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateDirectionalLight();

            var level = new GameObject("--- LEVEL ---");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "FlightDeck";
            floor.transform.SetParent(level.transform);
            floor.transform.localScale = new Vector3(40f, 0.2f, 40f);
            floor.transform.position = new Vector3(0f, -0.1f, 0f);
            floor.layer = LayerMask.NameToLayer("Ground");

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<Camera>().backgroundColor = new Color(0.01f, 0.02f, 0.06f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<TopDownCameraController>();
            cameraGo.transform.position = new Vector3(0f, 18f, -8f);

            var systems = new GameObject("--- SYSTEMS ---");
            var netRoot = new GameObject("GameNetworking");
            netRoot.transform.SetParent(systems.transform);
            netRoot.AddComponent<NetworkObject>();
            netRoot.AddComponent<GameSessionManager>();

            CreateFlightUi();

            EditorSceneManager.SaveScene(scene, GamePath);
            scene = EditorSceneManager.OpenScene(GamePath, OpenSceneMode.Single);
            RegenerateNetworkObjectHashes();
            EditorSceneManager.SaveScene(scene, GamePath);
        }

        private static void DestroyLevelGeometry(Transform level)
        {
            for (var i = level.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(level.GetChild(i).gameObject);
            }
        }

        private static void RewireExistingSystems(StationModularBuilder.BuildResult build)
        {
            var session = Object.FindAnyObjectByType<StationSessionManager>();
            var boarding = Object.FindAnyObjectByType<ShipBoardingManager>();
            var loader = Object.FindAnyObjectByType<NetworkPassengerLoader>();

            if (session != null)
            {
                var so = new SerializedObject(session);
                so.FindProperty("_spawnPoints").arraySize = build.PlayerSpawns.Length;
                for (var i = 0; i < build.PlayerSpawns.Length; i++)
                {
                    so.FindProperty("_spawnPoints").GetArrayElementAtIndex(i).objectReferenceValue = build.PlayerSpawns[i];
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (boarding != null)
            {
                WireBoardingManager(boarding, build.ShipInteriorRoot, build.StationRoot, build.DockSpawn, build.InteriorSpawn);
            }

            if (loader != null && build.GameSpawnPoints != null && session != null)
            {
                var playerPrefab = new SerializedObject(session).FindProperty("_playerPrefab").objectReferenceValue;
                if (playerPrefab != null)
                {
                    var prefabGo = (playerPrefab as NetworkObject)?.gameObject
                        ?? (playerPrefab as Component)?.gameObject;
                    if (prefabGo != null)
                    {
                        WirePassengerLoader(loader, prefabGo, build.GameSpawnPoints);
                    }
                }
            }
        }

        [MenuItem("TPD/Build Modular Space Station")]
        public static void BuildModularSpaceStation()
        {
            var scene = EditorSceneManager.OpenScene(StationPath, OpenSceneMode.Single);
            var level = GameObject.Find("--- LEVEL ---")?.transform;
            if (level == null)
            {
                level = new GameObject("--- LEVEL ---").transform;
            }

            DestroyLevelGeometry(level);
            var build = StationModularBuilder.BuildLevel(level);
            RewireExistingSystems(build);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TPD] Modular space station built.");
        }

        public static void CreateTriggerZone(Transform parent, string name, Vector3 position, Vector3 size,
            ShipZoneTrigger.ZoneType zoneType, bool localSpace = false)
        {
            var zone = new GameObject(name);
            zone.transform.SetParent(parent);
            if (localSpace)
            {
                zone.transform.localPosition = position;
            }
            else
            {
                zone.transform.position = position;
            }

            var collider = zone.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = size;
            var trigger = zone.AddComponent<ShipZoneTrigger>();
            var so = new SerializedObject(trigger);
            so.FindProperty("_zoneType").enumValueIndex = (int)zoneType;
            so.ApplyModifiedPropertiesWithoutUndo();

            var marker = zone.AddComponent<TransitionZoneMarker>();
            marker.ConfigureFromTriggerSize(size);
        }

        private static void WireSessionManager(StationSessionManager session, GameObject prefab, Transform[] spawns)
        {
            var so = new SerializedObject(session);
            so.FindProperty("_playerPrefab").objectReferenceValue = prefab.GetComponent<NetworkObject>();
            so.FindProperty("_spawnPoints").arraySize = spawns.Length;
            for (var i = 0; i < spawns.Length; i++)
            {
                so.FindProperty("_spawnPoints").GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireBoardingManager(
            ShipBoardingManager boarding,
            Transform interiorRoot,
            Transform stationRoot,
            Transform dockSpawn,
            Transform interiorSpawn)
        {
            var so = new SerializedObject(boarding);
            so.FindProperty("_shipInteriorSpawn").objectReferenceValue = interiorSpawn;
            so.FindProperty("_stationDockSpawn").objectReferenceValue = dockSpawn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireBoardingManager(ShipBoardingManager boarding, Transform interiorRoot, Transform station)
        {
            WireBoardingManager(
                boarding,
                interiorRoot,
                station,
                station.Find("Hangar/DockSpawn") ?? station.Find("DockSpawn"),
                interiorRoot.Find("InteriorSpawn"));
        }

        private static void WirePassengerLoader(NetworkPassengerLoader loader, GameObject prefab, Transform gameSpawns)
        {
            var so = new SerializedObject(loader);
            so.FindProperty("_playerPrefab").objectReferenceValue = prefab.GetComponent<NetworkObject>();
            so.FindProperty("_gameSpawnPoints").arraySize = 2;
            for (var i = 0; i < 2; i++)
            {
                so.FindProperty("_gameSpawnPoints").GetArrayElementAtIndex(i).objectReferenceValue = gameSpawns.GetChild(i);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateStationUi()
        {
            var uiGo = new GameObject("StationUI");
            uiGo.AddComponent<UIDocument>();
            var hud = uiGo.AddComponent<StationHudController>();
            var so = new SerializedObject(hud);
            so.FindProperty("_panelSettings").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            so.FindProperty("_layout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(StationHudUxml);
            so.FindProperty("_stylesheet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StyleSheet>(StationHudUss);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateFlightUi()
        {
            var uiGo = new GameObject("FlightUI");
            uiGo.AddComponent<UIDocument>();
            var hud = uiGo.AddComponent<FlightHudController>();
            var so = new SerializedObject(hud);
            so.FindProperty("_panelSettings").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            so.FindProperty("_layout").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(FlightHudUxml);
            so.FindProperty("_stylesheet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StyleSheet>(StationHudUss);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RegenerateNetworkObjectHashes()
        {
            var onValidate = typeof(NetworkObject).GetMethod(
                "OnValidate",
                BindingFlags.Instance | BindingFlags.NonPublic);

            if (onValidate == null)
            {
                return;
            }

            var networkObjects = Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include);

            foreach (var netObj in networkObjects)
            {
                onValidate.Invoke(netObj, null);
                EditorUtility.SetDirty(netObj);
            }
        }

        private static void CreateDirectionalLight()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void UpdateBootstrap()
        {
            var bootstrap = EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity", OpenSceneMode.Single);
            var networkManager = Object.FindAnyObjectByType<NetworkManager>();
            if (networkManager == null)
            {
                return;
            }

            networkManager.NetworkConfig.AutoSpawnPlayerPrefabClientSide = false;
            networkManager.NetworkConfig.PlayerPrefab = null;
            var ngm = networkManager.GetComponent<NetworkGameManager>();
            if (ngm != null)
            {
                var so = new SerializedObject(ngm);
                var stationScene = so.FindProperty("_stationSceneName");
                if (stationScene != null)
                {
                    stationScene.stringValue = SceneNames.SpaceStation;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.SaveScene(bootstrap);
        }

        private static void UpdateBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Game/Scenes/Bootstrap.unity", true),
                new EditorBuildSettingsScene("Assets/Game/Scenes/Menus/MenuMain.unity", true),
                new EditorBuildSettingsScene(StationPath, true),
                new EditorBuildSettingsScene(GamePath, true)
            };
        }
    }
}
