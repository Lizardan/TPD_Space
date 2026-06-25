using System.Collections.Generic;
using TPD.Space.Gameplay.Ship;
using UnityEditor;
using UnityEngine;

namespace TPD.Space.Editor
{
    /// <summary>
    /// Builds the SpaceStation level — floor-only pass (Sci Fi Modular Pack).
    /// </summary>
    public static class StationModularBuilder
    {
        private const string PackRoot = "Assets/Sci Fi Modular Pack/Prefabs";
        private const float GridEpsilon = 0.001f;

        private static int s_groundLayer = -1;
        private static readonly Dictionary<string, TileFootprint> s_footprintCache = new();

        public readonly struct BuildResult
        {
            public BuildResult(
                Transform stationRoot,
                Transform shipInteriorRoot,
                Transform[] playerSpawns,
                Transform dockSpawn,
                Transform interiorSpawn,
                Transform gameSpawnPoints)
            {
                StationRoot = stationRoot;
                ShipInteriorRoot = shipInteriorRoot;
                PlayerSpawns = playerSpawns;
                DockSpawn = dockSpawn;
                InteriorSpawn = interiorSpawn;
                GameSpawnPoints = gameSpawnPoints;
            }

            public Transform StationRoot { get; }
            public Transform ShipInteriorRoot { get; }
            public Transform[] PlayerSpawns { get; }
            public Transform DockSpawn { get; }
            public Transform InteriorSpawn { get; }
            public Transform GameSpawnPoints { get; }
        }

        private readonly struct RoomBounds
        {
            public RoomBounds(float centerX, float centerZ, float width, float depth)
            {
                CenterX = centerX;
                CenterZ = centerZ;
                Width = width;
                Depth = depth;
            }

            public float CenterX { get; }
            public float CenterZ { get; }
            public float Width { get; }
            public float Depth { get; }
            public float MinX => CenterX - Width * 0.5f;
            public float MaxX => CenterX + Width * 0.5f;
            public float MinZ => CenterZ - Depth * 0.5f;
            public float MaxZ => CenterZ + Depth * 0.5f;
        }

        private readonly struct TileFootprint
        {
            public TileFootprint(Vector3 boundsMinAtOrigin, Vector3 size)
            {
                BoundsMinAtOrigin = boundsMinAtOrigin;
                Size = size;
            }

            public Vector3 BoundsMinAtOrigin { get; }
            public Vector3 Size { get; }
            public float SizeX => Size.x;
            public float SizeZ => Size.z;
        }

        private sealed class FloorTilePlacer
        {
            private readonly HashSet<(int X, int Z)> _occupied = new();
            private readonly string _primaryPath;
            private readonly string _accentPath;
            private readonly TileFootprint _primary;
            private readonly TileFootprint _accent;
            private readonly bool _canAlternate;
            private readonly float _stepX;
            private readonly float _stepZ;

            public FloorTilePlacer(string primaryPath, string accentPath)
            {
                _primaryPath = primaryPath;
                _accentPath = accentPath;
                _primary = GetTileFootprint(primaryPath);
                _accent = GetTileFootprint(accentPath);
                _canAlternate = FootprintsMatch(_primary, _accent) && primaryPath != accentPath;
                _stepX = _canAlternate ? Mathf.Max(_primary.SizeX, _accent.SizeX) : _primary.SizeX;
                _stepZ = _canAlternate ? Mathf.Max(_primary.SizeZ, _accent.SizeZ) : _primary.SizeZ;
            }

            public void Fill(Transform parent, RoomBounds room)
            {
                if (_stepX <= 0.01f || _stepZ <= 0.01f)
                {
                    Debug.LogError("[StationModularBuilder] Invalid floor tile footprint.");
                    return;
                }

                var startX = SnapDown(room.MinX, _stepX);
                var startZ = SnapDown(room.MinZ, _stepZ);

                for (var x = startX; x + _stepX <= room.MaxX + GridEpsilon; x += _stepX)
                {
                    for (var z = startZ; z + _stepZ <= room.MaxZ + GridEpsilon; z += _stepZ)
                    {
                        TryPlaceTile(parent, x, z);
                    }
                }
            }

            /// <summary>
            /// North/south gap: corridorWidth across X, full hall→room distance along Z.
            /// </summary>
            public RoomBounds CreateNorthSouthConnector(float hallEdgeZ, float roomEdgeZ, float corridorWidth)
            {
                var minZ = Mathf.Min(hallEdgeZ, roomEdgeZ);
                var maxZ = Mathf.Max(hallEdgeZ, roomEdgeZ);
                return new RoomBounds(
                    0f,
                    (minZ + maxZ) * 0.5f,
                    corridorWidth,
                    maxZ - minZ);
            }

