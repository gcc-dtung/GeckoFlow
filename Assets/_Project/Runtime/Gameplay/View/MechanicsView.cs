using System.Collections.Generic;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị trạng thái trực quan của các cơ chế bảng (tắc kè băng, lỗ băng, đá có số, khóa &amp; chìa,
    /// lỗ nhả tắc kè, giấu màu, lồng nhau, sàn màu).
    /// Toàn bộ <see cref="MechanicMarker"/> được tạo từ template và tái sử dụng qua pool, không cấp phát mỗi frame.
    /// Chạy <see cref="LateUpdate"/> sau <see cref="GeckoView"/> để bám chính xác vị trí các khớp tắc kè trong cùng frame.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class MechanicsView : MonoBehaviour
    {
        private const float IceScaleRatio = 0.92f;
        private const float HoleIceScaleRatio = 0.92f;
        private const float RockScaleRatio = 0.92f;
        private const float LockScaleRatio = 0.72f;
        private const float KeyScaleRatio = 0.45f;
        private const float SpawnerScaleRatio = 0.92f;
        private const float HiddenScaleRatio = 0.55f;
        private const float NestedScaleRatio = 0.48f;
        private const float FloorScaleRatio = 0.90f;

        private const float IceGeckoYOffset = 0.35f;
        private const float HoleIceYOffset = 0.25f;
        private const float RockYOffset = 0.35f;
        private const float LockYOffset = 0.45f;
        private const float KeyYOffset = 0.48f;
        private const float SpawnerYOffset = 0.35f;
        private const float HiddenYOffset = 0.50f;
        private const float NestedYOffset = 0.46f;
        private const float FloorYOffset = 0.065f;

        private const float FloorTintStrength = 0.55f;
        private const float HiddenRevealDuration = 0.35f;
        private const float ShatterYOffset = 0.35f;
        private const float ShatterFallbackSpeed = 2.6f;
        private const float ShatterUpwardBias = 0.35f;
        private const float ShatterSpawnRadiusRatio = 0.22f;

        [Header("Templates")]
        [SerializeField] private MechanicMarker iceTemplate;
        [SerializeField] private MechanicMarker rockTemplate;
        [SerializeField] private MechanicMarker lockTemplate;
        [SerializeField] private MechanicMarker keyTemplate;
        [SerializeField] private MechanicMarker spawnerTemplate;
        [SerializeField] private MechanicMarker holeIceTemplate;
        [SerializeField] private MechanicMarker hiddenTemplate;
        [SerializeField] private MechanicMarker nestedTemplate;
        [SerializeField] private MechanicMarker floorTemplate;
        [SerializeField] private Transform container;

        [Header("Colors")]
        [SerializeField] private Color iceColor = new Color(0.75f, 0.9f, 1f, 0.55f);
        [SerializeField] private Color rockColor = new Color(0.55f, 0.57f, 0.62f, 1f);
        [SerializeField] private Color lockGold = new Color(255f / 255f, 201f / 255f, 40f / 255f, 1f);
        [SerializeField] private Color lockSilver = new Color(212f / 255f, 221f / 255f, 232f / 255f, 1f);
        [SerializeField] private Color lockBronze = new Color(208f / 255f, 138f / 255f, 74f / 255f, 1f);
        [SerializeField] private Color hiddenColor = new Color(242f / 255f, 240f / 255f, 234f / 255f, 1f);

        [Header("VFX")]
        [Tooltip("ParticleSystem dùng chung (Simulation Space = World, Play On Awake = false) cho mảnh băng vỡ (và đá vỡ nếu không gán rockShatter).")]
        [SerializeField] private ParticleSystem iceShatter;
        [Tooltip("Tùy chọn: ParticleSystem riêng cho mảnh đá vỡ. Để trống sẽ dùng chung iceShatter với màu rockShatterColor.")]
        [SerializeField] private ParticleSystem rockShatter;
        [SerializeField] private Color iceShatterColor = new Color(0.84f, 0.95f, 1f, 0.95f);
        [SerializeField] private Color rockShatterColor = new Color(0.60f, 0.62f, 0.68f, 1f);
        [SerializeField, Min(1)] private int shatterMinParticles = 8;
        [SerializeField, Min(1)] private int shatterMaxParticles = 12;

        private sealed class MarkerPool
        {
            private readonly List<MechanicMarker> _all = new List<MechanicMarker>();
            private readonly Stack<MechanicMarker> _idle = new Stack<MechanicMarker>();
            private readonly HashSet<MechanicMarker> _active = new HashSet<MechanicMarker>();

            public MechanicMarker Rent(MechanicMarker template, Transform parent)
            {
                if (template == null)
                {
                    return null;
                }

                MechanicMarker marker = null;
                while (_idle.Count > 0 && marker == null)
                {
                    marker = _idle.Pop();
                }

                if (marker == null)
                {
                    marker = Instantiate(template, parent);
                    _all.Add(marker);
                }

                _active.Add(marker);
                marker.ResetVisual();
                marker.gameObject.SetActive(true);
                return marker;
            }

            public void Return(MechanicMarker marker)
            {
                if (marker == null || !_active.Remove(marker))
                {
                    return;
                }

                marker.ResetVisual();
                marker.gameObject.SetActive(false);
                _idle.Push(marker);
            }

            public void ReleaseAll()
            {
                _active.Clear();
                _idle.Clear();

                for (int i = 0; i < _all.Count; i++)
                {
                    MechanicMarker marker = _all[i];
                    if (marker == null)
                    {
                        continue;
                    }

                    marker.ResetVisual();
                    marker.gameObject.SetActive(false);
                    _idle.Push(marker);
                }
            }
        }

        private struct FrozenGeckoEntry
        {
            public int GeckoId;
            public int CellIndex;
            public int MaxCount;
            public int LastCount;
            public MechanicMarker Marker;
        }

        private struct FrozenHoleEntry
        {
            public int HoleId;
            public Cell Cell;
            public int MaxCount;
            public int LastCount;
            public MechanicMarker Marker;
        }

        private struct RockEntry
        {
            public int RockIndex;
            public Cell Cell;
            public int LastCount;
            public MechanicMarker Marker;
        }

        private struct LockEntry
        {
            public int GeckoId;
            public string LockColor;
            public int LastMissing;
            public MechanicMarker Marker;
        }

        private struct KeyEntry
        {
            public int GeckoId;
            public string KeyColor;
            public MechanicMarker Marker;
        }

        private struct SpawnerEntry
        {
            public int SpawnerIndex;
            public Cell Cell;
            public int LastCount;
            public MechanicMarker Marker;
        }

        private struct HiddenGeckoEntry
        {
            public int GeckoId;
            public int LastCount;
            public MechanicMarker Marker;
        }

        private struct NestedEntry
        {
            public int GeckoId;
            public int LastNextColor;
            public int LastLayerCount;
            public MechanicMarker Marker;
        }

        private struct FloorEntry
        {
            public Cell Cell;
            public int ColorIndex;
            public MechanicMarker Marker;
        }

        private readonly MarkerPool _icePool = new MarkerPool();
        private readonly MarkerPool _holeIcePool = new MarkerPool();
        private readonly MarkerPool _rockPool = new MarkerPool();
        private readonly MarkerPool _lockPool = new MarkerPool();
        private readonly MarkerPool _keyPool = new MarkerPool();
        private readonly MarkerPool _spawnerPool = new MarkerPool();
        private readonly MarkerPool _hiddenPool = new MarkerPool();
        private readonly MarkerPool _nestedPool = new MarkerPool();
        private readonly MarkerPool _floorPool = new MarkerPool();

        private readonly List<FrozenGeckoEntry> _frozenGeckoEntries = new List<FrozenGeckoEntry>();
        private readonly List<FrozenHoleEntry> _frozenHoleEntries = new List<FrozenHoleEntry>();
        private readonly List<RockEntry> _rockEntries = new List<RockEntry>();
        private readonly List<LockEntry> _lockEntries = new List<LockEntry>();
        private readonly List<KeyEntry> _keyEntries = new List<KeyEntry>();
        private readonly List<SpawnerEntry> _spawnerEntries = new List<SpawnerEntry>();
        private readonly List<HiddenGeckoEntry> _hiddenEntries = new List<HiddenGeckoEntry>();
        private readonly List<NestedEntry> _nestedEntries = new List<NestedEntry>();
        private readonly List<FloorEntry> _floorEntries = new List<FloorEntry>();

        private BoardModel _board;
        private BoardView _boardView;
        private Color[] _palette;

        private FrozenGeckoMechanic _frozenGeckos;
        private FrozenHoleMechanic _frozenHoles;
        private RockMechanic _rocks;
        private LockKeyMechanic _lockKeys;
        private SpawnerMechanic _spawners;
        private HiddenColorMechanic _hiddenColors;
        private NestedMechanic _nested;
        private ColorFloorMechanic _colorFloors;

        private float _lastCellSize = -1f;
        private Rect _lastGridRect;

        /// <summary>
        /// Dọn hiển thị màn cũ (trả pool), hủy đăng ký sự kiện cũ, tìm các cơ chế trong <paramref name="board"/> và dựng dấu hiệu mới.
        /// </summary>
        public void Init(BoardModel board, BoardView boardView, Color[] palette)
        {
            DeactivateChildTemplate(iceTemplate);
            DeactivateChildTemplate(rockTemplate);
            DeactivateChildTemplate(lockTemplate);
            DeactivateChildTemplate(keyTemplate);
            DeactivateChildTemplate(spawnerTemplate);
            DeactivateChildTemplate(holeIceTemplate);
            DeactivateChildTemplate(hiddenTemplate);
            DeactivateChildTemplate(nestedTemplate);
            DeactivateChildTemplate(floorTemplate);

            Unsubscribe();
            ClearAllMarkers();
            ClearParticles();

            _board = board;
            _boardView = boardView;
            _palette = palette;
            _lastCellSize = -1f;
            _lastGridRect = default;

            if (_board == null || _boardView == null)
            {
                return;
            }

            _board.TurnAdvanced += HandleTurnAdvanced;

            _frozenGeckos = LevelBuilder.FindMechanic<FrozenGeckoMechanic>(_board);
            _frozenHoles = LevelBuilder.FindMechanic<FrozenHoleMechanic>(_board);
            _rocks = LevelBuilder.FindMechanic<RockMechanic>(_board);
            _lockKeys = LevelBuilder.FindMechanic<LockKeyMechanic>(_board);
            _spawners = LevelBuilder.FindMechanic<SpawnerMechanic>(_board);
            _hiddenColors = LevelBuilder.FindMechanic<HiddenColorMechanic>(_board);
            _nested = LevelBuilder.FindMechanic<NestedMechanic>(_board);
            _colorFloors = LevelBuilder.FindMechanic<ColorFloorMechanic>(_board);

            SubscribeMechanics();
            BuildAllMarkers();
            PlaceFixedMarkers();
            UpdateGeckoMarkers();
        }

        private void LateUpdate()
        {
            if (_board == null || _boardView == null)
            {
                return;
            }

            BoardGeometry.Metrics metrics = _boardView.Metrics;
            if (!Mathf.Approximately(metrics.CellSize, _lastCellSize) || metrics.GridRect != _lastGridRect)
            {
                PlaceFixedMarkers();
            }

            UpdateGeckoMarkers();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            ClearAllMarkers();
            ClearParticles();
        }

        private void SubscribeMechanics()
        {
            if (_frozenGeckos != null)
            {
                _frozenGeckos.CountChanged += HandleFrozenGeckoCountChanged;
            }

            if (_frozenHoles != null)
            {
                _frozenHoles.CountChanged += HandleFrozenHoleCountChanged;
            }

            if (_rocks != null)
            {
                _rocks.Changed += HandleRockChanged;
            }

            if (_lockKeys != null)
            {
                _lockKeys.Changed += HandleLockKeyChanged;
            }

            if (_spawners != null)
            {
                _spawners.CountChanged += HandleSpawnerCountChanged;
                _spawners.Spawned += HandleSpawnerSpawned;
            }

            if (_hiddenColors != null)
            {
                _hiddenColors.CountChanged += HandleHiddenColorCountChanged;
            }

            if (_nested != null)
            {
                _nested.LayerRevealed += HandleNestedLayerRevealed;
            }
        }

        private void Unsubscribe()
        {
            if (_board != null)
            {
                _board.TurnAdvanced -= HandleTurnAdvanced;
            }

            if (_frozenGeckos != null)
            {
                _frozenGeckos.CountChanged -= HandleFrozenGeckoCountChanged;
                _frozenGeckos = null;
            }

            if (_frozenHoles != null)
            {
                _frozenHoles.CountChanged -= HandleFrozenHoleCountChanged;
                _frozenHoles = null;
            }

            if (_rocks != null)
            {
                _rocks.Changed -= HandleRockChanged;
                _rocks = null;
            }

            if (_lockKeys != null)
            {
                _lockKeys.Changed -= HandleLockKeyChanged;
                _lockKeys = null;
            }

            if (_spawners != null)
            {
                _spawners.CountChanged -= HandleSpawnerCountChanged;
                _spawners.Spawned -= HandleSpawnerSpawned;
                _spawners = null;
            }

            if (_hiddenColors != null)
            {
                _hiddenColors.CountChanged -= HandleHiddenColorCountChanged;
                _hiddenColors = null;
            }

            if (_nested != null)
            {
                _nested.LayerRevealed -= HandleNestedLayerRevealed;
                _nested = null;
            }

            _colorFloors = null;
        }

        private void ClearAllMarkers()
        {
            _frozenGeckoEntries.Clear();
            _frozenHoleEntries.Clear();
            _rockEntries.Clear();
            _lockEntries.Clear();
            _keyEntries.Clear();
            _spawnerEntries.Clear();
            _hiddenEntries.Clear();
            _nestedEntries.Clear();
            _floorEntries.Clear();

            _icePool.ReleaseAll();
            _holeIcePool.ReleaseAll();
            _rockPool.ReleaseAll();
            _lockPool.ReleaseAll();
            _keyPool.ReleaseAll();
            _spawnerPool.ReleaseAll();
            _hiddenPool.ReleaseAll();
            _nestedPool.ReleaseAll();
            _floorPool.ReleaseAll();
        }

        private void BuildAllMarkers()
        {
            Transform parent = GetContainer();

            BuildFrozenGeckos(parent);
            BuildFrozenHoles(parent);
            BuildRocks(parent);
            BuildLocksAndKeys(parent);
            BuildSpawners(parent);
            BuildHiddenGeckos(parent);
            BuildNested(parent);
            BuildColorFloors(parent);
        }

        private void BuildFrozenGeckos(Transform parent)
        {
            if (_frozenGeckos == null || iceTemplate == null)
            {
                return;
            }

            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
                {
                    continue;
                }

                int count = _frozenGeckos.GetCount(gecko.Id);
                if (count <= 0)
                {
                    continue;
                }

                for (int j = 0; j < gecko.Cells.Count; j++)
                {
                    MechanicMarker marker = _icePool.Rent(iceTemplate, parent);
                    if (marker == null)
                    {
                        break;
                    }

                    marker.SetColor(iceColor);
                    marker.SetCrackSeed(IceVisual.CrackSeed(gecko.Id, j));
                    marker.SetCrackAmount(IceVisual.CrackFor(count, count));
                    marker.SetCount(j == 0 ? count : 0);
                    _frozenGeckoEntries.Add(new FrozenGeckoEntry
                    {
                        GeckoId = gecko.Id,
                        CellIndex = j,
                        MaxCount = count,
                        LastCount = count,
                        Marker = marker,
                    });
                }
            }
        }

        private void BuildFrozenHoles(Transform parent)
        {
            if (_frozenHoles == null || holeIceTemplate == null)
            {
                return;
            }

            IReadOnlyList<Hole> holes = _board.Holes;
            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                if (hole == null || hole.IsGone)
                {
                    continue;
                }

                int count = _frozenHoles.GetCount(hole.Id);
                if (count <= 0)
                {
                    continue;
                }

                MechanicMarker marker = _holeIcePool.Rent(holeIceTemplate, parent);
                if (marker == null)
                {
                    break;
                }

                marker.SetColor(iceColor);
                marker.SetCrackSeed(IceVisual.CrackSeed(hole.Id + 100, 0));
                marker.SetCrackAmount(IceVisual.CrackFor(count, count));
                marker.SetCount(count);
                _frozenHoleEntries.Add(new FrozenHoleEntry
                {
                    HoleId = hole.Id,
                    Cell = hole.Cell,
                    MaxCount = count,
                    LastCount = count,
                    Marker = marker,
                });
            }
        }

        private void BuildRocks(Transform parent)
        {
            if (_rocks == null || rockTemplate == null)
            {
                return;
            }

            IReadOnlyList<RockState> rocks = _rocks.Rocks;
            for (int i = 0; i < rocks.Count; i++)
            {
                RockState rock = rocks[i];
                if (rock.IsBroken)
                {
                    continue;
                }

                MechanicMarker marker = _rockPool.Rent(rockTemplate, parent);
                if (marker == null)
                {
                    break;
                }

                marker.SetColor(rockColor);
                marker.SetCount(rock.Count);
                _rockEntries.Add(new RockEntry
                {
                    RockIndex = i,
                    Cell = rock.Cell,
                    LastCount = rock.Count,
                    Marker = marker,
                });
            }
        }

        private void BuildLocksAndKeys(Transform parent)
        {
            if (_lockKeys == null)
            {
                return;
            }

            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
                {
                    continue;
                }

                if (lockTemplate != null && _lockKeys.IsLocked(gecko.Id, out string lockColor))
                {
                    MechanicMarker marker = _lockPool.Rent(lockTemplate, parent);
                    if (marker != null)
                    {
                        Color color = ResolveLockColor(lockColor);
                        int missing = _lockKeys.GetMissingKeys(lockColor);
                        marker.SetColor(color);
                        marker.SetIconColor(color);
                        marker.SetIconVisible(true);
                        marker.SetCount(missing);
                        _lockEntries.Add(new LockEntry
                        {
                            GeckoId = gecko.Id,
                            LockColor = lockColor,
                            LastMissing = missing,
                            Marker = marker,
                        });
                    }
                }

                if (keyTemplate != null && _lockKeys.HasKey(gecko.Id, out string keyColor))
                {
                    MechanicMarker marker = _keyPool.Rent(keyTemplate, parent);
                    if (marker != null)
                    {
                        Color color = ResolveLockColor(keyColor);
                        marker.SetColor(color);
                        marker.SetIconColor(color);
                        marker.SetIconVisible(true);
                        marker.SetCount(0);
                        _keyEntries.Add(new KeyEntry
                        {
                            GeckoId = gecko.Id,
                            KeyColor = keyColor,
                            Marker = marker,
                        });
                    }
                }
            }
        }

        private void BuildSpawners(Transform parent)
        {
            if (_spawners == null || spawnerTemplate == null)
            {
                return;
            }

            IReadOnlyList<SpawnerState> spawners = _spawners.Spawners;
            for (int i = 0; i < spawners.Count; i++)
            {
                SpawnerState spawner = spawners[i];
                if (spawner.IsSpawned)
                {
                    continue;
                }

                MechanicMarker marker = _spawnerPool.Rent(spawnerTemplate, parent);
                if (marker == null)
                {
                    break;
                }

                Color color = ResolvePaletteColor(spawner.Color);
                marker.SetColor(color);
                marker.SetIconColor(color);
                marker.SetIconVisible(true);
                marker.SetCount(spawner.Count);
                _spawnerEntries.Add(new SpawnerEntry
                {
                    SpawnerIndex = i,
                    Cell = spawner.Cell,
                    LastCount = spawner.Count,
                    Marker = marker,
                });
            }
        }

        private void BuildHiddenGeckos(Transform parent)
        {
            if (_hiddenColors == null)
            {
                return;
            }

            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
                {
                    continue;
                }

                int count = _hiddenColors.GetCount(gecko.Id);
                if (count <= 0)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(gecko.Id);
                if (gv != null)
                {
                    gv.SetDisplayColor(hiddenColor);
                }

                MechanicMarker marker = hiddenTemplate != null ? _hiddenPool.Rent(hiddenTemplate, parent) : null;
                if (marker != null)
                {
                    marker.SetColor(hiddenColor);
                    marker.SetCount(count);
                }

                _hiddenEntries.Add(new HiddenGeckoEntry
                {
                    GeckoId = gecko.Id,
                    LastCount = count,
                    Marker = marker,
                });
            }
        }

        private void BuildNested(Transform parent)
        {
            if (_nested == null || nestedTemplate == null)
            {
                return;
            }

            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
                {
                    continue;
                }

                if (!_nested.TryPeekNext(gecko.Id, out InnerLayer next))
                {
                    continue;
                }

                MechanicMarker marker = _nestedPool.Rent(nestedTemplate, parent);
                if (marker == null)
                {
                    break;
                }

                int layerCount = _nested.GetLayerCount(gecko.Id);
                Color nextColor = ResolvePaletteColor(next.Color);
                marker.SetColor(nextColor);
                marker.SetIconColor(nextColor);
                marker.SetIconVisible(true);
                marker.SetCount(layerCount > 1 ? layerCount : 0);

                _nestedEntries.Add(new NestedEntry
                {
                    GeckoId = gecko.Id,
                    LastNextColor = next.Color,
                    LastLayerCount = layerCount,
                    Marker = marker,
                });
            }
        }

        private void BuildColorFloors(Transform parent)
        {
            if (_colorFloors == null || floorTemplate == null)
            {
                return;
            }

            IReadOnlyList<ColorFloorState> floors = _colorFloors.Floors;
            for (int i = 0; i < floors.Count; i++)
            {
                ColorFloorState floor = floors[i];
                MechanicMarker marker = _floorPool.Rent(floorTemplate, parent);
                if (marker == null)
                {
                    break;
                }

                Color baseColor = ResolvePaletteColor(floor.Color);
                Color softFill = Color.Lerp(Color.white, baseColor, FloorTintStrength);
                marker.SetColor(softFill);
                marker.SetIconColor(baseColor);
                marker.SetIconVisible(true);
                marker.SetCount(0);

                _floorEntries.Add(new FloorEntry
                {
                    Cell = floor.Cell,
                    ColorIndex = floor.Color,
                    Marker = marker,
                });
            }
        }

        private void PlaceFixedMarkers()
        {
            if (_boardView == null)
            {
                return;
            }

            BoardGeometry.Metrics metrics = _boardView.Metrics;
            float cellSize = metrics.CellSize;
            _lastCellSize = cellSize;
            _lastGridRect = metrics.GridRect;

            if (cellSize <= 0f)
            {
                return;
            }

            float holeIceY = BoardView.HoleY + (cellSize * HoleIceYOffset);
            float holeIceSize = cellSize * HoleIceScaleRatio;
            for (int i = 0; i < _frozenHoleEntries.Count; i++)
            {
                FrozenHoleEntry entry = _frozenHoleEntries[i];
                if (entry.Marker != null)
                {
                    entry.Marker.Place(_boardView.CellToWorld(entry.Cell, holeIceY), holeIceSize);
                }
            }

            float rockY = BoardView.TileY + (cellSize * RockYOffset);
            float rockSize = cellSize * RockScaleRatio;
            for (int i = 0; i < _rockEntries.Count; i++)
            {
                RockEntry entry = _rockEntries[i];
                if (entry.Marker != null)
                {
                    entry.Marker.Place(_boardView.CellToWorld(entry.Cell, rockY), rockSize);
                }
            }

            float spawnerY = BoardView.TileY + (cellSize * SpawnerYOffset);
            float spawnerSize = cellSize * SpawnerScaleRatio;
            for (int i = 0; i < _spawnerEntries.Count; i++)
            {
                SpawnerEntry entry = _spawnerEntries[i];
                if (entry.Marker != null)
                {
                    entry.Marker.Place(_boardView.CellToWorld(entry.Cell, spawnerY), spawnerSize);
                }
            }

            // Sàn màu đặt ngay trên mặt ô bảng (dưới lỗ và dưới thân tắc kè), không có collider nên không chặn kéo.
            float floorY = BoardView.TileY + FloorYOffset;
            float floorSize = cellSize * FloorScaleRatio;
            for (int i = 0; i < _floorEntries.Count; i++)
            {
                FloorEntry entry = _floorEntries[i];
                if (entry.Marker != null)
                {
                    entry.Marker.Place(_boardView.CellToWorld(entry.Cell, floorY), floorSize);
                }
            }
        }

        private void UpdateGeckoMarkers()
        {
            float cellSize = _boardView.CellSize;
            if (cellSize <= 0f)
            {
                return;
            }

            float iceSize = cellSize * IceScaleRatio;
            float iceYOffset = cellSize * IceGeckoYOffset;
            for (int i = 0; i < _frozenGeckoEntries.Count; i++)
            {
                FrozenGeckoEntry entry = _frozenGeckoEntries[i];
                MechanicMarker marker = entry.Marker;
                if (marker == null)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                if (!IsGeckoViewTrackable(gv))
                {
                    if (marker.gameObject.activeSelf)
                    {
                        marker.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!marker.gameObject.activeSelf)
                {
                    marker.gameObject.SetActive(true);
                }

                Vector3 pos = gv.GetJointPosition(entry.CellIndex);
                pos.y += iceYOffset;
                marker.Place(pos, iceSize);
            }

            float lockSize = cellSize * LockScaleRatio;
            float lockYOffset = cellSize * LockYOffset;
            for (int i = 0; i < _lockEntries.Count; i++)
            {
                LockEntry entry = _lockEntries[i];
                MechanicMarker marker = entry.Marker;
                if (marker == null)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                if (!IsGeckoViewTrackable(gv))
                {
                    if (marker.gameObject.activeSelf)
                    {
                        marker.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!marker.gameObject.activeSelf)
                {
                    marker.gameObject.SetActive(true);
                }

                int midIndex = gv.JointCount > 0 ? gv.JointCount / 2 : 0;
                Vector3 pos = gv.GetJointPosition(midIndex);
                pos.y += lockYOffset;
                marker.Place(pos, lockSize);
            }

            float keySize = cellSize * KeyScaleRatio;
            float keyYOffset = cellSize * KeyYOffset;
            for (int i = 0; i < _keyEntries.Count; i++)
            {
                KeyEntry entry = _keyEntries[i];
                MechanicMarker marker = entry.Marker;
                if (marker == null)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                if (!IsGeckoViewTrackable(gv))
                {
                    if (marker.gameObject.activeSelf)
                    {
                        marker.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!marker.gameObject.activeSelf)
                {
                    marker.gameObject.SetActive(true);
                }

                Vector3 pos = gv.GetJointPosition(0);
                pos.y += keyYOffset;
                marker.Place(pos, keySize);
            }

            float hiddenSize = cellSize * HiddenScaleRatio;
            float hiddenYOffset = cellSize * HiddenYOffset;
            for (int i = 0; i < _hiddenEntries.Count; i++)
            {
                HiddenGeckoEntry entry = _hiddenEntries[i];
                MechanicMarker marker = entry.Marker;
                if (marker == null)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                if (!IsGeckoViewTrackable(gv))
                {
                    if (marker.gameObject.activeSelf)
                    {
                        marker.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!marker.gameObject.activeSelf)
                {
                    marker.gameObject.SetActive(true);
                }

                Vector3 pos = gv.GetJointPosition(0);
                pos.y += hiddenYOffset;
                marker.Place(pos, hiddenSize);
            }

            float nestedSize = cellSize * NestedScaleRatio;
            float nestedYOffset = cellSize * NestedYOffset;
            for (int i = 0; i < _nestedEntries.Count; i++)
            {
                NestedEntry entry = _nestedEntries[i];
                MechanicMarker marker = entry.Marker;
                if (marker == null)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                if (!IsGeckoViewTrackable(gv))
                {
                    if (marker.gameObject.activeSelf)
                    {
                        marker.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!marker.gameObject.activeSelf)
                {
                    marker.gameObject.SetActive(true);
                }

                int midIndex = gv.JointCount > 0 ? gv.JointCount / 2 : 0;
                Vector3 pos = gv.GetJointPosition(midIndex);
                pos.y += nestedYOffset;
                marker.Place(pos, nestedSize);
            }
        }

        private void HandleFrozenGeckoCountChanged(int geckoId, int nextCount)
        {
            for (int i = _frozenGeckoEntries.Count - 1; i >= 0; i--)
            {
                FrozenGeckoEntry entry = _frozenGeckoEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                MechanicMarker marker = entry.Marker;
                if (nextCount <= 0)
                {
                    _frozenGeckoEntries.RemoveAt(i);
                    if (marker != null)
                    {
                        EmitIceShatter(marker.transform.position);
                        marker.SetCrackAmount(1f);
                    }

                    BreakMarker(marker, _icePool);
                }
                else
                {
                    entry.LastCount = nextCount;
                    _frozenGeckoEntries[i] = entry;
                    if (marker != null)
                    {
                        if (entry.CellIndex == 0)
                        {
                            marker.SetCount(nextCount);
                        }

                        marker.TweenCrackAmount(IceVisual.CrackFor(nextCount, entry.MaxCount));
                        marker.PlayPunch();
                    }
                }
            }
        }

        private void HandleFrozenHoleCountChanged(int holeId, int nextCount)
        {
            for (int i = _frozenHoleEntries.Count - 1; i >= 0; i--)
            {
                FrozenHoleEntry entry = _frozenHoleEntries[i];
                if (entry.HoleId != holeId)
                {
                    continue;
                }

                MechanicMarker marker = entry.Marker;
                if (nextCount <= 0)
                {
                    _frozenHoleEntries.RemoveAt(i);
                    if (marker != null)
                    {
                        EmitIceShatter(marker.transform.position);
                        marker.SetCrackAmount(1f);
                    }

                    BreakMarker(marker, _holeIcePool);
                }
                else
                {
                    entry.LastCount = nextCount;
                    _frozenHoleEntries[i] = entry;
                    if (marker != null)
                    {
                        marker.SetCount(nextCount);
                        marker.TweenCrackAmount(IceVisual.CrackFor(nextCount, entry.MaxCount));
                        marker.PlayPunch();
                    }
                }
            }
        }

        private void HandleRockChanged(int rockIndex)
        {
            if (_rocks == null || rockIndex < 0 || rockIndex >= _rocks.Rocks.Count)
            {
                return;
            }

            RockState rock = _rocks.Rocks[rockIndex];
            for (int i = _rockEntries.Count - 1; i >= 0; i--)
            {
                RockEntry entry = _rockEntries[i];
                if (entry.RockIndex != rockIndex)
                {
                    continue;
                }

                MechanicMarker marker = entry.Marker;
                if (rock.IsBroken)
                {
                    _rockEntries.RemoveAt(i);
                    if (marker != null)
                    {
                        EmitRockShatter(marker.transform.position);
                    }

                    BreakMarker(marker, _rockPool);
                }
                else
                {
                    entry.LastCount = rock.Count;
                    _rockEntries[i] = entry;
                    if (marker != null)
                    {
                        marker.SetCount(rock.Count);
                        marker.PlayPunch();
                    }
                }
            }
        }

        private void HandleLockKeyChanged()
        {
            if (_lockKeys == null)
            {
                return;
            }

            for (int i = _lockEntries.Count - 1; i >= 0; i--)
            {
                LockEntry entry = _lockEntries[i];
                MechanicMarker marker = entry.Marker;

                if (!_lockKeys.IsLocked(entry.GeckoId, out string color))
                {
                    _lockEntries.RemoveAt(i);
                    BreakMarker(marker, _lockPool);
                    continue;
                }

                int missing = _lockKeys.GetMissingKeys(color);
                if (missing != entry.LastMissing)
                {
                    entry.LastMissing = missing;
                    _lockEntries[i] = entry;
                    if (marker != null)
                    {
                        marker.SetCount(missing);
                        marker.PlayPunch();
                    }
                }
            }

            for (int i = _keyEntries.Count - 1; i >= 0; i--)
            {
                KeyEntry entry = _keyEntries[i];
                if (!_lockKeys.HasKey(entry.GeckoId, out _))
                {
                    _keyEntries.RemoveAt(i);
                    BreakMarker(entry.Marker, _keyPool);
                }
            }
        }

        private void HandleSpawnerCountChanged(int spawnerIndex, int nextCount)
        {
            for (int i = _spawnerEntries.Count - 1; i >= 0; i--)
            {
                SpawnerEntry entry = _spawnerEntries[i];
                if (entry.SpawnerIndex != spawnerIndex)
                {
                    continue;
                }

                entry.LastCount = nextCount;
                _spawnerEntries[i] = entry;
                if (entry.Marker != null)
                {
                    entry.Marker.SetCount(nextCount);
                    entry.Marker.PlayPunch();
                }
            }
        }

        private void HandleSpawnerSpawned(int spawnerIndex, Gecko spawnedGecko)
        {
            for (int i = _spawnerEntries.Count - 1; i >= 0; i--)
            {
                SpawnerEntry entry = _spawnerEntries[i];
                if (entry.SpawnerIndex != spawnerIndex)
                {
                    continue;
                }

                _spawnerEntries.RemoveAt(i);
                BreakMarker(entry.Marker, _spawnerPool);
            }
        }

        private void HandleHiddenColorCountChanged(int geckoId, int nextCount)
        {
            bool handledReveal = false;
            for (int i = _hiddenEntries.Count - 1; i >= 0; i--)
            {
                HiddenGeckoEntry entry = _hiddenEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                if (nextCount <= 0)
                {
                    _hiddenEntries.RemoveAt(i);
                    BreakMarker(entry.Marker, _hiddenPool);
                    handledReveal = true;
                }
                else
                {
                    entry.LastCount = nextCount;
                    _hiddenEntries[i] = entry;
                    if (entry.Marker != null)
                    {
                        entry.Marker.SetCount(nextCount);
                        entry.Marker.PlayPunch();
                    }
                }
            }

            if (nextCount <= 0 && handledReveal)
            {
                RevealHiddenGeckoVisual(geckoId);
            }
        }

        private void HandleNestedLayerRevealed(int geckoId, int newColor)
        {
            int remaining = _nested != null ? _nested.GetLayerCount(geckoId) : 0;
            InnerLayer nextLayer = default;
            bool hasNext = _nested != null && _nested.TryPeekNext(geckoId, out nextLayer);

            for (int i = _nestedEntries.Count - 1; i >= 0; i--)
            {
                NestedEntry entry = _nestedEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                if (remaining <= 0 || !hasNext)
                {
                    _nestedEntries.RemoveAt(i);
                    BreakMarker(entry.Marker, _nestedPool);
                }
                else
                {
                    entry.LastNextColor = nextLayer.Color;
                    entry.LastLayerCount = remaining;
                    _nestedEntries[i] = entry;
                    if (entry.Marker != null)
                    {
                        Color nextColor = ResolvePaletteColor(nextLayer.Color);
                        entry.Marker.SetColor(nextColor);
                        entry.Marker.SetIconColor(nextColor);
                        entry.Marker.SetCount(remaining > 1 ? remaining : 0);
                        entry.Marker.PlayPunch();
                    }
                }
            }

            // GeckoView đã được BoardView.HandleGeckoChanged xử lý (chờ chui lỗ xong rồi PlaySpawn, hoặc PlayPunch tại chỗ);
            // chỉ đồng bộ màu nếu không đang chui lỗ.
            GeckoView gv = _boardView != null ? _boardView.GetGeckoView(geckoId) : null;
            if (gv != null && !gv.IsExiting)
            {
                gv.RefreshColors();
            }
        }

        private void RevealHiddenGeckoVisual(int geckoId)
        {
            GeckoView gv = _boardView != null ? _boardView.GetGeckoView(geckoId) : null;
            if (gv != null)
            {
                gv.ClearDisplayColor(HiddenRevealDuration);
                gv.PlayPunch();
            }
        }

        private void HandleTurnAdvanced(int turns)
        {
            // Đồng bộ lại các mục còn tồn tại đề phòng trạng thái đổi ngoài luồng sự kiện lẻ.
            if (_frozenGeckos != null)
            {
                for (int i = _frozenGeckoEntries.Count - 1; i >= 0; i--)
                {
                    FrozenGeckoEntry entry = _frozenGeckoEntries[i];
                    int count = _frozenGeckos.GetCount(entry.GeckoId);
                    if (count <= 0)
                    {
                        _frozenGeckoEntries.RemoveAt(i);
                        if (entry.Marker != null)
                        {
                            EmitIceShatter(entry.Marker.transform.position);
                            entry.Marker.SetCrackAmount(1f);
                        }

                        BreakMarker(entry.Marker, _icePool);
                    }
                    else if (count != entry.LastCount)
                    {
                        entry.LastCount = count;
                        _frozenGeckoEntries[i] = entry;
                        if (entry.Marker != null)
                        {
                            if (entry.CellIndex == 0)
                            {
                                entry.Marker.SetCount(count);
                            }

                            entry.Marker.TweenCrackAmount(IceVisual.CrackFor(count, entry.MaxCount));
                        }
                    }
                }
            }

            if (_frozenHoles != null)
            {
                for (int i = _frozenHoleEntries.Count - 1; i >= 0; i--)
                {
                    FrozenHoleEntry entry = _frozenHoleEntries[i];
                    int count = _frozenHoles.GetCount(entry.HoleId);
                    if (count <= 0)
                    {
                        _frozenHoleEntries.RemoveAt(i);
                        if (entry.Marker != null)
                        {
                            EmitIceShatter(entry.Marker.transform.position);
                            entry.Marker.SetCrackAmount(1f);
                        }

                        BreakMarker(entry.Marker, _holeIcePool);
                    }
                    else if (count != entry.LastCount)
                    {
                        entry.LastCount = count;
                        _frozenHoleEntries[i] = entry;
                        if (entry.Marker != null)
                        {
                            entry.Marker.SetCount(count);
                            entry.Marker.TweenCrackAmount(IceVisual.CrackFor(count, entry.MaxCount));
                        }
                    }
                }
            }

            if (_rocks != null)
            {
                IReadOnlyList<RockState> rocks = _rocks.Rocks;
                for (int i = _rockEntries.Count - 1; i >= 0; i--)
                {
                    RockEntry entry = _rockEntries[i];
                    if (entry.RockIndex < 0 || entry.RockIndex >= rocks.Count || rocks[entry.RockIndex].IsBroken)
                    {
                        _rockEntries.RemoveAt(i);
                        if (entry.Marker != null)
                        {
                            EmitRockShatter(entry.Marker.transform.position);
                        }

                        BreakMarker(entry.Marker, _rockPool);
                    }
                    else
                    {
                        int count = rocks[entry.RockIndex].Count;
                        if (count != entry.LastCount)
                        {
                            entry.LastCount = count;
                            _rockEntries[i] = entry;
                            if (entry.Marker != null)
                            {
                                entry.Marker.SetCount(count);
                            }
                        }
                    }
                }
            }

            if (_lockKeys != null)
            {
                HandleLockKeyChanged();
            }

            if (_spawners != null)
            {
                IReadOnlyList<SpawnerState> spawners = _spawners.Spawners;
                for (int i = _spawnerEntries.Count - 1; i >= 0; i--)
                {
                    SpawnerEntry entry = _spawnerEntries[i];
                    if (entry.SpawnerIndex < 0 || entry.SpawnerIndex >= spawners.Count || spawners[entry.SpawnerIndex].IsSpawned)
                    {
                        _spawnerEntries.RemoveAt(i);
                        BreakMarker(entry.Marker, _spawnerPool);
                    }
                    else
                    {
                        int count = spawners[entry.SpawnerIndex].Count;
                        if (count != entry.LastCount)
                        {
                            entry.LastCount = count;
                            _spawnerEntries[i] = entry;
                            if (entry.Marker != null)
                            {
                                entry.Marker.SetCount(count);
                            }
                        }
                    }
                }
            }

            if (_hiddenColors != null)
            {
                for (int i = _hiddenEntries.Count - 1; i >= 0; i--)
                {
                    HiddenGeckoEntry entry = _hiddenEntries[i];
                    int count = _hiddenColors.GetCount(entry.GeckoId);
                    if (count <= 0)
                    {
                        _hiddenEntries.RemoveAt(i);
                        BreakMarker(entry.Marker, _hiddenPool);
                        RevealHiddenGeckoVisual(entry.GeckoId);
                    }
                    else if (count != entry.LastCount)
                    {
                        entry.LastCount = count;
                        _hiddenEntries[i] = entry;
                        if (entry.Marker != null)
                        {
                            entry.Marker.SetCount(count);
                        }
                    }
                }
            }

            if (_nested != null)
            {
                for (int i = _nestedEntries.Count - 1; i >= 0; i--)
                {
                    NestedEntry entry = _nestedEntries[i];
                    int remaining = _nested.GetLayerCount(entry.GeckoId);
                    if (remaining <= 0 || !_nested.TryPeekNext(entry.GeckoId, out InnerLayer nextLayer))
                    {
                        _nestedEntries.RemoveAt(i);
                        BreakMarker(entry.Marker, _nestedPool);
                    }
                    else if (remaining != entry.LastLayerCount || nextLayer.Color != entry.LastNextColor)
                    {
                        entry.LastNextColor = nextLayer.Color;
                        entry.LastLayerCount = remaining;
                        _nestedEntries[i] = entry;
                        if (entry.Marker != null)
                        {
                            Color nextColor = ResolvePaletteColor(nextLayer.Color);
                            entry.Marker.SetColor(nextColor);
                            entry.Marker.SetIconColor(nextColor);
                            entry.Marker.SetCount(remaining > 1 ? remaining : 0);
                        }
                    }
                }
            }
        }

        private static bool IsGeckoViewTrackable(GeckoView gv)
        {
            return gv != null
                && gv.gameObject.activeInHierarchy
                && !gv.IsExiting
                && gv.Gecko != null
                && !gv.Gecko.IsGone
                && gv.JointCount > 0;
        }

        private static void BreakMarker(MechanicMarker marker, MarkerPool pool)
        {
            if (marker == null)
            {
                return;
            }

            marker.PlayBreak(() => pool.Return(marker));
        }

        private void EmitIceShatter(Vector3 worldPos)
        {
            EmitShatter(iceShatter, worldPos, iceShatterColor);
        }

        private void EmitRockShatter(Vector3 worldPos)
        {
            ParticleSystem target = rockShatter != null ? rockShatter : iceShatter;
            EmitShatter(target, worldPos, rockShatterColor);
        }

        private void EmitShatter(ParticleSystem ps, Vector3 worldPos, Color baseColor)
        {
            if (ps == null)
            {
                return;
            }

            int minP = Mathf.Max(1, Mathf.Min(shatterMinParticles, shatterMaxParticles));
            int maxP = Mathf.Max(minP, Mathf.Max(shatterMinParticles, shatterMaxParticles));
            int count = Random.Range(minP, maxP + 1);

            ParticleSystem.MainModule main = ps.main;
            bool isWorld = main.simulationSpace == ParticleSystemSimulationSpace.World;
            Transform psTransform = ps.transform;
            Vector3 spawnCenter = new Vector3(worldPos.x, worldPos.y + ShatterYOffset, worldPos.z);
            float cellSize = _boardView != null && _boardView.CellSize > 0f ? _boardView.CellSize : 1f;
            float spawnRadius = cellSize * ShatterSpawnRadiusRatio;

            float angleStep = (Mathf.PI * 2f) / count;
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);

            ParticleSystem.EmitParams emitParams = default;
            emitParams.applyShapeToPosition = false;

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i * angleStep) + Random.Range(-angleStep * 0.35f, angleStep * 0.35f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                float radius = Random.Range(0.25f, 1f) * spawnRadius;
                float speed = ResolveMinMaxSpeed(main.startSpeed, ShatterFallbackSpeed);

                Vector3 posWorld = new Vector3(spawnCenter.x + (cosA * radius), spawnCenter.y, spawnCenter.z + (sinA * radius));
                // Văng tỏa trên mặt XZ kèm đẩy nhẹ về phía trên màn hình (+Z) để rơi cong xuống khi dùng Force over Lifetime (-Z).
                Vector3 velWorld = new Vector3(cosA, 0f, sinA + ShatterUpwardBias).normalized * speed;

                float shade = Random.Range(0.88f, 1.12f);
                Color shardColor = new Color(
                    Mathf.Clamp01(baseColor.r * shade),
                    Mathf.Clamp01(baseColor.g * shade),
                    Mathf.Clamp01(baseColor.b * shade),
                    baseColor.a);

                emitParams.position = isWorld ? posWorld : psTransform.InverseTransformPoint(posWorld);
                emitParams.velocity = isWorld ? velWorld : psTransform.InverseTransformVector(velWorld);
                emitParams.startColor = shardColor;
                emitParams.rotation = Random.Range(0f, 360f);
                emitParams.angularVelocity = Random.Range(-360f, 360f);
                ps.Emit(emitParams, 1);
            }
        }

        private void ClearParticles()
        {
            if (iceShatter != null)
            {
                iceShatter.Clear(true);
            }

            if (rockShatter != null && rockShatter != iceShatter)
            {
                rockShatter.Clear(true);
            }
        }

        private static float ResolveMinMaxSpeed(ParticleSystem.MinMaxCurve curve, float fallback)
        {
            float speed;
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.TwoConstants:
                    speed = Random.Range(curve.constantMin, curve.constantMax);
                    break;
                case ParticleSystemCurveMode.Constant:
                    speed = curve.constant;
                    break;
                default:
                    speed = curve.constantMax;
                    break;
            }

            return speed > 0.01f ? speed : fallback;
        }

        private Color ResolveLockColor(string lockColor)
        {
            switch (lockColor)
            {
                case MechanicKeys.LockGold:
                    return lockGold;
                case MechanicKeys.LockSilver:
                    return lockSilver;
                case MechanicKeys.LockBronze:
                    return lockBronze;
                default:
                    return lockGold;
            }
        }

        private Color ResolvePaletteColor(int paletteIndex)
        {
            if (_palette != null && paletteIndex >= 0 && paletteIndex < _palette.Length)
            {
                return _palette[paletteIndex];
            }

            return Color.white;
        }

        private Transform GetContainer()
        {
            return container != null ? container : transform;
        }

        private void DeactivateChildTemplate(Component template)
        {
            if (template != null && template.transform.IsChildOf(transform))
            {
                template.gameObject.SetActive(false);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (container == null)
            {
                container = transform;
            }
        }
#endif
    }
}
