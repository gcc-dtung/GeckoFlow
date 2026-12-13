using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SnackyGo.Features.Gameplay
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
        private static readonly Cell[] SingleIceCell = { new Cell(0, 0) };
        private readonly Cell[] _holeShatterCells = new Cell[1];
        private const float RockScaleRatio = 0.92f;
        private const float LockScaleRatio = 0.72f;
        private const float KeyScaleRatio = 0.45f;
        private const float SpawnerScaleRatio = 0.92f;
        private const float HiddenScaleRatio = 0.75f;
        private const float FloorScaleRatio = 0.90f;

        private const float RockYOffset = 0.08f;
        private const float LockYOffset = 0.45f;
        private const float KeyYOffset = 0.48f;
        private const float SpawnerYOffset = 0.35f;
        private const float HiddenYOffset = 0.45f;
        private const float HiddenBodyT = 0.42f;
        private const float HiddenBodyTShort = 0.56f;
        private const float FloorYOffset = 0.065f;

        // Sàn màu là khung viền (mesh SM_FloorFrame trong MarkerFloor) đúng màu tắc kè, ruột để lộ ô bảng; 0 = không pha trắng.
        private const float FloorLightenAmount = 0f;
        private const float HiddenRevealDuration = 0.35f;
        private const float ShatterYOffset = 0.35f;
        private const float ShatterFallbackSpeed = 2.6f;
        private const float ShatterUpwardBias = 0.35f;
        private const float ShatterSpawnRadiusRatio = 0.22f;

        private const float KeyNeckLerp = 0.42f;
        private const float CornerDotThreshold = 0.2f;
        private const float CornerInsetRatio = 0.165f;
        private const float HeadModelLiftCells = 0.03f;
        private const float KeyDetachRadiusCells = 0.52f;
        private const float ChainWaveTotalDuration = 0.56f;
        private const float ChainWaveMinStep = 0.045f;
        private const float ChainWaveMaxStep = 0.12f;
        private const float KeyHoleMouthLiftRatio = 0.32f;
        private const float EyesOpenDuration = 0.15f;

        [Header("Templates")]
        [SerializeField] private MechanicMarker iceTemplate;
        [SerializeField] private MechanicMarker rockTemplate;
        [SerializeField] private MechanicMarker lockTemplate;
        [SerializeField] private MechanicMarker keyTemplate;
        [SerializeField] private MechanicMarker spawnerTemplate;
        [SerializeField] private MechanicMarker holeIceTemplate;
        [SerializeField] private MechanicMarker hiddenTemplate;
        [SerializeField] private MechanicMarker floorTemplate;
        [SerializeField] private Transform container;

        [Header("Lock & Key Rigs")]
        [Tooltip("Prefab LockRig_Silver (khóa & vòng xích cổ bạc; cũng dùng để nhuộm màu đồng cho khóa bronze).")]
        [SerializeField] private LockRigView lockRigSilverTemplate;
        [Tooltip("Prefab LockRig_Gold (khóa & vòng xích cổ vàng). Để trống sẽ dùng bản Silver nhuộm vàng.")]
        [SerializeField] private LockRigView lockRigGoldTemplate;
        [Tooltip("Prefab KeyRig_Silver (dây thừng vàng + chìa bạc; cũng dùng để nhuộm màu đồng cho chìa bronze).")]
        [SerializeField] private KeyRigView keyRigSilverTemplate;
        [Tooltip("Prefab KeyRig_Gold (dây thừng vàng + chìa vàng). Để trống sẽ dùng bản Silver nhuộm vàng.")]
        [SerializeField] private KeyRigView keyRigGoldTemplate;
        [Tooltip("Prefab ChainRing_Silver (vòng xích thân bạc; cũng dùng để nhuộm màu đồng cho xích bronze).")]
        [SerializeField] private ChainRingView chainRingSilverTemplate;
        [Tooltip("Prefab ChainRing_Gold (vòng xích thân vàng). Để trống sẽ dùng bản Silver nhuộm vàng.")]
        [SerializeField] private ChainRingView chainRingGoldTemplate;
        [Tooltip("Prefab ChainBreakFx_Silver (chứa LockKeyFxView + 3 ParticleSystem mảnh xích / chớp sáng / tia sáng).")]
        [SerializeField] private LockKeyFxView lockKeyFxTemplate;

        [Header("Colors")]
        [SerializeField] private Color iceColor = new Color(0.08f, 0.64f, 0.91f, 0.24f);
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
        [SerializeField] private Color iceShatterColor = new Color(0.06f, 0.79f, 1f, 0.95f);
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

        private sealed class ComponentPool<T> where T : Component
        {
            private readonly List<T> _all = new List<T>();
            private readonly Stack<T> _idle = new Stack<T>();
            private readonly HashSet<T> _active = new HashSet<T>();
            private readonly Action<T> _reset;

            public ComponentPool(Action<T> reset)
            {
                _reset = reset;
            }

            public T Rent(T template, Transform parent)
            {
                if (template == null)
                {
                    return null;
                }

                T item = null;
                while (_idle.Count > 0 && item == null)
                {
                    item = _idle.Pop();
                }

                if (item == null)
                {
                    item = Instantiate(template, parent);
                    _all.Add(item);
                }

                _active.Add(item);
                _reset?.Invoke(item);
                item.gameObject.SetActive(true);
                return item;
            }

            public void Return(T item)
            {
                if (item == null || !_active.Remove(item))
                {
                    return;
                }

                _reset?.Invoke(item);
                item.gameObject.SetActive(false);
                _idle.Push(item);
            }

            public void ReleaseAll()
            {
                _active.Clear();
                _idle.Clear();

                for (int i = 0; i < _all.Count; i++)
                {
                    T item = _all[i];
                    if (item == null)
                    {
                        continue;
                    }

                    _reset?.Invoke(item);
                    item.gameObject.SetActive(false);
                    _idle.Push(item);
                }
            }
        }

        private struct FrozenGeckoEntry
        {
            public int GeckoId;
            public IReadOnlyList<Cell> Cells;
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

        private struct FloorEntry
        {
            public Cell Cell;
            public int ColorIndex;
            public MechanicMarker Marker;
        }

        private sealed class LockRigEntry
        {
            public int GeckoId;
            public string LockColor;
            public int LastMissing;
            public bool IsGoldVariant;
            public bool IsGoldRingVariant;
            public LockRigView LockRig;
            public readonly List<ChainRingView> ChainRings = new List<ChainRingView>();
            public bool IsUnlocking;
            public Vector3 LastLockBodyPos;
        }

        private sealed class KeyRigEntry
        {
            public int GeckoId;
            public string KeyColor;
            public bool IsGoldVariant;
            public KeyRigView KeyRig;
            public bool IsConsumed;
            public bool PendingLaunch;
            public Vector3 ExitHoleWorldPos;
            public LockRigEntry PrimaryLock;
            public List<LockRigEntry> AffectedLocks;
            public bool UnlocksColor;
            public int NextMissing;
        }

        private readonly MarkerPool _icePool = new MarkerPool();
        private readonly MarkerPool _holeIcePool = new MarkerPool();
        private readonly MarkerPool _rockPool = new MarkerPool();
        private readonly MarkerPool _lockPool = new MarkerPool();
        private readonly MarkerPool _keyPool = new MarkerPool();
        private readonly MarkerPool _spawnerPool = new MarkerPool();
        private readonly MarkerPool _hiddenPool = new MarkerPool();
        private readonly MarkerPool _floorPool = new MarkerPool();

        private readonly ComponentPool<LockRigView> _lockRigSilverPool = new ComponentPool<LockRigView>(x => x.ResetVisual());
        private readonly ComponentPool<LockRigView> _lockRigGoldPool = new ComponentPool<LockRigView>(x => x.ResetVisual());
        private readonly ComponentPool<KeyRigView> _keyRigSilverPool = new ComponentPool<KeyRigView>(x => x.ResetVisual());
        private readonly ComponentPool<KeyRigView> _keyRigGoldPool = new ComponentPool<KeyRigView>(x => x.ResetVisual());
        private readonly ComponentPool<ChainRingView> _chainRingSilverPool = new ComponentPool<ChainRingView>(x => x.ResetVisual());
        private readonly ComponentPool<ChainRingView> _chainRingGoldPool = new ComponentPool<ChainRingView>(x => x.ResetVisual());

        private readonly List<FrozenGeckoEntry> _frozenGeckoEntries = new List<FrozenGeckoEntry>();
        private readonly List<FrozenHoleEntry> _frozenHoleEntries = new List<FrozenHoleEntry>();
        private readonly List<RockEntry> _rockEntries = new List<RockEntry>();
        private readonly List<LockEntry> _lockEntries = new List<LockEntry>();
        private readonly List<KeyEntry> _keyEntries = new List<KeyEntry>();
        private readonly List<LockRigEntry> _lockRigEntries = new List<LockRigEntry>();
        private readonly List<KeyRigEntry> _keyRigEntries = new List<KeyRigEntry>();
        private readonly List<Sequence> _activeLockSequences = new List<Sequence>();
        private readonly List<SpawnerEntry> _spawnerEntries = new List<SpawnerEntry>();
        private readonly List<HiddenGeckoEntry> _hiddenEntries = new List<HiddenGeckoEntry>();
        private readonly List<FloorEntry> _floorEntries = new List<FloorEntry>();

        private LockKeyFxView _lockKeyFx;
        private bool _hasLastExit;
        private ExitInfo _lastExitInfo;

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

        private int _particleFrame = -1;
        private int _iceParticlesThisFrame;
        private float _lastCellSize = -1f;
        private Rect _lastGridRect;
        private float _lastPhaseOffset; // dấu cố định đặt theo tọa độ thế giới: bảng trượt khi chuyển phase thì đặt lại cho bám theo

        private bool UseLockKeyRigs => lockRigSilverTemplate != null && keyRigSilverTemplate != null;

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
            DeactivateChildTemplate(floorTemplate);
            DeactivateChildTemplate(lockRigSilverTemplate);
            DeactivateChildTemplate(lockRigGoldTemplate);
            DeactivateChildTemplate(keyRigSilverTemplate);
            DeactivateChildTemplate(keyRigGoldTemplate);
            DeactivateChildTemplate(chainRingSilverTemplate);
            DeactivateChildTemplate(chainRingGoldTemplate);
            DeactivateChildTemplate(lockKeyFxTemplate);

            Unsubscribe();
            ClearAllMarkers();
            ClearParticles();

            _board = board;
            _boardView = boardView;
            _palette = palette;
            _lastCellSize = -1f;
            _lastGridRect = default;
            _lastPhaseOffset = 0f;
            _hasLastExit = false;

            if (_board == null || _boardView == null)
            {
                return;
            }

            _board.GeckoExited += HandleBoardGeckoExited;
            _board.GeckoRemoved += HandleBoardGeckoRemoved;
            _board.TurnAdvanced += HandleTurnAdvanced;

            _frozenGeckos = LevelBuilder.FindMechanic<FrozenGeckoMechanic>(_board);
            _frozenHoles = LevelBuilder.FindMechanic<FrozenHoleMechanic>(_board);
            _rocks = LevelBuilder.FindMechanic<RockMechanic>(_board);
            _lockKeys = LevelBuilder.FindMechanic<LockKeyMechanic>(_board);
            _spawners = LevelBuilder.FindMechanic<SpawnerMechanic>(_board);
            _hiddenColors = LevelBuilder.FindMechanic<HiddenColorMechanic>(_board);
            _nested = LevelBuilder.FindMechanic<NestedMechanic>(_board);
            _colorFloors = LevelBuilder.FindMechanic<ColorFloorMechanic>(_board);

            EnsureLockKeyFx();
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
            if (!Mathf.Approximately(metrics.CellSize, _lastCellSize) || metrics.GridRect != _lastGridRect
                || !Mathf.Approximately(_boardView.PhaseOffset, _lastPhaseOffset))
            {
                PlaceFixedMarkers();
            }

            UpdateGeckoMarkers();
        }

        private void OnDisable()
        {
            KillActiveLockSequences();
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
                _board.GeckoExited -= HandleBoardGeckoExited;
                _board.GeckoRemoved -= HandleBoardGeckoRemoved;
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
            KillActiveLockSequences();
            _hasLastExit = false;

            _frozenGeckoEntries.Clear();
            _frozenHoleEntries.Clear();
            _rockEntries.Clear();
            _lockEntries.Clear();
            _keyEntries.Clear();
            _lockRigEntries.Clear();
            _keyRigEntries.Clear();
            _spawnerEntries.Clear();
            _hiddenEntries.Clear();
            _floorEntries.Clear();

            _icePool.ReleaseAll();
            _holeIcePool.ReleaseAll();
            _rockPool.ReleaseAll();
            _lockPool.ReleaseAll();
            _keyPool.ReleaseAll();
            _lockRigSilverPool.ReleaseAll();
            _lockRigGoldPool.ReleaseAll();
            _keyRigSilverPool.ReleaseAll();
            _keyRigGoldPool.ReleaseAll();
            _chainRingSilverPool.ReleaseAll();
            _chainRingGoldPool.ReleaseAll();
            _spawnerPool.ReleaseAll();
            _hiddenPool.ReleaseAll();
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
            BuildNested();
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

                MechanicMarker marker = _icePool.Rent(iceTemplate, parent);
                marker.SetColor(iceColor);
                marker.SetCrackSeed(IceVisual.CrackSeed(gecko.Id));
                marker.SetCrackAmount(IceVisual.CrackFor(count, count));
                marker.SetIceShell(gecko.Cells, -0.13f, 0.72f, 0f);
                marker.SetCount(count);
                _boardView.GetGeckoView(gecko.Id)?.SetFrozen(true);
                _frozenGeckoEntries.Add(new FrozenGeckoEntry
                {
                    GeckoId = gecko.Id,
                    Cells = new List<Cell>(gecko.Cells),
                    MaxCount = count,
                    LastCount = count,
                    Marker = marker,
                });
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

                marker.SetColor(new Color(iceColor.r, iceColor.g, iceColor.b, iceColor.a * 0.82f));
                marker.SetCrackSeed(IceVisual.CrackSeed(hole.Id + 100));
                marker.SetIceShell(SingleIceCell, 0.06f, 0.36f, -0.19f);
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

                // Giữ nguyên 2 tông xám chuẩn của M_RockBody / M_RockOutline, chỉ đổi hạt giống vân đá theo tọa độ ô.
                if (marker.HasRockDebris)
                {
                    marker.SetRockNoiseSeed(((rock.Cell.R * 13) + (rock.Cell.C * 7) + i) * 1.13f);
                }
                else
                {
                    marker.SetColor(rockColor);
                }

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

            if (UseLockKeyRigs)
            {
                BuildLockKeyRigs(parent);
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
                        _boardView.GetGeckoView(gecko.Id)?.SetEyesClosed(true, 0f);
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

        private void BuildLockKeyRigs(Transform parent)
        {
            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
                {
                    continue;
                }

                if (_lockKeys.IsLocked(gecko.Id, out string lockColor))
                {
                    bool useGold = ShouldUseGoldVariant(lockColor, lockRigGoldTemplate != null);
                    LockRigView lockRig = RentLockRig(useGold, parent);
                    if (lockRig != null)
                    {
                        Color? tint = ResolveRigTint(lockColor, useGold);
                        int missing = _lockKeys.GetMissingKeys(lockColor);
                        lockRig.SetTint(tint);
                        lockRig.SetMissingKeys(missing);
                        _boardView.GetGeckoView(gecko.Id)?.SetEyesClosed(true, 0f);

                        LockRigEntry entry = new LockRigEntry
                        {
                            GeckoId = gecko.Id,
                            LockColor = lockColor,
                            LastMissing = missing,
                            IsGoldVariant = useGold,
                            LockRig = lockRig,
                        };

                        int ringCount = ComputeBodyChainRingCount(gecko.Cells.Count);
                        bool useGoldRing = ShouldUseGoldVariant(lockColor, chainRingGoldTemplate != null);
                        entry.IsGoldRingVariant = useGoldRing;
                        Color? ringTint = ResolveRigTint(lockColor, useGoldRing);
                        if (chainRingSilverTemplate != null || chainRingGoldTemplate != null)
                        {
                            for (int r = 0; r < ringCount; r++)
                            {
                                ChainRingView ring = RentChainRing(useGoldRing, parent);
                                if (ring != null)
                                {
                                    ring.SetTint(ringTint);
                                    entry.ChainRings.Add(ring);
                                }
                            }
                        }

                        _lockRigEntries.Add(entry);
                    }
                }

                if (_lockKeys.HasKey(gecko.Id, out string keyColor))
                {
                    bool useGold = ShouldUseGoldVariant(keyColor, keyRigGoldTemplate != null);
                    KeyRigView keyRig = RentKeyRig(useGold, parent);
                    if (keyRig != null)
                    {
                        keyRig.SetTint(ResolveRigTint(keyColor, useGold));
                        _keyRigEntries.Add(new KeyRigEntry
                        {
                            GeckoId = gecko.Id,
                            KeyColor = keyColor,
                            IsGoldVariant = useGold,
                            KeyRig = keyRig,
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
                    marker.SetColor(new Color(0.12f, 0.12f, 0.12f, 1f));
                    marker.SetMysteryCount(count);
                }

                _hiddenEntries.Add(new HiddenGeckoEntry
                {
                    GeckoId = gecko.Id,
                    LastCount = count,
                    Marker = marker,
                });
            }
        }

        private void BuildNested()
        {
            if (_nested == null)
            {
                return;
            }

            foreach (Gecko gecko in _board.Geckos)
            {
                if (!gecko.IsGone && _nested.TryPeekNext(gecko.Id, out InnerLayer next))
                {
                    _boardView.GetGeckoView(gecko.Id)?.SetNestedColor(ResolvePaletteColor(next.Color), PeekSecondNestedColor(gecko.Id));
                }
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
                Color softFill = Color.Lerp(baseColor, Color.white, FloorLightenAmount);
                marker.SetColor(softFill);
                marker.SetIconColor(baseColor);
                marker.SetIconVisible(false);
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
            // Dấu cơ chế đặt theo vị trí thế giới; xoay theo bảng nghiêng để nằm phẳng trên mặt bảng.
            GetContainer().rotation = _boardView.transform.rotation;
            float cellSize = metrics.CellSize;
            _lastCellSize = cellSize;
            _lastGridRect = metrics.GridRect;
            _lastPhaseOffset = _boardView.PhaseOffset;

            if (cellSize <= 0f)
            {
                return;
            }

            foreach (FrozenGeckoEntry entry in _frozenGeckoEntries)
            {
                entry.Marker.Place(_boardView.CellToWorld(entry.Cells[0], BoardView.GeckoY), cellSize);
            }

            foreach (FrozenHoleEntry entry in _frozenHoleEntries)
            {
                entry.Marker.Place(_boardView.CellToWorld(entry.Cell, BoardView.HoleY), cellSize);
            }

            float rockY = Mathf.Max(BoardView.HoleY, BoardView.TileY + (cellSize * RockYOffset));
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

            if (_lockRigEntries.Count > 0 || _keyRigEntries.Count > 0)
            {
                UpdateLockKeyRigs(cellSize);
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

                // Đứng đúng chỗ số giá trị trên thân (GeckoSkin.valuePositionT 0.42, rắn 2 ô 0.56) để che số tới khi lộ màu.
                int last = gv.JointCount - 1;
                float f = last * (last <= 1 ? HiddenBodyTShort : HiddenBodyT);
                int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, last);
                int i1 = Mathf.Min(i0 + 1, last);
                Vector3 pos = Vector3.Lerp(gv.GetJointPosition(i0), gv.GetJointPosition(i1), f - i0) + (BoardUp(gv) * hiddenYOffset);
                marker.Place(pos, hiddenSize);
            }
        }

        private void HandleFrozenGeckoCountChanged(int geckoId, int nextCount)
        {
            for (int i = _frozenGeckoEntries.Count - 1; i >= 0; i--)
            {
                FrozenGeckoEntry entry = _frozenGeckoEntries[i];
                if (entry.GeckoId != geckoId || nextCount == entry.LastCount)
                {
                    continue;
                }

                if (nextCount <= 0)
                {
                    _frozenGeckoEntries.RemoveAt(i);
                    _boardView.GetGeckoView(geckoId)?.SetFrozen(false);
                    EmitIceShatter(entry.Cells, BoardView.GeckoY, false);
                    entry.Marker.PlayIceBreak(() => _icePool.Return(entry.Marker));
                }
                else
                {
                    entry.LastCount = nextCount;
                    _frozenGeckoEntries[i] = entry;
                    UpdateIceCount(entry.Marker, nextCount, entry.MaxCount);
                }
            }
        }

        private void HandleFrozenHoleCountChanged(int holeId, int nextCount)
        {
            for (int i = _frozenHoleEntries.Count - 1; i >= 0; i--)
            {
                FrozenHoleEntry entry = _frozenHoleEntries[i];
                if (entry.HoleId != holeId || nextCount == entry.LastCount)
                {
                    continue;
                }

                if (nextCount <= 0)
                {
                    _frozenHoleEntries.RemoveAt(i);
                    _holeShatterCells[0] = entry.Cell;
                    EmitIceShatter(_holeShatterCells, BoardView.HoleY, true);
                    entry.Marker.PlayIceBreak(() => _holeIcePool.Return(entry.Marker));
                }
                else
                {
                    entry.LastCount = nextCount;
                    _frozenHoleEntries[i] = entry;
                    UpdateIceCount(entry.Marker, nextCount, entry.MaxCount);
                }
            }
        }

        private static void UpdateIceCount(MechanicMarker marker, int current, int maximum)
        {
            marker.SetCount(current);
            marker.TweenCrackAmount(IceVisual.CrackFor(current, maximum));
            marker.PunchIceCount();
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
                    BreakRockMarker(marker);
                }
                else
                {
                    bool decreased = rock.Count < entry.LastCount;
                    entry.LastCount = rock.Count;
                    _rockEntries[i] = entry;
                    if (marker != null)
                    {
                        marker.SetCount(rock.Count);
                        if (decreased)
                        {
                            marker.PlayRockChip();
                        }
                        else
                        {
                            marker.PlayPunch();
                        }
                    }
                }
            }
        }

        private void HandleBoardGeckoExited(ExitInfo info)
        {
            _lastExitInfo = info;
            _hasLastExit = true;
        }

        private void HandleBoardGeckoRemoved(Gecko gecko)
        {
            if (gecko == null)
            {
                return;
            }

            int geckoId = gecko.Id;

            for (int i = _frozenGeckoEntries.Count - 1; i >= 0; i--)
            {
                FrozenGeckoEntry entry = _frozenGeckoEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                _frozenGeckoEntries.RemoveAt(i);
                EmitIceShatter(entry.Cells, BoardView.GeckoY, false);
                if (entry.Marker != null)
                {
                    MechanicMarker marker = entry.Marker;
                    marker.PlayIceBreak(() => _icePool.Return(marker));
                }
            }

            for (int i = _hiddenEntries.Count - 1; i >= 0; i--)
            {
                HiddenGeckoEntry entry = _hiddenEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                _hiddenEntries.RemoveAt(i);
                BreakMarker(entry.Marker, _hiddenPool);
            }

            for (int i = _lockEntries.Count - 1; i >= 0; i--)
            {
                LockEntry entry = _lockEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                _lockEntries.RemoveAt(i);
                BreakMarker(entry.Marker, _lockPool);
            }

            for (int i = _keyEntries.Count - 1; i >= 0; i--)
            {
                KeyEntry entry = _keyEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                _keyEntries.RemoveAt(i);
                BreakMarker(entry.Marker, _keyPool);
            }

            for (int i = _lockRigEntries.Count - 1; i >= 0; i--)
            {
                LockRigEntry entry = _lockRigEntries[i];
                if (entry.GeckoId != geckoId)
                {
                    continue;
                }

                if (entry.LockRig != null)
                {
                    ReturnLockRig(entry.LockRig, entry.IsGoldVariant);
                    entry.LockRig = null;
                }

                FinalizeLockRigEntry(entry);
            }

            for (int i = _keyRigEntries.Count - 1; i >= 0; i--)
            {
                KeyRigEntry entry = _keyRigEntries[i];
                if (entry.GeckoId != geckoId || (entry.KeyRig != null && entry.KeyRig.IsFlying))
                {
                    continue;
                }

                _keyRigEntries.RemoveAt(i);
                ReturnKeyRig(entry.KeyRig, entry.IsGoldVariant);
            }
        }

        private void HandleLockKeyChanged()
        {
            if (_lockKeys == null)
            {
                return;
            }

            if (UseLockKeyRigs)
            {
                HandleLockKeyRigChanged();
                return;
            }

            for (int i = _lockEntries.Count - 1; i >= 0; i--)
            {
                LockEntry entry = _lockEntries[i];
                MechanicMarker marker = entry.Marker;

                if (!_lockKeys.IsLocked(entry.GeckoId, out string color))
                {
                    _lockEntries.RemoveAt(i);
                    _boardView.GetGeckoView(entry.GeckoId)?.SetEyesClosed(false, EyesOpenDuration);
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

        private void UpdateLockKeyRigs(float cellSize)
        {
            for (int i = 0; i < _lockRigEntries.Count; i++)
            {
                LockRigEntry entry = _lockRigEntries[i];
                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                bool alive = IsGeckoViewAliveForRig(gv);

                if (!alive)
                {
                    if (!entry.IsUnlocking)
                    {
                        SetLockRigEntryVisible(entry, false);
                    }

                    continue;
                }

                // T-105 (hướng A): ổ khóa đặt giữa thân thay vì ở đầu, vòng xích cổ của rig ôm thân tại đó.
                ResolveMidBodyPose(gv, out Vector3 headFloor, out Vector3 headForward);

                if (entry.LockRig != null)
                {
                    if (!entry.IsUnlocking && !entry.LockRig.gameObject.activeSelf)
                    {
                        entry.LockRig.gameObject.SetActive(true);
                    }

                    if (entry.LockRig.gameObject.activeSelf && !entry.LockRig.IsOpening)
                    {
                        entry.LockRig.Place(headFloor, headForward, cellSize);
                        entry.LastLockBodyPos = entry.LockRig.LockBodyWorldPosition;
                    }
                }

                for (int r = 0; r < entry.ChainRings.Count; r++)
                {
                    ChainRingView ring = entry.ChainRings[r];
                    if (ring == null)
                    {
                        continue;
                    }

                    int jointIdx = ChainRingJointIndex(r, entry.ChainRings.Count, gv.JointCount);
                    if (jointIdx < 1 || jointIdx >= gv.JointCount)
                    {
                        continue;
                    }

                    if (!entry.IsUnlocking && !ring.gameObject.activeSelf)
                    {
                        ring.gameObject.SetActive(true);
                    }

                    if (!ring.gameObject.activeSelf)
                    {
                        continue;
                    }

                    PlaceChainRingAtJoint(ring, gv, jointIdx, cellSize);
                }
            }

            float detachRadiusSqr = (cellSize * KeyDetachRadiusCells) * (cellSize * KeyDetachRadiusCells);
            for (int i = _keyRigEntries.Count - 1; i >= 0; i--)
            {
                KeyRigEntry entry = _keyRigEntries[i];
                KeyRigView keyRig = entry.KeyRig;
                if (keyRig == null || keyRig.IsFlying)
                {
                    continue;
                }

                GeckoView gv = _boardView.GetGeckoView(entry.GeckoId);
                if (entry.PendingLaunch)
                {
                    bool headHidden = gv != null && gv.Skin != null && gv.Skin.HeadModel != null
                        && !gv.Skin.HeadModel.gameObject.activeInHierarchy;
                    if (!IsGeckoViewAliveForRig(gv) || !gv.IsExiting || headHidden)
                    {
                        entry.PendingLaunch = false;
                        LaunchKeyFlight(entry, entry.ExitHoleWorldPos, entry.PrimaryLock, entry.AffectedLocks, entry.UnlocksColor, entry.NextMissing, cellSize);
                        continue;
                    }

                    Vector3 neckPos = ResolveNeckPose(gv, cellSize, out Vector3 headForward);
                    float dx = neckPos.x - entry.ExitHoleWorldPos.x;
                    float dz = neckPos.z - entry.ExitHoleWorldPos.z;
                    if ((dx * dx) + (dz * dz) <= detachRadiusSqr)
                    {
                        entry.PendingLaunch = false;
                        LaunchKeyFlight(entry, entry.ExitHoleWorldPos, entry.PrimaryLock, entry.AffectedLocks, entry.UnlocksColor, entry.NextMissing, cellSize);
                        continue;
                    }

                    if (!keyRig.gameObject.activeSelf)
                    {
                        keyRig.gameObject.SetActive(true);
                    }

                    keyRig.PlaceOnNeck(neckPos, headForward, cellSize);
                    continue;
                }

                if (!IsGeckoViewTrackable(gv))
                {
                    if (keyRig.gameObject.activeSelf)
                    {
                        keyRig.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!keyRig.gameObject.activeSelf)
                {
                    keyRig.gameObject.SetActive(true);
                }

                Vector3 carryNeckPos = ResolveNeckPose(gv, cellSize, out Vector3 carryForward);
                keyRig.PlaceOnNeck(carryNeckPos, carryForward, cellSize);
            }
        }

        private static Vector3 BoardUp(GeckoView gv) => gv.transform.parent != null ? gv.transform.parent.up : Vector3.up;

        private static void ResolveHeadPose(GeckoView gv, float cellSize, out Vector3 headFloorPos, out Vector3 headForward)
        {
            // "Xuống sàn" theo pháp tuyến bảng (bảng nghiêng theo camera).
            Vector3 up = BoardUp(gv);
            Transform headModel = gv.Skin != null ? gv.Skin.HeadModel : null;
            if (headModel != null && headModel.gameObject.activeInHierarchy)
            {
                headFloorPos = headModel.position - (up * (cellSize * HeadModelLiftCells));
                headForward = headModel.forward;
                return;
            }

            Vector3 headPos = gv.GetJointPosition(0);
            headFloorPos = headPos - (up * BoardView.GeckoY);
            headForward = gv.JointCount >= 2 ? headPos - gv.GetJointPosition(1) : Vector3.back;
        }

        private static Vector3 ResolveNeckPose(GeckoView gv, float cellSize, out Vector3 headForward)
        {
            ResolveHeadPose(gv, cellSize, out Vector3 headFloor, out headForward);
            Vector3 flatForward = Vector3.ProjectOnPlane(headForward, BoardUp(gv));
            if (flatForward.sqrMagnitude > 1e-6f)
            {
                flatForward.Normalize();
                return headFloor - (flatForward * (cellSize * KeyNeckLerp));
            }

            if (gv.JointCount >= 2)
            {
                Vector3 headPos = gv.GetJointPosition(0);
                Vector3 bodyPos = gv.GetJointPosition(1);
                Vector3 neck = Vector3.Lerp(headPos, bodyPos, KeyNeckLerp);
                neck.y = headFloor.y;
                return neck;
            }

            return headFloor;
        }

        // Rải vòng xích đều 2 bên ổ khóa (ổ ở giữa thân): 1 vòng ở 1/4 thân, 2 vòng ở 1/5 và 4/5.
        private static int ChainRingJointIndex(int ring, int ringCount, int jointCount)
        {
            float t = ringCount <= 1 ? 0.25f : Mathf.Lerp(0.2f, 0.8f, ring / (float)(ringCount - 1));
            return Mathf.Clamp(Mathf.RoundToInt(t * (jointCount - 1)), 1, jointCount - 1);
        }

        // Điểm sàn và hướng "về phía đầu" tại khớp giữa thân (để LockRigView.Place đặt ổ khóa giữa thân).
        private static void ResolveMidBodyPose(GeckoView gv, out Vector3 floorPos, out Vector3 forward)
        {
            Vector3 up = BoardUp(gv);
            int mid = gv.JointCount / 2;
            Vector3 pos = gv.GetJointPosition(mid);
            floorPos = pos - (up * BoardView.GeckoY);
            forward = mid > 0 ? gv.GetJointPosition(mid - 1) - pos : Vector3.back;
        }

        private static void PlaceChainRingAtJoint(ChainRingView ring, GeckoView gv, int jointIdx, float cellSize)
        {
            Vector3 cur = gv.GetJointPosition(jointIdx);
            Vector3 prev = gv.GetJointPosition(jointIdx - 1);
            Vector3 up = BoardUp(gv);
            Vector3 dIn = Vector3.ProjectOnPlane(cur - prev, up);
            if (dIn.sqrMagnitude > 1e-6f)
            {
                dIn.Normalize();
            }
            else
            {
                dIn = Vector3.forward;
            }

            Vector3 ringPos = cur - (up * BoardView.GeckoY);
            Vector3 tangent = dIn;

            if (jointIdx + 1 < gv.JointCount)
            {
                Vector3 next = gv.GetJointPosition(jointIdx + 1);
                Vector3 dOut = Vector3.ProjectOnPlane(next - cur, up);
                if (dOut.sqrMagnitude > 1e-6f)
                {
                    dOut.Normalize();
                    Vector3 sum = dIn + dOut;
                    if (sum.sqrMagnitude > 1e-6f)
                    {
                        tangent = sum.normalized;
                    }

                    // Tại góc rẽ 90°: dIn và dOut vuông góc nên vòng xích tự nghiêng 45° theo tangent,
                    // dịch nhẹ vào lòng góc để ôm khít đoạn ống thân bo cong của GeckoSkin.
                    if (Vector3.Dot(dIn, dOut) < CornerDotThreshold)
                    {
                        Vector3 inward = dOut - dIn;
                        if (inward.sqrMagnitude > 1e-6f)
                        {
                            ringPos += inward.normalized * (cellSize * CornerInsetRatio);
                        }
                    }
                }
            }

            ring.Place(ringPos, tangent, cellSize);
        }

        private void HandleLockKeyRigChanged()
        {
            float cellSize = _boardView != null && _boardView.CellSize > 0f ? _boardView.CellSize : 1f;

            // 1. Xử lý các chìa vừa được dùng khi tắc kè mang chìa chui vào lỗ.
            for (int i = _keyRigEntries.Count - 1; i >= 0; i--)
            {
                KeyRigEntry keyEntry = _keyRigEntries[i];
                if (keyEntry.IsConsumed || _lockKeys.HasKey(keyEntry.GeckoId, out _))
                {
                    continue;
                }

                keyEntry.IsConsumed = true;

                Vector3 holeMouthPos;
                bool waitForHoleMouth = false;
                if (_hasLastExit && _lastExitInfo.GeckoId == keyEntry.GeckoId)
                {
                    holeMouthPos = _boardView.CellToWorld(_lastExitInfo.HoleCell, BoardView.HoleY + (cellSize * KeyHoleMouthLiftRatio));
                    GeckoView exitingGv = _boardView.GetGeckoView(keyEntry.GeckoId);
                    waitForHoleMouth = exitingGv != null && exitingGv.IsExiting && IsGeckoViewAliveForRig(exitingGv);
                    _hasLastExit = false;
                }
                else
                {
                    holeMouthPos = keyEntry.KeyRig != null ? keyEntry.KeyRig.KeyWorldPosition : Vector3.zero;
                }

                int nextMissing = _lockKeys.GetMissingKeys(keyEntry.KeyColor);
                bool unlocksColor = nextMissing <= 0;

                List<LockRigEntry> affectedLocks = new List<LockRigEntry>(2);
                for (int l = 0; l < _lockRigEntries.Count; l++)
                {
                    LockRigEntry lockEntry = _lockRigEntries[l];
                    if (lockEntry.LockColor != keyEntry.KeyColor || lockEntry.IsUnlocking)
                    {
                        continue;
                    }

                    if (unlocksColor)
                    {
                        lockEntry.IsUnlocking = true;
                        lockEntry.LastMissing = 0;
                    }
                    else
                    {
                        lockEntry.LastMissing = nextMissing;
                    }

                    affectedLocks.Add(lockEntry);
                }

                if (affectedLocks.Count == 0)
                {
                    _keyRigEntries.RemoveAt(i);
                    ReturnKeyRig(keyEntry.KeyRig, keyEntry.IsGoldVariant);
                    continue;
                }

                LockRigEntry primaryLock = FindNearestLockEntry(affectedLocks, holeMouthPos);
                if (waitForHoleMouth)
                {
                    // Chờ cổ tắc kè (mang dây + chìa) trượt tới đúng miệng lỗ rồi mới tách chìa bay (khớp cả khi chui đầu lẫn chui đuôi).
                    keyEntry.PendingLaunch = true;
                    keyEntry.ExitHoleWorldPos = holeMouthPos;
                    keyEntry.PrimaryLock = primaryLock;
                    keyEntry.AffectedLocks = affectedLocks;
                    keyEntry.UnlocksColor = unlocksColor;
                    keyEntry.NextMissing = nextMissing;
                }
                else
                {
                    LaunchKeyFlight(keyEntry, holeMouthPos, primaryLock, affectedLocks, unlocksColor, nextMissing, cellSize);
                }
            }

            // 2. Phòng hờ trường hợp ổ khóa mở không qua chìa (ví dụ cheat / gọi trực tiếp model).
            for (int i = _lockRigEntries.Count - 1; i >= 0; i--)
            {
                LockRigEntry lockEntry = _lockRigEntries[i];
                if (lockEntry.IsUnlocking)
                {
                    continue;
                }

                if (!_lockKeys.IsLocked(lockEntry.GeckoId, out string lockColor))
                {
                    lockEntry.IsUnlocking = true;
                    lockEntry.LastMissing = 0;
                    TriggerLockOpenAndChainBreak(lockEntry, cellSize);
                    continue;
                }

                int missing = _lockKeys.GetMissingKeys(lockColor);
                if (missing != lockEntry.LastMissing)
                {
                    lockEntry.LastMissing = missing;
                    lockEntry.LockRig?.PlayPartialKeyHit(missing);
                }
            }
        }

        private void LaunchKeyFlight(
            KeyRigEntry keyEntry,
            Vector3 holeMouthPos,
            LockRigEntry primaryLock,
            List<LockRigEntry> affectedLocks,
            bool unlocksLock,
            int nextMissing,
            float cellSize)
        {
            _keyRigEntries.Remove(keyEntry);

            KeyRigView keyRig = keyEntry.KeyRig;
            Color metalColor = ResolveLockColor(keyEntry.KeyColor);

            Action handleInserted = () =>
            {
                AudioManager.Play(SoundId.KeyInsert);

                if (unlocksLock)
                {
                    for (int i = 0; i < affectedLocks.Count; i++)
                    {
                        TriggerLockOpenAndChainBreak(affectedLocks[i], cellSize);
                    }
                }
                else
                {
                    for (int i = 0; i < affectedLocks.Count; i++)
                    {
                        LockRigEntry lockEntry = affectedLocks[i];
                        if (lockEntry.LockRig != null
                            && !lockEntry.LockRig.IsOpening
                            && lockEntry.LockRig.gameObject.activeInHierarchy)
                        {
                            lockEntry.LockRig.PlayPartialKeyHit(nextMissing);
                            _lockKeyFx?.EmitKeyPartialHit(lockEntry.LockRig.LockBodyWorldPosition, metalColor, cellSize);
                        }
                    }
                }
            };

            if (keyRig == null)
            {
                handleInserted();
                return;
            }

            if (!keyRig.gameObject.activeSelf)
            {
                keyRig.gameObject.SetActive(true);
            }

            bool isGoldKey = keyEntry.IsGoldVariant;
            keyRig.PlayFlyAndInsert(
                holeMouthPos,
                () => primaryLock.LockRig != null && primaryLock.LockRig.gameObject.activeInHierarchy
                    ? primaryLock.LockRig.LockBodyWorldPosition
                    : primaryLock.LastLockBodyPos,
                cellSize,
                pos => _lockKeyFx?.EmitKeySparkle(pos, metalColor, cellSize),
                handleInserted,
                () => ReturnKeyRig(keyRig, isGoldKey));
        }

        private void TriggerLockOpenAndChainBreak(LockRigEntry entry, float cellSize)
        {
            Color metalColor = ResolveLockColor(entry.LockColor);
            LockRigView lockRig = entry.LockRig;
            bool isGoldLock = entry.IsGoldVariant;

            Action onLockPopped = () =>
            {
                AudioManager.Play(SoundId.LockOpen);
                AudioManager.Play(SoundId.ChainBreak);
                _boardView?.GetGeckoView(entry.GeckoId)?.SetEyesClosed(false, EyesOpenDuration);

                if (_lockKeyFx != null)
                {
                    Vector3 lockPos = lockRig != null ? lockRig.LockBodyWorldPosition : entry.LastLockBodyPos;
                    Vector3 neckPos = lockRig != null ? lockRig.NeckWorldPosition : entry.LastLockBodyPos;
                    _lockKeyFx.EmitLockOpenFlash(lockPos, neckPos, metalColor, cellSize);
                }

                StartChainWaveSequence(entry, metalColor, cellSize);
            };

            if (lockRig != null && lockRig.gameObject.activeInHierarchy)
            {
                lockRig.PlayOpenAndBreak(
                    onLockPopped,
                    () =>
                    {
                        ReturnLockRig(lockRig, isGoldLock);
                        if (entry.LockRig == lockRig)
                        {
                            entry.LockRig = null;
                        }
                    });
            }
            else
            {
                if (lockRig != null)
                {
                    ReturnLockRig(lockRig, isGoldLock);
                    entry.LockRig = null;
                }

                onLockPopped();
            }
        }

        private void StartChainWaveSequence(LockRigEntry entry, Color metalColor, float cellSize)
        {
            int ringCount = entry.ChainRings.Count;
            if (ringCount == 0)
            {
                FinalizeLockRigEntry(entry);
                return;
            }

            float stepDelay = ringCount > 1
                ? Mathf.Clamp(ChainWaveTotalDuration / ringCount, ChainWaveMinStep, ChainWaveMaxStep)
                : 0.08f;
            float halfStep = stepDelay * 0.45f;
            bool isGoldRing = entry.IsGoldRingVariant;
            Vector3 prevWavePos = entry.LockRig != null
                ? entry.LockRig.NeckWorldPosition + (Vector3.up * (cellSize * 0.35f))
                : entry.LastLockBodyPos;

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            _activeLockSequences.Add(seq);

            for (int r = 0; r < ringCount; r++)
            {
                ChainRingView ring = entry.ChainRings[r];
                int ringIndex = r;
                seq.AppendInterval(halfStep);
                seq.AppendCallback(() =>
                {
                    if (ring != null && ring.gameObject.activeInHierarchy)
                    {
                        Vector3 center = ring.GetCenterWorldPosition(cellSize);
                        _lockKeyFx?.EmitWaveGlow(Vector3.Lerp(prevWavePos, center, 0.5f), cellSize);
                    }
                });

                seq.AppendInterval(stepDelay - halfStep);
                seq.AppendCallback(() =>
                {
                    if (ring != null && ring.gameObject.activeInHierarchy)
                    {
                        Vector3 center = ring.GetCenterWorldPosition(cellSize);
                        prevWavePos = center;
                        _lockKeyFx?.EmitWaveGlow(center, cellSize);
                        _lockKeyFx?.EmitChainRingBreak(center, ring.LastTangent, metalColor, cellSize);
                        AudioManager.PlayPitched(SoundId.ChainBreak, Mathf.Min(1.28f, 0.94f + (ringIndex * 0.045f)));
                        ring.PlaySnap(() => ReturnChainRing(ring, isGoldRing));
                    }
                    else if (ring != null)
                    {
                        ReturnChainRing(ring, isGoldRing);
                    }
                });
            }

            seq.AppendInterval(0.06f);
            seq.OnComplete(() => FinalizeLockRigEntry(entry));
            seq.OnKill(() => _activeLockSequences.Remove(seq));
        }

        private void FinalizeLockRigEntry(LockRigEntry entry)
        {
            for (int i = 0; i < entry.ChainRings.Count; i++)
            {
                ChainRingView ring = entry.ChainRings[i];
                if (ring != null)
                {
                    ReturnChainRing(ring, entry.IsGoldRingVariant);
                }
            }

            entry.ChainRings.Clear();
            _lockRigEntries.Remove(entry);
        }

        private void EnsureLockKeyFx()
        {
            if (_lockKeyFx != null || lockKeyFxTemplate == null)
            {
                return;
            }

            // Nếu đã đặt sẵn làm object con trong scene thì tái dùng trực tiếp; nếu gán prefab asset thì dựng 1 bản duy nhất lúc Init màn.
            _lockKeyFx = lockKeyFxTemplate.gameObject.scene.IsValid()
                ? lockKeyFxTemplate
                : Instantiate(lockKeyFxTemplate, GetContainer());
            _lockKeyFx.transform.position = Vector3.zero;
            _lockKeyFx.transform.rotation = Quaternion.identity;
            _lockKeyFx.transform.localScale = Vector3.one;
            _lockKeyFx.gameObject.SetActive(true);
        }

        private void KillActiveLockSequences()
        {
            for (int i = _activeLockSequences.Count - 1; i >= 0; i--)
            {
                Sequence seq = _activeLockSequences[i];
                _activeLockSequences.RemoveAt(i);
                if (seq != null && seq.IsActive())
                {
                    seq.Kill();
                }
            }

            _activeLockSequences.Clear();
        }

        private static bool ShouldUseGoldVariant(string lockColor, bool hasGoldTemplate)
        {
            if (!hasGoldTemplate)
            {
                return false;
            }

            return lockColor != MechanicKeys.LockSilver && lockColor != MechanicKeys.LockBronze;
        }

        private Color? ResolveRigTint(string lockColor, bool usingGoldVariant)
        {
            if (lockColor == MechanicKeys.LockBronze)
            {
                return lockBronze;
            }

            if (lockColor == MechanicKeys.LockSilver)
            {
                return null;
            }

            return usingGoldVariant ? (Color?)null : lockGold;
        }

        private static int ComputeBodyChainRingCount(int cellCount)
        {
            if (cellCount <= 1)
            {
                return 0;
            }

            // Hướng A (T-105): tối đa 2 vòng thưa để không rối; thân ngắn chỉ còn vòng của ổ khóa.
            return cellCount >= 4 ? 2 : 0;
        }

        private LockRigView RentLockRig(bool useGold, Transform parent)
        {
            if (useGold && lockRigGoldTemplate != null)
            {
                return _lockRigGoldPool.Rent(lockRigGoldTemplate, parent);
            }

            return _lockRigSilverPool.Rent(lockRigSilverTemplate, parent);
        }

        private void ReturnLockRig(LockRigView lockRig, bool isGold)
        {
            if (lockRig == null)
            {
                return;
            }

            if (isGold)
            {
                _lockRigGoldPool.Return(lockRig);
            }
            else
            {
                _lockRigSilverPool.Return(lockRig);
            }
        }

        private KeyRigView RentKeyRig(bool useGold, Transform parent)
        {
            if (useGold && keyRigGoldTemplate != null)
            {
                return _keyRigGoldPool.Rent(keyRigGoldTemplate, parent);
            }

            return _keyRigSilverPool.Rent(keyRigSilverTemplate, parent);
        }

        private void ReturnKeyRig(KeyRigView keyRig, bool isGold)
        {
            if (keyRig == null)
            {
                return;
            }

            if (isGold)
            {
                _keyRigGoldPool.Return(keyRig);
            }
            else
            {
                _keyRigSilverPool.Return(keyRig);
            }
        }

        private ChainRingView RentChainRing(bool useGold, Transform parent)
        {
            if (useGold && chainRingGoldTemplate != null)
            {
                return _chainRingGoldPool.Rent(chainRingGoldTemplate, parent);
            }

            return _chainRingSilverPool.Rent(chainRingSilverTemplate, parent);
        }

        private void ReturnChainRing(ChainRingView ring, bool isGold)
        {
            if (ring == null)
            {
                return;
            }

            if (isGold)
            {
                _chainRingGoldPool.Return(ring);
            }
            else
            {
                _chainRingSilverPool.Return(ring);
            }
        }

        private static void SetLockRigEntryVisible(LockRigEntry entry, bool visible)
        {
            if (entry.LockRig != null && entry.LockRig.gameObject.activeSelf != visible)
            {
                entry.LockRig.gameObject.SetActive(visible);
            }

            for (int i = 0; i < entry.ChainRings.Count; i++)
            {
                ChainRingView ring = entry.ChainRings[i];
                if (ring != null && ring.gameObject.activeSelf != visible)
                {
                    ring.gameObject.SetActive(visible);
                }
            }
        }

        private static LockRigEntry FindNearestLockEntry(List<LockRigEntry> entries, Vector3 fromPos)
        {
            LockRigEntry best = entries[0];
            float bestDistSqr = float.MaxValue;
            for (int i = 0; i < entries.Count; i++)
            {
                LockRigEntry candidate = entries[i];
                Vector3 pos = candidate.LockRig != null ? candidate.LockRig.LockBodyWorldPosition : candidate.LastLockBodyPos;
                float distSqr = (pos - fromPos).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = candidate;
                }
            }

            return best;
        }

        private static bool IsGeckoViewAliveForRig(GeckoView gv)
        {
            return gv != null
                && gv.gameObject.activeInHierarchy
                && gv.JointCount > 0;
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
                        entry.Marker.SetMysteryCount(nextCount);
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
            Color? next = _nested.TryPeekNext(geckoId, out InnerLayer layer) ? ResolvePaletteColor(layer.Color) : (Color?)null;
            _boardView.GetGeckoView(geckoId)?.RevealNested(next, PeekSecondNestedColor(geckoId));
        }

        /// <summary>Màu lớp thứ hai từ ngoài vào (sau lớp kế tiếp) – tắc kè ≥ 3 màu vẽ thêm dải nhỏ phía đuôi trong dải lưng.</summary>
        private Color? PeekSecondNestedColor(int geckoId)
        {
            IReadOnlyList<InnerLayer> layers = _nested.GetLayers(geckoId);
            return layers.Count >= 2 ? ResolvePaletteColor(layers[1].Color) : (Color?)null;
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
            if (_rocks != null)
            {
                IReadOnlyList<RockState> rocks = _rocks.Rocks;
                for (int i = _rockEntries.Count - 1; i >= 0; i--)
                {
                    RockEntry entry = _rockEntries[i];
                    if (entry.RockIndex < 0 || entry.RockIndex >= rocks.Count || rocks[entry.RockIndex].IsBroken)
                    {
                        _rockEntries.RemoveAt(i);
                        BreakRockMarker(entry.Marker);
                    }
                    else
                    {
                        int count = rocks[entry.RockIndex].Count;
                        if (count != entry.LastCount)
                        {
                            bool decreased = count < entry.LastCount;
                            entry.LastCount = count;
                            _rockEntries[i] = entry;
                            if (entry.Marker != null)
                            {
                                entry.Marker.SetCount(count);
                                if (decreased)
                                {
                                    entry.Marker.PlayRockChip();
                                }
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
                            entry.Marker.SetMysteryCount(count);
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

        private void BreakRockMarker(MechanicMarker marker)
        {
            if (marker == null)
            {
                return;
            }

            if (!marker.HasRockDebris)
            {
                EmitRockShatter(marker.transform.position);
            }

            marker.PlayRockBreak(() => _rockPool.Return(marker));
        }

        private void EmitIceShatter(IReadOnlyList<Cell> cells, float y, bool hole)
        {
            int count = ReserveIceParticles(hole ? 20 : Mathf.Clamp(cells.Count * 8, 24, 48));
            float size = _boardView.CellSize;
            float height = y + size * (hole ? 0.4f : 0.72f);
            for (int i = 0; i < count; i++)
            {
                Cell cell = cells[(i * cells.Count) / count];
                Vector3 center = _boardView.CellToWorld(cell, height);
                Vector2 direction = Random.insideUnitCircle.normalized;
                Vector3 offset = new Vector3(direction.x, 0f, direction.y);
                var particle = new ParticleSystem.EmitParams
                {
                    position = center + offset * (size * Random.Range(0.02f, 0.32f)),
                    velocity = (offset * Random.Range(1.2f, 3.8f) + Vector3.up * Random.Range(0.2f, 0.9f)) * size,
                    startColor = iceShatterColor * Random.Range(0.72f, 1.15f),
                    startSize = size * Random.Range(0.15f, 0.3f) * (hole ? 0.8f : 1f),
                    startLifetime = Random.Range(0.4f, 0.6f),
                    rotation3D = Random.insideUnitSphere * 180f,
                    angularVelocity3D = Random.insideUnitSphere * 480f,
                };
                iceShatter.Emit(particle, 1);
            }
        }

        private int ReserveIceParticles(int desired)
        {
            if (iceShatter == null)
            {
                return 0;
            }

            if (_particleFrame != Time.frameCount)
            {
                _particleFrame = Time.frameCount;
                _iceParticlesThisFrame = 0;
            }

            int remaining = iceShatter.main.maxParticles - iceShatter.particleCount;
            int count = IceVisual.ClampEmitCount(Mathf.Min(desired, remaining), _iceParticlesThisFrame, IceVisual.MaxParticlesPerFrame);
            _iceParticlesThisFrame += count;
            return count;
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

            if (_lockKeyFx != null)
            {
                _lockKeyFx.ClearAll();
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