            /// <summary>
            /// Fills the open gap between hall and room along Z (handles non-multiple-of-tile gaps).
            /// </summary>
            public void FillNorthSouthGap(Transform parent, RoomBounds connector, float hallEdgeZ, float roomEdgeZ)
            {
                if (_stepX <= 0.01f || _stepZ <= 0.01f)
                {
                    Debug.LogError("[StationModularBuilder] Invalid floor tile footprint.");
                    return;
                }

                var gapMinX = connector.MinX;
                var gapMaxX = connector.MaxX;
                var gapMinZ = Mathf.Min(hallEdgeZ, roomEdgeZ);
                var gapMaxZ = Mathf.Max(hallEdgeZ, roomEdgeZ);
                var startX = SnapDown(gapMinX, _stepX);
                var startZ = SnapDown(gapMinZ, _stepZ);

                for (var x = startX; x < gapMaxX + GridEpsilon; x += _stepX)
                {
                    var tileMinX = x;
                    var tileMaxX = x + _stepX;
                    if (tileMaxX <= gapMinX + GridEpsilon || tileMinX >= gapMaxX - GridEpsilon)
                    {
                        continue;
                    }

                    for (var z = startZ; z < gapMaxZ + GridEpsilon; z += _stepZ)
                    {
                        var tileMinZ = z;
                        var tileMaxZ = z + _stepZ;
                        if (tileMaxZ <= gapMinZ + GridEpsilon || tileMinZ >= gapMaxZ - GridEpsilon)
                        {
                            continue;
                        }

                        TryPlaceTile(parent, x, z);
                    }
                }
            }

            /// <summary>
            /// East/west gap: one tile wide, corridorWidth across the opening (Z).
            /// </summary>
            public RoomBounds CreateEastWestConnector(float westEdgeX, float eastEdgeX, float corridorWidth)
            {
                return new RoomBounds(
                    (westEdgeX + eastEdgeX) * 0.5f,
                    0f,
                    _stepX,
                    corridorWidth);
            }

            public RoomBounds CreateSingleTileEastOf(float westEdgeX, float corridorWidth)
            {
                return CreateEastWestConnector(westEdgeX, westEdgeX + _stepX, corridorWidth);
            }

            private void TryPlaceTile(Transform parent, float x, float z)
            {
                var cell = (X: CellIndex(x, _stepX), Z: CellIndex(z, _stepZ));
                if (!_occupied.Add(cell))
                {
                    return;
                }

                var useAccent = _canAlternate && (cell.X + cell.Z) % 2 != 0;
                var prefabPath = useAccent ? _accentPath : _primaryPath;
                var targetMin = new Vector3(x, 0f, z);
                var position = targetMin - _primary.BoundsMinAtOrigin;

                PlacePrefab(prefabPath, position, Quaternion.identity, parent, setGroundLayer: true);
            }
        }

        private static class StationLayout
        {
            public const float HallWidth = 12f;
            public const float HallDepth = 9f;
            public const float HallHalfWidth = HallWidth * 0.5f;
            public const float HallHalfDepth = HallDepth * 0.5f;
            public const float CorridorWidth = 3f;

            public static readonly RoomBounds MainHall = new(0f, 0f, HallWidth, HallDepth);
            public static readonly RoomBounds Command = new(0f, 12f, 9f, 6f);
            public static readonly RoomBounds Lounge = new(-12f, 0f, 6f, 6f);
            public static readonly RoomBounds Storage = new(0f, -12f, 9f, 6f);
            public static readonly RoomBounds Hangar = new(15f, 0f, 12f, 12f);
        }

        private static class SciFi
        {
            public const string Floor1 = PackRoot + "/Floor1.prefab";
            public const string Floor2 = PackRoot + "/Floor2.prefab";
        }

        public static BuildResult BuildLevel(Transform levelRoot)
        {
            EnsureGroundLayer();
            s_footprintCache.Clear();

            var station = CreateChild(levelRoot, "Station");
            var shipInterior = CreateChild(levelRoot, "ShipInterior");
            shipInterior.position = new Vector3(0f, 0f, 120f);

            var stationFloors = new FloorTilePlacer(SciFi.Floor2, SciFi.Floor1);

            BuildMainHall(station, stationFloors);
            BuildCorridorsAndRooms(station, stationFloors);
            var hangar = BuildHangar(station, stationFloors);

            var shipFloors = new FloorTilePlacer(SciFi.Floor2, SciFi.Floor1);
            var dockSpawn = hangar.Find("DockSpawn");
            var playerSpawns = CreatePlayerSpawns(station);
            var interiorSpawn = BuildShipInterior(shipInterior, shipFloors);

            return new BuildResult(
                station,
                shipInterior,
                playerSpawns,
                dockSpawn,
                interiorSpawn,
                shipInterior.Find("GameSpawnPoints"));
        }

        private static void BuildMainHall(Transform station, FloorTilePlacer placer)
        {
            var root = CreateChild(station, "MainHall");
            var floor = CreateChild(root, "Floor");

            placer.Fill(floor, StationLayout.MainHall);
            CreateFallbackFloor(floor, new Vector3(0f, 0f, 0f), new Vector3(StationLayout.HallWidth, 0.05f, StationLayout.HallDepth));
        }

        private static void BuildCorridorsAndRooms(Transform station, FloorTilePlacer placer)
        {
            var corridors = CreateChild(station, "Corridors");
            var rooms = CreateChild(station, "Rooms");

            BuildNorthSouthCorridor(
                placer,
                corridors,
                "CorridorNorth",
                StationLayout.HallHalfDepth,
                StationLayout.Command.MinZ);
            BuildNorthSouthCorridor(
                placer,
                corridors,
                "CorridorSouth",
                -StationLayout.HallHalfDepth,
                StationLayout.Storage.MaxZ);

            BuildFloorRoom(placer, rooms, "Command", StationLayout.Command);
            BuildFloorRoom(placer, rooms, "Lounge", StationLayout.Lounge);
            BuildFloorRoom(placer, rooms, "Storage", StationLayout.Storage);
            BuildFloorStrip(
                placer,
                corridors,
                "CorridorWest",
                placer.CreateEastWestConnector(
                    StationLayout.Lounge.MaxX,
                    -StationLayout.HallHalfWidth,
                    StationLayout.CorridorWidth));
            BuildFloorStrip(
                placer,
                corridors,
                "CorridorEast",
                placer.CreateEastWestConnector(
                    StationLayout.HallHalfWidth,
                    StationLayout.Hangar.MinX,
                    StationLayout.CorridorWidth));
        }

        private static Transform BuildHangar(Transform station, FloorTilePlacer placer)
        {
            var hangar = CreateChild(station, "Hangar");
            var floor = CreateChild(hangar, "Floor");

            placer.Fill(floor, StationLayout.Hangar);
            CreateFallbackFloor(
                floor,
                new Vector3(StationLayout.Hangar.CenterX, 0f, StationLayout.Hangar.CenterZ),
                new Vector3(StationLayout.Hangar.Width, 0.05f, StationLayout.Hangar.Depth));

            var dock = CreateChild(hangar, "DockSpawn");
            dock.localPosition = new Vector3(10f, 0.6f, 0f);

            SpaceStationSetupEditor.CreateTriggerZone(
                hangar,
                "ShipPassage",
                new Vector3(18f, 0f, 0f),
                new Vector3(3f, 2.5f, 5f),
                ShipZoneTrigger.ZoneType.BoardShip);

            return hangar;
        }

        private static Transform BuildShipInterior(Transform shipInterior, FloorTilePlacer placer)
        {
            var floor = CreateChild(shipInterior, "Floor");
            var bridge = new RoomBounds(0f, 0f, 6f, 6f);

            BuildFloorRoom(placer, floor, "Bridge", bridge);
            BuildFloorStrip(
                placer,
                floor,
                "EntryCorridor",
                placer.CreateSingleTileEastOf(bridge.MaxX, StationLayout.CorridorWidth));

            var interiorSpawn = CreateChild(shipInterior, "InteriorSpawn");
            interiorSpawn.localPosition = new Vector3(0f, 0.6f, 4f);

            SpaceStationSetupEditor.CreateTriggerZone(
                shipInterior,
                "ExitZone",
                new Vector3(-4.5f, 0f, 0f),
                new Vector3(2f, 2.5f, 4f),
                ShipZoneTrigger.ZoneType.ExitShip,
                localSpace: true);

            var gameSpawns = CreateChild(shipInterior, "GameSpawnPoints");
            for (var i = 0; i < 2; i++)
            {
                var sp = CreateChild(gameSpawns, $"GameSpawn_{i}");
                sp.localPosition = new Vector3(-2f + i * 4f, 0.6f, -3f);
            }

            return interiorSpawn;
        }

        private static Transform[] CreatePlayerSpawns(Transform station)
        {
            var spawns = new Transform[4];
            var positions = new[]
            {
                new Vector3(-3f, 0.6f, 0f),
                new Vector3(-1f, 0.6f, 0f),
                new Vector3(1f, 0.6f, 0f),
                new Vector3(3f, 0.6f, 0f)
            };

            for (var i = 0; i < spawns.Length; i++)
            {
                var sp = CreateChild(station, $"Spawn_{i}");
                sp.localPosition = positions[i];
                spawns[i] = sp;
            }

            return spawns;
        }

        private static void BuildNorthSouthCorridor(
            FloorTilePlacer placer,
            Transform parent,
            string name,
            float hallEdgeZ,
            float roomEdgeZ)
        {
            var bounds = placer.CreateNorthSouthConnector(
                hallEdgeZ,
                roomEdgeZ,
                StationLayout.CorridorWidth);
            var root = CreateChild(parent, name);
            placer.FillNorthSouthGap(root, bounds, hallEdgeZ, roomEdgeZ);
            CreateFallbackFloor(
                root,
                new Vector3(bounds.CenterX, 0f, bounds.CenterZ),
                new Vector3(bounds.Width, 0.05f, bounds.Depth));
        }

        private static void BuildFloorStrip(
            FloorTilePlacer placer,
            Transform parent,
            string name,
            RoomBounds bounds)
        {
            var root = CreateChild(parent, name);
            placer.Fill(root, bounds);
            CreateFallbackFloor(
                root,
                new Vector3(bounds.CenterX, 0f, bounds.CenterZ),
                new Vector3(bounds.Width, 0.05f, bounds.Depth));
        }

        private static void BuildFloorRoom(
            FloorTilePlacer placer,
            Transform parent,
            string name,
            RoomBounds bounds)
        {
            var root = CreateChild(parent, name);
            placer.Fill(root, bounds);
            CreateFallbackFloor(
                root,
                new Vector3(bounds.CenterX, 0f, bounds.CenterZ),
                new Vector3(bounds.Width, 0.05f, bounds.Depth));
        }

        private static float SnapDown(float value, float step)
        {
            return Mathf.Floor(value / step + GridEpsilon) * step;
        }

        private static int CellIndex(float value, float step)
        {
            return Mathf.RoundToInt(value / step);
        }

        private static bool FootprintsMatch(TileFootprint a, TileFootprint b)
        {
            return Mathf.Abs(a.SizeX - b.SizeX) < 0.02f && Mathf.Abs(a.SizeZ - b.SizeZ) < 0.02f;
        }

        private static TileFootprint GetTileFootprint(string assetPath)
        {
            if (s_footprintCache.TryGetValue(assetPath, out var cached))
            {
                return cached;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[StationModularBuilder] Missing prefab: {assetPath}");
                return new TileFootprint(Vector3.zero, Vector3.one);
            }

            var probeRoot = new GameObject("__FloorFootprintProbe__");
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, probeRoot.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                var bounds = CalculateWorldBounds(instance);
                var footprint = new TileFootprint(bounds.min, bounds.size);
                s_footprintCache[assetPath] = footprint;
                return footprint;
            }
            finally
            {
                Object.DestroyImmediate(probeRoot);
            }
        }

        private static Bounds CalculateWorldBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return new Bounds(root.transform.position, Vector3.zero);
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private static GameObject PlacePrefab(
            string assetPath,
            Vector3 localPosition,
            Quaternion rotation,
            Transform parent,
            bool setGroundLayer = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[StationModularBuilder] Missing prefab: {assetPath}");
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = rotation;

            if (setGroundLayer)
            {
                SetLayerRecursive(instance, s_groundLayer);
            }

            return instance;
        }

        private static void CreateFallbackFloor(Transform parent, Vector3 localCenter, Vector3 size)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "FallbackGround";
            floor.transform.SetParent(parent);
            floor.transform.localPosition = localCenter + new Vector3(0f, -0.025f, 0f);
            floor.transform.localScale = size;
            floor.layer = s_groundLayer;

            if (floor.TryGetComponent(out Collider collider))
            {
                Object.DestroyImmediate(collider);
            }

            var box = floor.AddComponent<BoxCollider>();
            box.size = Vector3.one;

            var renderer = floor.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.enabled = false;
            }
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent);
            child.localPosition = Vector3.zero;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;
            return child;
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

        private static void EnsureGroundLayer()
        {
            if (s_groundLayer >= 0)
            {
                return;
            }

            s_groundLayer = LayerMask.NameToLayer("Ground");
            if (s_groundLayer < 0)
            {
                Debug.LogError("[StationModularBuilder] Ground layer is missing.");
                s_groundLayer = 0;
            }
        }
    }
}
