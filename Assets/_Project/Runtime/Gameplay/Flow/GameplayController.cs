using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ điều khiển luồng màn chơi: nạp dữ liệu màn/tranh, dựng và nối các model thuần với view,
    /// chạy tick mô phỏng <see cref="WormSim"/> trong <see cref="Update"/>, đánh giá thắng/thua và phát sự kiện.
    /// </summary>
    public class GameplayController : MonoBehaviour, IGamePause
    {
        [Header("Views")]
        [SerializeField] private GameplayLayout layout;
        [SerializeField] private BoardView boardView;
        [SerializeField] private MechanicsView mechanicsView;
        [SerializeField] private PictureView pictureView;
        [SerializeField] private TrayView trayView;
        [SerializeField] private WormView wormView;
        [SerializeField] private DragController drag;

        private const float FullTrayFeedbackCooldown = 0.6f;
        private float _nextFullTrayFeedbackTime;

        private readonly List<string> _validationErrors = new List<string>();
        private readonly List<Cell> _exposedScratch = new List<Cell>();
        private readonly List<Gecko> _boosterGeckoScratch = new List<Gecko>();
        private readonly List<Cell> _clearColorCellsScratch = new List<Cell>();
        private Func<bool> _hasTraySpaceFunc;

        private LevelDatabase _levels;
        private Camera _camera;
        private ISaveService _save;
        private ProgressSave _progress;
        private LevelData _playTestLevel;
        private LevelData _currentLevelData;
        private PictureData _currentPictureData;
        private BoardModel _board;
        private int _phaseIndex;
        private Color[] _geckoPalette;
        private PictureModel _picture;
        private TrayModel _tray;
        private WormSim _sim;
        private Color[] _palette;

        private int _currentLevelIndex;
        private int _initialPixels;
        private bool _currentLevelHard;
        private bool _isPlayTest;
        private bool _usedBooster;
        private int _maxTrayOccupied;
        private int _lastWinStars;
        private GameState _state = GameState.Paused;
        private GameOutcome _lastOutcome = GameOutcome.None;
        private bool _wasSimBusy;
        private const float IdleEvaluateInterval = 1f;
        // Chuyển phase: nghỉ cho thấy bảng trống, rồi bảng cũ trượt ra / bảng mới trượt vào (giây).
        private const float PhaseEmptyPauseSeconds = 0.25f;
        private const float PhaseSlideOutSeconds = 0.3f;
        private const float PhaseSlideInSeconds = 0.4f;
        private const float Speed2xFactor = 2f;
        private const float EndgameSpeedFactor = 2f;
        private const float EatPitchResetDelay = 0.35f;
        private const float EatPitchStep = 0.055f;
        private const float EatPitchMin = 0.95f;
        private const float EatPitchMax = 1.25f;
        private const float ExitComboWindow = 2.5f;
        private const float ExitComboPitchStep = 0.06f;
        private const int ExitComboPitchMaxSteps = 8;
        // Rung màn hình khi rắn chui hết vào lỗ: nền + thêm theo combo (đơn vị thế giới, màn cao ~26 đơn vị).
        private const float ExitShakeStrength = 0.07f;
        private const float ExitShakeComboStep = 0.025f;
        private const int ExitShakeMaxSteps = 4;
        private const float ExitShakeDuration = 0.18f;
        private const int PraiseTierCount = 5;
        private const float WinSlowMoScale = 0.3f;
        private const float WinSlowMoDrop = 0.06f;
        private const float WinSlowMoRecover = 0.3f;
        private const float ClearColorGeckoStagger = 0.06f;
        private const float ClearColorGeckoFlashDuration = 0.1f;
        private const float ClearColorMaxPixelDuration = 0.8f;
        private const float ClearColorMaxPixelStagger = 0.02f;
        private const float ClearColorSoundMinInterval = 0.05f;
        private const float ClearColorPitchStart = 1f;
        private const float ClearColorPitchEnd = 1.5f;
        private static readonly int[] StepSemitones = { 0, 2, 4, 7, 9, 12, 14, 16, 19 };
        private readonly ComboCounter _exitCombo = new ComboCounter(ExitComboWindow);
        private Sequence _slowMoSequence;
        private Sequence _clearColorSequence;
        private Tween _phaseDelayTween;
        private bool _phaseTransition;
        private float _timeScaleBeforeSlowMo = 1f;
        private float _idleEvaluateTimer;
        private bool _pendingEvaluate;
        private bool _dragSubscribed;
        private bool _screenChangedSubscribed;
        private float _speedMultiplier = 1f;
        private bool _endgameBoostEligible;
        private bool _endgameSpeedBoost;
        private float _lastEatAudioTime;
        private int _eatPitchStreak;
        private int _dragStepCount;
        private FrozenGeckoMechanic _frozenGeckoMech;
        private FrozenHoleMechanic _frozenHoleMech;
        private RockMechanic _rockMech;

        /// <summary>Chỉ số màn chơi đang nạp (0-based).</summary>
        public int CurrentLevelIndex => _currentLevelIndex;

        /// <summary>Đúng nếu màn chơi đang nạp được đánh dấu màn khó.</summary>
        public bool CurrentLevelHard => _currentLevelHard;

        /// <summary>Chỉ số màn chơi đã lưu trong tiến trình (0-based, đã kẹp vào <c>0..LevelCount-1</c>).</summary>
        public int SavedLevelIndex
        {
            get
            {
                int count = LevelCount;
                if (count <= 0)
                {
                    return 0;
                }

                int raw = _progress != null ? _progress.currentLevel : _currentLevelIndex;
                return Mathf.Clamp(raw, 0, count - 1);
            }
        }

        /// <summary>Chỉ số màn cao nhất đã thắng trong save (-1 nếu chưa thắng màn nào hoặc không có save).</summary>
        public int HighestCompletedLevel => _progress != null ? _progress.highestCompleted : -1;

        /// <summary>Tổng số sao đã đạt trên mọi màn trong save.</summary>
        public int TotalStars => _progress != null ? _progress.TotalStars : 0;

        /// <summary>Số sao đạt được ở lần thắng gần nhất của ván hiện tại (0..3).</summary>
        public int LastWinStars => _lastWinStars;

        /// <summary>Số ô khay bị chiếm đồng thời cao nhất đã ghi nhận trong ván hiện tại.</summary>
        public int MaxTrayOccupied => _maxTrayOccupied;

        /// <summary>Đúng nếu đã dùng ít nhất một booster trong ván hiện tại (chừa sẵn cho T-028).</summary>
        public bool UsedBooster => _usedBooster;

        /// <summary>Đúng nếu đang chạy màn Play-test được nạp trực tiếp từ Level Editor.</summary>
        public bool IsPlayTest => _isPlayTest;

        /// <summary>Tổng số màn chơi hiện có trong <see cref="LevelDatabase"/>.</summary>
        public int LevelCount => _levels != null ? _levels.LevelCount : 0;

        /// <summary>Trạng thái hiện tại của màn chơi (Playing / Paused / Won / Lost).</summary>
        public GameState State => _state;

        /// <summary>Ván chơi đang ở trạng thái Playing và nhận thao tác.</summary>
        public bool IsPlaying => _state == GameState.Playing;

        /// <summary>Kết quả thắng / thua gần nhất của màn chơi hiện tại.</summary>
        public GameOutcome LastOutcome => _lastOutcome;

        /// <summary>Số pixel chưa bị ăn còn lại trên bức tranh hiện tại.</summary>
        public int PixelsLeft => _picture != null ? _picture.PixelsLeft : 0;

        /// <summary>Tiến độ hoàn thành bức tranh trong khoảng 0..1 (<c>1 - PixelsLeft / initialPixels</c>).</summary>
        public float PictureProgress
        {
            get
            {
                if (_picture == null)
                {
                    return 0f;
                }

                if (_initialPixels <= 0)
                {
                    return 1f;
                }

                return Mathf.Clamp01(1f - ((float)_picture.PixelsLeft / _initialPixels));
            }
        }

        /// <summary>Số màu trong bảng màu của bức tranh hiện tại.</summary>
        public int PaletteCount =>
            _currentPictureData != null && _currentPictureData.palette != null
                ? _currentPictureData.palette.Count
                : 0;

        /// <summary>Đúng nếu khay hiện tại vẫn còn ít nhất một ô đang khóa có thể mở thêm.</summary>
        public bool HasLockedTraySlot => _tray != null && _tray.UnlockedCount < TrayModel.MaxSlots;

        /// <summary>Dữ liệu màn chơi hiện đang nạp (dùng cho intro / tutorial).</summary>
        public LevelData CurrentLevelData => _currentLevelData;

        /// <summary>Dữ liệu tranh pixel hiện đang nạp.</summary>
        public PictureData CurrentPictureData => _currentPictureData;

        /// <summary>Model bảng tắc kè đang chạy của màn hiện tại.</summary>
        public BoardModel Board => _board;

        /// <summary>Chỉ số phase đang chơi (0-based).</summary>
        public int PhaseIndex => _phaseIndex;

        /// <summary>Đang chạy hoạt ảnh chuyển phase (kéo thả bị khóa, chưa đánh giá luật).</summary>
        public bool IsPhaseTransition => _phaseTransition;

        /// <summary>Tổng số phase của màn hiện tại.</summary>
        public int PhaseCount => _currentLevelData?.PhaseCount ?? 1;

        /// <summary>Model bức tranh pixel đang chạy của màn hiện tại.</summary>
        public PictureModel Picture => _picture;

        /// <summary>Model khay chờ đang chạy của màn hiện tại.</summary>
        public TrayModel Tray => _tray;

        /// <summary>Bộ mô phỏng tắc kè ăn pixel đang chạy của màn hiện tại.</summary>
        public WormSim Sim => _sim;

        /// <summary>View bảng tắc kè của màn hiện tại.</summary>
        public BoardView BoardView => boardView;

        /// <summary>View bức tranh pixel của màn hiện tại.</summary>
        public PictureView PictureView => pictureView;

        /// <summary>Thời gian (giây thật) hiệu ứng ráp tranh của lần thắng gần nhất; popup thắng đợi hết rồi mới mở.</summary>
        public float WinRevealSeconds { get; private set; }

        /// <summary>View khay chờ của màn hiện tại.</summary>
        public TrayView TrayView => trayView;

        /// <summary>Controller kéo thả tắc kè của màn hiện tại.</summary>
        public DragController Drag => drag;

        /// <summary>Bộ bố cục màn chơi và camera orthographic.</summary>
        public GameplayLayout Layout => layout;

        /// <summary>Camera gameplay hiện tại (ưu tiên camera do Bootstrap truyền, dự phòng từ <see cref="GameplayLayout"/>).</summary>
        public Camera GameplayCamera => _camera != null ? _camera : (layout != null ? layout.GameplayCamera : null);

        /// <summary>Phát ra sau khi một màn chơi được nạp xong và chuyển sang trạng thái chơi (tham số: chỉ số màn 0-based).</summary>
        public event Action<int> LevelStarted;

        /// <summary>Phát ra khi bảng phase kế được dựng (tham số: phase hiện tại tính từ 1, tổng số phase).</summary>
        public event Action<int, int> PhaseStarted;

        /// <summary>Phát ra khi màn chơi kết thúc với kết quả <see cref="GameOutcome.Won"/>, <see cref="GameOutcome.TrayFull"/> hoặc <see cref="GameOutcome.NoMoves"/>.</summary>
        public event Action<GameOutcome> LevelEnded;

        /// <summary>Chuyển tiếp lý do chặn thao tác kéo từ <see cref="DragController.Blocked"/> để hiển thị toast.</summary>
        public event Action<StepBlock> MoveBlocked;

        /// <summary>Phát ra khi người chơi đưa tắc kè chui lỗ liên tiếp từ 2 con trở lên (tham số: bậc lời khen 0..3, điểm màn hình của miệng lỗ – null khi không tính được).</summary>
        public event Action<int, Vector2?> Praised;

        /// <summary>Phát ra khi người chơi bật / tắt tốc độ 2x trên HUD.</summary>
        public event Action<bool> Speed2xChanged;

        /// <summary>Phát ra khi kho booster trong save thay đổi từ bên ngoài (ví dụ Cheat) để <see cref="BoosterBar"/> làm mới.</summary>
        public event Action BoostersChanged;

        /// <summary>Hệ số tốc độ người chơi đang chọn (1x hoặc 2x).</summary>
        public float SpeedMultiplier => _speedMultiplier;

        /// <summary>Đúng nếu đang tự động nhân đôi tốc độ cuối màn (còn ≤ số ô khay ở phase cuối, chắc chắn thắng).</summary>
        public bool IsEndgameSpeedBoost => _endgameSpeedBoost;

        /// <summary>Hệ số tốc độ thực tế áp lên mô phỏng & tia bay (1x / 2x bình thường, tự nhân đôi thành 2x / 4x ở cuối màn).</summary>
        public float EffectiveSpeedMultiplier => _speedMultiplier * (_endgameSpeedBoost ? EndgameSpeedFactor : 1f);

        /// <summary>Đúng nếu đang bật chế độ tăng tốc 2x.</summary>
        public bool IsSpeed2x => _speedMultiplier > 1.01f;

        /// <summary>Bật / tắt nhanh chế độ tốc độ 2x cho mô phỏng sâu ăn tranh và tia sao băng.</summary>
        public void ToggleSpeed2x()
        {
            SetSpeed2x(!IsSpeed2x);
        }

        /// <summary>Đặt chế độ tốc độ 2x (<c>true</c> = 2x, <c>false</c> = 1x).</summary>
        public void SetSpeed2x(bool enabled)
        {
            float target = enabled ? Speed2xFactor : 1f;
            if (Mathf.Approximately(_speedMultiplier, target))
            {
                return;
            }

            _speedMultiplier = target;
            Speed2xChanged?.Invoke(enabled);
        }

        /// <summary>
        /// Khởi tạo bộ điều khiển màn chơi không gắn save (giữ API cũ): tự động nạp màn đầu tiên (chỉ số 0)
        /// nếu không có màn Play-test đang chờ.
        /// </summary>
        public void Init(LevelDatabase levels, Camera cam)
        {
            Init(levels, cam, null);
        }

        /// <summary>
        /// Khởi tạo bộ điều khiển màn chơi từ <see cref="GameBootstrap"/>, cài bố cục camera, nối kéo thả và gắn tiến trình save.
        /// Khi có <paramref name="save"/> (<c>!= null</c>): không tự nạp màn 0 (chờ App / ScreenFlow gọi <see cref="LoadSavedLevel"/>),
        /// ngoại trừ trường hợp đang có màn Play-test chờ nạp.
        /// </summary>
        public void Init(LevelDatabase levels, Camera cam, ISaveService save)
        {
            _levels = levels;
            _camera = cam;
            _save = save;
            _progress = save != null ? save.Get<ProgressSave>(ProgressSave.Key) : null;
            _state = GameState.Paused;

            if (_hasTraySpaceFunc == null)
            {
                _hasTraySpaceFunc = HasTraySpace;
            }

            if (layout != null)
            {
                layout.Init(cam);
            }

            SubscribeDrag();

            if (drag != null)
            {
                drag.Init(null, boardView, cam);
                drag.Enabled = false;
            }

            if (_levels == null)
            {
                Debug.LogError("[GameplayController] Thiếu LevelDatabase khi Init.", this);
                return;
            }

            if (PlayTestLevel.TryConsume(out LevelData playTestLevel))
            {
                LoadLevelData(playTestLevel);
                return;
            }

            if (_levels.LevelCount <= 0)
            {
                Debug.LogError("[GameplayController] LevelDatabase không có màn chơi nào.", this);
                return;
            }

            // Chỉ tự nạp màn 0 ở chế độ không dùng save (tương thích ngược).
            if (_save == null)
            {
                LoadLevel(0);
            }
        }

        /// <summary>Nạp màn chơi đang lưu trong tiến trình (<see cref="SavedLevelIndex"/>).</summary>
        public void LoadSavedLevel()
        {
            LoadLevel(SavedLevelIndex);
        }

        /// <summary>Tạm dừng ván chơi: dừng tick mô phỏng <see cref="WormSim"/> và tắt thao tác kéo thả.</summary>
        public void Pause()
        {
            if (drag != null)
            {
                drag.Enabled = false;
            }

            if (_state != GameState.Playing)
            {
                return;
            }

            SetState(GameState.Paused);
        }

        /// <summary>Chạy tiếp ván chơi sau khi tạm dừng (chỉ có tác dụng khi đang ở trạng thái Paused và đã nạp màn).</summary>
        public void Resume()
        {
            if (_state != GameState.Paused || _board == null)
            {
                return;
            }

            if (drag != null)
            {
                drag.Enabled = !_phaseTransition;
            }

            SetState(GameState.Playing);
        }

        /// <summary>Hủy thao tác kéo đang dở trên bảng trước khi mở popup che màn chơi.</summary>
        public void CancelDrag()
        {
            if (drag != null)
            {
                drag.CancelDrag();
            }
        }

        /// <summary>Lấy số sao cao nhất đã lưu của màn <paramref name="levelIndex"/> (0..3).</summary>
        public int GetLevelStars(int levelIndex)
        {
            return _progress != null ? _progress.GetStars(levelIndex) : 0;
        }

        /// <summary>Đánh dấu ván hiện tại đã dùng booster (T-028 sẽ gọi khi kích hoạt booster).</summary>
        public void MarkBoosterUsed()
        {
            _usedBooster = true;
        }

        /// <summary>Thông báo cho UI booster (ví dụ <see cref="BoosterBar"/>) làm mới sau khi kho booster đổi từ ngoài.</summary>
        public void NotifyBoostersChanged()
        {
            BoostersChanged?.Invoke();
        }

        /// <summary>
        /// Kích hoạt booster <b>Chui lỗ</b> lên tắc kè <paramref name="gecko"/>:
        /// đưa đầu mút khớp màu vào lỗ cùng màu gần nhất đang mở (bỏ qua đường đi), tính 1 lượt và đưa lên khay như thường.
        /// Trả về <c>false</c> kèm <paramref name="failMessage"/> tiếng Việt nếu không hợp lệ.
        /// </summary>
        public bool TryUsePull(Gecko gecko, out string failMessage)
        {
            if (_state != GameState.Playing || _board == null || _tray == null)
            {
                failMessage = null;
                return false;
            }

            if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
            {
                failMessage = "Tap a snake";
                return false;
            }

            if (boardView != null)
            {
                GeckoView gv = boardView.GetGeckoView(gecko.Id);
                if (gv != null && gv.IsExiting)
                {
                    failMessage = "Tap a snake";
                    return false;
                }
            }

            if (!_tray.HasSpace)
            {
                failMessage = "Tray full!";
                return false;
            }

            if (!BoosterRules.TryFindPullTarget(_board, gecko, out GeckoEnd end, out int holeId, out StepBlock reason))
            {
                if (boardView != null)
                {
                    boardView.GetGeckoView(gecko.Id)?.Shake();
                }

                failMessage = PullFailMessageFor(reason);
                return false;
            }

            if (!_board.TryForceExit(gecko, end, holeId, out StepBlock exitReason))
            {
                if (boardView != null)
                {
                    boardView.GetGeckoView(gecko.Id)?.Shake();
                }

                failMessage = PullFailMessageFor(exitReason);
                return false;
            }

            MarkBoosterUsed();
            _pendingEvaluate = true;
            failMessage = null;
            return true;
        }

        /// <summary>
        /// Kích hoạt booster <b>Xóa màu</b> theo màu <paramref name="targetColor"/> tại ô tranh <paramref name="origin"/>:
        /// mọi tắc kè một màu cùng màu thật trên bảng lần lượt lóe viền trắng rồi biến mất (giữ quy tắc chìa),
        /// sau đó ăn đúng tổng giá trị của chúng pixel màu <paramref name="targetColor"/> lan ra từ <paramref name="origin"/>
        /// (kể cả pixel bị bọc, không tốn ô khay, không tính lượt).
        /// </summary>
        public bool TryUseClearColor(int targetColor, Cell origin, out string failMessage, float startDelay = 0f)
        {
            if (_state != GameState.Playing || _board == null || _picture == null || _clearColorSequence != null)
            {
                failMessage = null;
                return false;
            }

            if (targetColor == PictureModel.Empty || targetColor < 0)
            {
                failMessage = "Tap a coloured pixel";
                return false;
            }

            _boosterGeckoScratch.Clear();
            int totalPixelsToEat = 0;
            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko g = geckos[i];
                if (!BoosterRules.IsSingleColorGecko(_board, g, out int gColor) || gColor != targetColor)
                {
                    continue;
                }

                if (boardView != null)
                {
                    GeckoView gv = boardView.GetGeckoView(g.Id);
                    if (gv != null && gv.IsExiting)
                    {
                        continue;
                    }
                }

                _boosterGeckoScratch.Add(g);
                if (g.TotalValue > 0)
                {
                    totalPixelsToEat += g.TotalValue;
                }
            }

            if (_boosterGeckoScratch.Count == 0)
            {
                failMessage = "No snake of this colour";
                return false;
            }

            _picture.CollectColorCells(targetColor, _clearColorCellsScratch);
            BoosterRules.SortByDistance(_clearColorCellsScratch, origin);
            int eatCount = Mathf.Min(totalPixelsToEat, _clearColorCellsScratch.Count);

            if (!Application.isPlaying || !gameObject.activeInHierarchy)
            {
                for (int i = 0; i < _boosterGeckoScratch.Count; i++)
                {
                    _board.RemoveGecko(_boosterGeckoScratch[i]);
                }

                for (int i = 0; i < eatCount; i++)
                {
                    Cell cell = _clearColorCellsScratch[i];
                    _picture.ForceEatPixel(cell.R, cell.C);
                }

                _boosterGeckoScratch.Clear();
                _clearColorCellsScratch.Clear();
                AudioManager.Play(SoundId.PixelEat);
                MarkBoosterUsed();
                _pendingEvaluate = true;
                failMessage = null;
                return true;
            }

            Gecko[] targetGeckos = _boosterGeckoScratch.ToArray();
            _boosterGeckoScratch.Clear();

            Cell[] orderedCells = new Cell[eatCount];
            for (int i = 0; i < eatCount; i++)
            {
                orderedCells[i] = _clearColorCellsScratch[i];
            }

            _clearColorCellsScratch.Clear();
            PlayClearColorSequence(targetColor, targetGeckos, orderedCells, origin, startDelay);

            failMessage = null;
            return true;
        }

        private void PlayClearColorSequence(int targetColor, Gecko[] targetGeckos, Cell[] orderedCells, Cell origin, float startDelay)
        {
            KillClearColorSequence();

            // Rắn trên khay cùng màu vẫn ăn trong lúc hiệu ứng chạy: pixel nó ăn trước thì ăn bù pixel khác cuối hiệu ứng,
            // không thì tranh còn sót pixel màu này mà không còn rắn nào ăn (kẹt màn).
            int missed = 0;

            BoardModel expectedBoard = _board;
            PictureModel expectedPicture = _picture;
            float safeDelay = startDelay > 0f ? startDelay : 0f;

            // Gom pixel cùng vòng khoảng cách Euclid (phần nguyên căn bậc hai) thành từng đợt để giảm số callback DOTween.
            int eatCount = orderedCells.Length;
            List<int> waveStarts = new List<int>();
            List<int> waveCounts = new List<int>();
            int cursor = 0;
            while (cursor < eatCount)
            {
                int ring = (int)Mathf.Sqrt(BoosterRules.DistanceSquared(orderedCells[cursor], origin));
                int start = cursor;
                cursor++;
                while (cursor < eatCount
                    && (int)Mathf.Sqrt(BoosterRules.DistanceSquared(orderedCells[cursor], origin)) == ring)
                {
                    cursor++;
                }

                waveStarts.Add(start);
                waveCounts.Add(cursor - start);
            }

            float geckoRemoveEnd = safeDelay
                + (Mathf.Max(0, targetGeckos.Length - 1) * ClearColorGeckoStagger)
                + ClearColorGeckoFlashDuration;
            float pixelStart = geckoRemoveEnd;
            float pixelStagger = eatCount > 0
                ? Mathf.Min(ClearColorMaxPixelStagger, ClearColorMaxPixelDuration / eatCount)
                : 0f;

            float lastWaveTime = pixelStart;
            int waveCount = waveStarts.Count;
            if (waveCount > 0)
            {
                lastWaveTime = pixelStart + (waveStarts[waveCount - 1] * pixelStagger);
            }

            float totalDuration = Mathf.Max(geckoRemoveEnd, lastWaveTime) + 0.02f;

            if (pictureView != null)
            {
                pictureView.PopOnEat = true;
            }

            InputGate.Lock(this);
            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.AppendInterval(totalDuration);

            // Bước 2: từng rắn màu C lần lượt bật viền trắng 0,1 s rồi gọi RemoveGecko.
            for (int i = 0; i < targetGeckos.Length; i++)
            {
                Gecko gecko = targetGeckos[i];
                float flashTime = safeDelay + (i * ClearColorGeckoStagger);
                seq.InsertCallback(flashTime, () =>
                {
                    if (_board != expectedBoard || gecko == null || gecko.IsGone)
                    {
                        return;
                    }

                    boardView?.GetGeckoView(gecko.Id)?.SetSelectOutline(true);
                });

                seq.InsertCallback(flashTime + ClearColorGeckoFlashDuration, () =>
                {
                    if (_board != expectedBoard || gecko == null || gecko.IsGone)
                    {
                        return;
                    }

                    boardView?.GetGeckoView(gecko.Id)?.SetSelectOutline(false);
                    _board.RemoveGecko(gecko);
                });
            }

            // Bước 3: ăn pixel theo từng đợt vòng khoảng cách, âm PixelEat tăng cao độ 1 → 1,5 (tối đa 1 lần / 0,05 s).
            float lastSoundTime = -10f;
            for (int w = 0; w < waveCount; w++)
            {
                int start = waveStarts[w];
                int count = waveCounts[w];
                float waveTime = pixelStart + (start * pixelStagger);
                float pitch = waveCount > 1
                    ? Mathf.Lerp(ClearColorPitchStart, ClearColorPitchEnd, (float)w / (waveCount - 1))
                    : ClearColorPitchStart;

                seq.InsertCallback(waveTime, () =>
                {
                    if (_picture != expectedPicture)
                    {
                        return;
                    }

                    bool ateAny = false;
                    for (int k = start; k < start + count; k++)
                    {
                        Cell cell = orderedCells[k];
                        if (_picture.ForceEatPixel(cell.R, cell.C))
                        {
                            ateAny = true;
                        }
                        else
                        {
                            missed++;
                        }
                    }

                    if (ateAny)
                    {
                        float now = Time.unscaledTime;
                        if (now - lastSoundTime >= ClearColorSoundMinInterval)
                        {
                            lastSoundTime = now;
                            AudioManager.PlayPitched(SoundId.PixelEat, pitch);
                        }
                    }
                });
            }

            // Bước 4: hoàn tất -> đánh dấu dùng booster và xét lại thắng / thua.
            seq.OnComplete(() =>
            {
                if (_board != expectedBoard || _picture != expectedPicture)
                {
                    return;
                }

                if (missed > 0)
                {
                    _picture.ForceEatColor(targetColor, missed);
                }

                MarkBoosterUsed();
                _pendingEvaluate = true;
            });

            seq.OnKill(() =>
            {
                if (pictureView != null)
                {
                    pictureView.PopOnEat = false;
                }

                if (_clearColorSequence == seq)
                {
                    _clearColorSequence = null;
                    InputGate.Unlock(this);
                }
            });

            _clearColorSequence = seq;
        }

        private void KillClearColorSequence()
        {
            if (_clearColorSequence == null)
            {
                return;
            }

            Sequence prev = _clearColorSequence;
            _clearColorSequence = null;
            if (prev.IsActive())
            {
                prev.Kill(false);
            }

            // Tắt viền trắng còn sót nếu hiệu ứng bị hủy giữa lúc rắn đang lóe.
            if (boardView != null && _board != null)
            {
                IReadOnlyList<Gecko> geckos = _board.Geckos;
                for (int i = 0; i < geckos.Count; i++)
                {
                    boardView.GetGeckoView(geckos[i].Id)?.SetSelectOutline(false);
                }
            }

            InputGate.Unlock(this);
        }

        /// <summary>
        /// Kích hoạt booster <b>+1 lỗ</b>: mở thêm 1 ô khay trong màn (<see cref="UnlockTraySlot"/>).
        /// Trả về <c>false</c> kèm thông điệp nếu khay đã đủ <see cref="TrayModel.MaxSlots"/> ô.
        /// </summary>
        public bool TryUseTraySlot(out string failMessage)
        {
            if (_state != GameState.Playing || _tray == null)
            {
                failMessage = null;
                return false;
            }

            if (!UnlockTraySlot())
            {
                failMessage = BoosterBar.TraySlotFullMessage;
                return false;
            }

            MarkBoosterUsed();
            failMessage = null;
            return true;
        }

        private static string PullFailMessageFor(StepBlock reason)
        {
            switch (reason)
            {
                case StepBlock.TrayFull:
                    return "Tray full!";
                case StepBlock.GeckoFrozen:
                case StepBlock.GeckoLocked:
                case StepBlock.GeckoCannotMove:
                case StepBlock.GeckoCannotExit:
                    return "Snake is stuck";
                case StepBlock.GeckoHidden:
                    return "Colour still hidden";
                case StepBlock.HoleFrozen:
                    return "Hole is frozen";
                default:
                    return "No matching hole";
            }
        }

        /// <summary>Đặt lại màn hiện tại trong tiến trình (dùng cho Popup Chọn màn và Cheat / Debug Panel).</summary>
        public void SetSavedLevel(int levelIndex)
        {
            if (_progress == null || _save == null)
            {
                return;
            }

            int count = LevelCount;
            _progress.currentLevel = count > 0 ? Mathf.Clamp(levelIndex, 0, count - 1) : 0;
            _save.MarkDirty();
        }

        /// <summary>Mở khóa toàn bộ màn chơi trong tiến trình (dùng cho Cheat / Debug Panel).</summary>
        public void UnlockAllLevels()
        {
            if (_progress == null || _save == null)
            {
                return;
            }

            int count = LevelCount;
            _progress.highestCompleted = count > 0 ? count - 1 : -1;
            _save.MarkDirty();
        }

        /// <summary>Xóa toàn bộ số sao đã lưu trong tiến trình (dùng cho Cheat / Debug Panel).</summary>
        public void ClearStars()
        {
            if (_progress == null || _save == null)
            {
                return;
            }

            _progress.ClearStars();
            _save.MarkDirty();
        }

        /// <summary>Xóa toàn bộ tiến trình màn chơi về trạng thái ban đầu (dùng cho Cheat / Debug Panel).</summary>
        public void ResetProgress()
        {
            if (_progress == null || _save == null)
            {
                return;
            }

            _progress.currentLevel = 0;
            _progress.highestCompleted = -1;
            _progress.ClearStars();
            _save.MarkDirty();
        }

        /// <summary>
        /// Nạp màn chơi theo chỉ số <paramref name="index"/> (tự quay vòng vào khoảng <c>0..LevelCount-1</c>).
        /// Tự dọn liên kết cũ, kiểm tra hợp lệ dữ liệu, dựng model mới và khởi tạo lại toàn bộ view.
        /// Gọi hàm này sẽ thoát chế độ Play-test (nếu đang bật).
        /// </summary>
        public void LoadLevel(int index)
        {
            int count = LevelCount;
            if (count <= 0)
            {
                Debug.LogError("[GameplayController] Không thể nạp màn vì LevelDatabase rỗng hoặc chưa Init.", this);
                return;
            }

            int wrappedIndex = ((index % count) + count) % count;

            LevelData level;
            try
            {
                level = _levels.GetLevel(wrappedIndex);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GameplayController] Lỗi đọc dữ liệu màn #{wrappedIndex}: {ex.Message}", this);
                return;
            }

            if (level == null)
            {
                Debug.LogError($"[GameplayController] Dữ liệu màn #{wrappedIndex} bị null.", this);
                return;
            }

            _isPlayTest = false;
            _playTestLevel = null;
            StartLevel(level, wrappedIndex);
        }

        /// <summary>
        /// Nạp trực tiếp một <see cref="LevelData"/> ở chế độ Play-test (hiển thị với chỉ số màn 0).
        /// </summary>
        public void LoadLevelData(LevelData level)
        {
            if (_levels == null)
            {
                Debug.LogError("[GameplayController] Không thể nạp màn Play-test vì chưa Init với LevelDatabase.", this);
                return;
            }

            if (level == null)
            {
                Debug.LogError("[GameplayController] Dữ liệu màn Play-test bị null.", this);
                return;
            }

            _playTestLevel = level;
            _isPlayTest = true;
            StartLevel(level, 0);
        }

        /// <summary>Chơi lại màn hiện tại từ đầu (giữ đúng màn Play-test nếu đang ở chế độ Play-test).</summary>
        public void Restart()
        {
            if (_isPlayTest && _playTestLevel != null)
            {
                StartLevel(_playTestLevel, 0);
                return;
            }

            LoadLevel(_currentLevelIndex);
        }

        /// <summary>Chuyển sang màn kế tiếp (nếu có save thì dùng <see cref="SavedLevelIndex"/>; Play-test quay về màn 0).</summary>
        public void NextLevel()
        {
            if (_isPlayTest)
            {
                LoadLevel(0);
                return;
            }

            if (_progress != null)
            {
                LoadSavedLevel();
                return;
            }

            LoadLevel(_currentLevelIndex + 1);
        }

        private void StartLevel(LevelData level, int displayIndex)
        {
            PictureData pictureData = _levels.GetPicture(level.pictureId);
            if (pictureData == null)
            {
                Debug.LogError(
                    $"[GameplayController] Không tìm thấy tranh '{level.pictureId}' cho màn '{level.id}' (#{displayIndex}).",
                    this);
                return;
            }

            ValidateLevelData(level, pictureData, displayIndex);

            BoardModel nextBoard;
            PictureModel nextPicture;
            try
            {
                nextBoard = LevelBuilder.BuildBoard(level, pictureData);
                nextPicture = LevelBuilder.BuildPicture(pictureData);
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    $"[GameplayController] Không thể dựng model cho màn '{level.id}' (#{displayIndex}): {ex.Message}",
                    this);
                return;
            }

            UnsubscribeModels();
            // Bố cục theo cỡ bảng màn này (tranh lấp chỗ dư như HoleOut) trước khi dựng view.
            if (layout != null)
            {
                layout.SetBoardSize(nextBoard.Rows, nextBoard.Cols);
            }

            int unlockedSlots = Mathf.Clamp(level.traySlots, 1, TrayModel.MaxSlots);
            TrayModel nextTray = new TrayModel(unlockedSlots);
            SubscribeBoard(nextBoard);
            nextTray.SlotFilled += HandleTraySlotFilled;
            nextTray.SlotCleared += HandleTraySlotCleared;

            WormSim nextSim = new WormSim(nextPicture, nextTray);
            nextSim.WormAte += HandleWormAte;
            nextSim.WormSegmentEnteringTray += HandleWormSegmentEnteringTray;
            Color[] nextPalette = PaletteColors.FromPicture(pictureData);

            KillClearColorSequence();
            KillWinSlowMo();
            KillPhaseTransition();
            _eatPitchStreak = 0;
            _dragStepCount = 0;
            _exitCombo.Reset();

            _currentLevelIndex = displayIndex;
            _currentLevelHard = level.hard;
            _currentLevelData = level;
            _currentPictureData = pictureData;
            _board = nextBoard;
            _phaseIndex = 0;
            _picture = nextPicture;
            _tray = nextTray;
            _sim = nextSim;
            _palette = nextPalette;
            // Tranh vẽ theo màu khối (3 tông tra trong PictureView); tắc kè, lỗ, khay, sàn màu vẽ màu mặt trên cùng chỉ số.
            Color[] geckoPalette = ColorBlastPalette.ToGeckoPalette(nextPalette);
            _geckoPalette = geckoPalette;
            _initialPixels = nextPicture.PixelsLeft;
            _usedBooster = false;
            _maxTrayOccupied = 0;
            _lastWinStars = 0;
            _lastOutcome = GameOutcome.None;
            _wasSimBusy = false;
            _pendingEvaluate = false;
            _endgameSpeedBoost = false;
            _endgameBoostEligible = PhaseCount > 1 || CountRemainingGeckoUnits() > unlockedSlots;

            if (boardView != null)
            {
                boardView.Init(_board, geckoPalette, layout);
            }

            if (mechanicsView != null)
            {
                mechanicsView.Init(_board, boardView, geckoPalette);
            }

            if (pictureView != null)
            {
                pictureView.Init(_picture, _palette, layout, boardView);
            }

            if (trayView != null)
            {
                trayView.Init(_tray, geckoPalette, layout, _sim, _picture);
            }

            if (wormView != null)
            {
                wormView.Init(_sim, _tray, pictureView, geckoPalette, trayView: trayView);
            }

            if (drag != null)
            {
                drag.CanGrab = null;
                drag.Init(_board, boardView, _camera);
                drag.Enabled = true;
            }

            SetState(GameState.Playing);
            if (trayView != null)
            {
                trayView.UpdateFullWarning(_state == GameState.Playing);
            }

            AudioManager.Play(SoundId.LevelStart);
            LevelStarted?.Invoke(_currentLevelIndex);
        }

        /// <summary>Gắn sự kiện / mechanic của bảng <paramref name="board"/> (dùng cho bảng đầu và bảng phase kế).</summary>
        private void SubscribeBoard(BoardModel board)
        {
            if (_hasTraySpaceFunc == null)
            {
                _hasTraySpaceFunc = HasTraySpace;
            }

            board.HasTraySpace = _hasTraySpaceFunc;
            board.GeckoExited += HandleBoardGeckoExited;
            board.GeckoMoved += HandleBoardGeckoMoved;
            board.GeckoAdded += HandleBoardGeckoAdded;
            board.GeckoChanged += HandleBoardGeckoChanged;

            if (board.TryGetMechanic(out FrozenGeckoMechanic fg))
            {
                _frozenGeckoMech = fg;
                _frozenGeckoMech.CountChanged += HandleIceCountChanged;
            }

            if (board.TryGetMechanic(out FrozenHoleMechanic fh))
            {
                _frozenHoleMech = fh;
                _frozenHoleMech.CountChanged += HandleIceCountChanged;
            }

            if (board.TryGetMechanic(out RockMechanic rm))
            {
                _rockMech = rm;
                _rockMech.Changed += HandleRockChanged;
            }
        }

        /// <summary>
        /// Bảng hết tắc kè mà còn phase sau: khóa kéo, chờ một nhịp cho thấy bảng trống, bảng cũ trượt ra trái,
        /// dựng bảng phase kế (giữ nguyên tranh, khay và mô phỏng) rồi trượt vào từ phải.
        /// </summary>
        private void AdvancePhase()
        {
            if (boardView == null)
            {
                BuildNextPhase();
                return;
            }

            _phaseTransition = true;
            if (drag != null)
            {
                drag.Enabled = false;
            }

            _phaseDelayTween = DOVirtual.DelayedCall(PhaseEmptyPauseSeconds, OnPhaseDelayDone).SetLink(gameObject);
        }

        private void OnPhaseDelayDone()
        {
            _phaseDelayTween = null;
            if (_phaseTransition)
            {
                boardView.PlayPhaseSlideOut(PhaseSlideOutSeconds, OnPhaseSlideOutDone);
            }
        }

        private void OnPhaseSlideOutDone()
        {
            if (!_phaseTransition)
            {
                return;
            }

            if (!BuildNextPhase())
            {
                _phaseTransition = false;
                return;
            }

            boardView.PlayPhaseSlideIn(PhaseSlideInSeconds, OnPhaseSlideInDone);
        }

        private void OnPhaseSlideInDone()
        {
            if (!_phaseTransition)
            {
                return;
            }

            _phaseTransition = false;
            _pendingEvaluate = true;
            if (drag != null && _state == GameState.Playing)
            {
                drag.Enabled = true;
            }

            UpdateEndgameSpeedBoost();
        }

        /// <summary>Hủy chuỗi chuyển phase đang chạy (tween của bảng tự bị hủy ở <see cref="BoardView.Init"/>, callback trễ bị cờ chặn).</summary>
        private void KillPhaseTransition()
        {
            _phaseTransition = false;
            if (_phaseDelayTween != null)
            {
                _phaseDelayTween.Kill();
                _phaseDelayTween = null;
            }
        }

        /// <summary>Dựng model + view bảng phase kế. Trả về <c>false</c> nếu dựng lỗi (đã kết thúc màn).</summary>
        private bool BuildNextPhase()
        {
            BoardModel nextBoard;
            try
            {
                nextBoard = LevelBuilder.BuildBoard(_currentLevelData.ForPhase(_phaseIndex + 1), _currentPictureData);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GameplayController] Không thể dựng phase {_phaseIndex + 2} của màn '{_currentLevelData.id}': {ex.Message}", this);
                EndLevel(GameOutcome.NoMoves);
                return false;
            }

            UnsubscribeBoard();
            _phaseIndex++;
            _board = nextBoard;
            SubscribeBoard(nextBoard);

            if (boardView != null)
            {
                boardView.Init(_board, _geckoPalette, layout);
            }

            if (mechanicsView != null)
            {
                mechanicsView.Init(_board, boardView, _geckoPalette);
            }

            if (drag != null)
            {
                drag.Init(_board, boardView, _camera);
            }

            AudioManager.Play(SoundId.LevelStart);
            PhaseStarted?.Invoke(_phaseIndex + 1, PhaseCount);
            return true;
        }

        /// <summary>Còn phase sau và bảng hiện tại đã hết tắc kè.</summary>
        private bool IsBoardClearedWithPhasesLeft()
        {
            return _board != null
                && _currentLevelData != null
                && _phaseIndex + 1 < _currentLevelData.PhaseCount
                && _board.AllGeckosGone;
        }

        /// <summary>Mở khóa thêm 1 ô khay trong màn hiện tại và đồng bộ lại hiển thị khay.</summary>
        public bool UnlockTraySlot()
        {
            if (_tray == null || !_tray.UnlockSlot())
            {
                return false;
            }

            if (trayView != null)
            {
                trayView.RefreshAll();
                trayView.UpdateFullWarning(_state == GameState.Playing);
            }

            UpdateEndgameSpeedBoost();
            return true;
        }

        /// <summary>
        /// Tiếp tục chơi sau khi thua do khay đầy: mở thêm 1 ô khay nếu còn ô khóa,
        /// đưa trạng thái về <see cref="GameState.Playing"/> và mở lại thao tác kéo.
        /// </summary>
        public void ContinueAfterTrayFull()
        {
            if (_tray == null || _board == null || _picture == null)
            {
                return;
            }

            UnlockTraySlot();
            _lastOutcome = GameOutcome.None;
            _pendingEvaluate = false;
            _wasSimBusy = _sim != null && _sim.IsBusy;
            SetState(GameState.Playing);

            if (trayView != null)
            {
                trayView.UpdateFullWarning(_state == GameState.Playing);
            }

            if (drag != null)
            {
                drag.Enabled = !_phaseTransition;
            }
        }

        /// <summary>Lấy khóa ký tự của màu tại chỉ số <paramref name="paletteIndex"/> trong tranh hiện tại, hoặc <c>null</c> nếu ngoài phạm vi.</summary>
        public string GetPaletteKey(int paletteIndex)
        {
            if (_currentPictureData == null
                || _currentPictureData.palette == null
                || paletteIndex < 0
                || paletteIndex >= _currentPictureData.palette.Count)
            {
                return null;
            }

            PaletteEntry entry = _currentPictureData.palette[paletteIndex];
            return entry != null ? entry.key : null;
        }

        /// <summary>Tìm chỉ số màu trong bảng màu của tranh hiện tại theo khóa <paramref name="colorKey"/>; trả về -1 nếu không tìm thấy.</summary>
        public int PaletteIndexOf(string colorKey)
        {
            if (_currentPictureData == null || string.IsNullOrEmpty(colorKey) || colorKey.Length != 1)
            {
                return -1;
            }

            return _currentPictureData.PaletteIndexOf(colorKey[0]);
        }

        /// <summary>
        /// Cheat: ăn sạch toàn bộ pixel đang lộ theo từng lớp từ đáy tranh lên, dọn sạch khay và đánh dấu thắng ngay.
        /// </summary>
        public void CheatWin()
        {
            if (_picture == null || _tray == null)
            {
                return;
            }

            if (_state == GameState.Won)
            {
                return;
            }

            KillClearColorSequence();

            // PictureModel chỉ cho ăn pixel đang lộ; quét từ hàng dưới lên giúp ăn sạch mọi lớp hợp lệ.
            while (_picture.PixelsLeft > 0)
            {
                bool ateAny = false;
                for (int r = _picture.Height - 1; r >= 0; r--)
                {
                    for (int c = 0; c < _picture.Width; c++)
                    {
                        if (_picture.ColorAt(r, c) != PictureModel.Empty && _picture.EatPixel(r, c))
                        {
                            ateAny = true;
                        }
                    }
                }

                if (!ateAny)
                {
                    break;
                }
            }

            for (int i = 0; i < _tray.Slots.Count; i++)
            {
                _tray.Clear(i);
            }

            if (_sim != null)
            {
                // Thu hồi ngay các tắc kè đang bò trên tranh vì mọi ô khay đã trống.
                _sim.Tick(0.001f);
            }

            if (trayView != null)
            {
                trayView.RefreshAll();
                trayView.UpdateFullWarning(_state == GameState.Playing);
            }

            _pendingEvaluate = false;
            _wasSimBusy = false;
            EndLevel(GameOutcome.Won);
        }

        /// <summary>
        /// Cheat: ăn toàn bộ pixel đang lộ của màu <paramref name="paletteIndex"/> lặp lại cho tới khi màu đó không còn pixel nào lộ ra.
        /// </summary>
        public void CheatEatColor(int paletteIndex)
        {
            if (_picture == null || paletteIndex < 0)
            {
                return;
            }

            while (true)
            {
                _picture.GetExposed(paletteIndex, _exposedScratch);
                if (_exposedScratch.Count == 0)
                {
                    break;
                }

                bool ateAny = false;
                for (int i = 0; i < _exposedScratch.Count; i++)
                {
                    Cell cell = _exposedScratch[i];
                    if (_picture.EatPixel(cell.R, cell.C))
                    {
                        ateAny = true;
                    }
                }

                if (!ateAny)
                {
                    break;
                }
            }

            if (_state == GameState.Playing)
            {
                _pendingEvaluate = true;
            }
        }

        /// <summary>Cheat: mở khóa thêm 1 ô khay (tương đương <see cref="UnlockTraySlot"/>).</summary>
        public bool CheatAddTraySlot()
        {
            return UnlockTraySlot();
        }

        private void Update()
        {
            if (_state != GameState.Playing || _sim == null)
            {
                return;
            }

            _sim.Tick(Time.deltaTime * EffectiveSpeedMultiplier);
            if (_state != GameState.Playing)
            {
                return;
            }

            bool simBusy = _sim.IsBusy;
            if (_wasSimBusy && !simBusy)
            {
                _pendingEvaluate = true;
            }

            _wasSimBusy = simBusy;

            // Lưới an toàn: cứ ~1 giây yên lặng thì xét lại, phòng sự kiện nào đó bị bỏ lỡ làm màn treo không thắng / thua.
            _idleEvaluateTimer += Time.deltaTime;
            if (_idleEvaluateTimer >= IdleEvaluateInterval)
            {
                _idleEvaluateTimer = 0f;
                _pendingEvaluate = true;
            }

            if (!_phaseTransition && IsBoardClearedWithPhasesLeft() && !(boardView != null && boardView.IsAnimating) && _clearColorSequence == null)
            {
                AdvancePhase();
                return;
            }

            if (_pendingEvaluate && !_phaseTransition)
            {
                bool viewAnimating = boardView != null && boardView.IsAnimating;
                if (!simBusy && !viewAnimating && _clearColorSequence == null)
                {
                    _pendingEvaluate = false;
                    EvaluateRules();
                }
            }
        }

        private void OnEnable()
        {
            if (!_screenChangedSubscribed)
            {
                EventBus<ScreenChangedEvent>.Subscribe(HandleScreenChanged);
                _screenChangedSubscribed = true;
            }

            if (boardView != null)
            {
                boardView.GeckoExitedVisual -= HandleGeckoExitedVisual;
                boardView.GeckoExitedVisual += HandleGeckoExitedVisual;
            }
        }

        private void OnDisable()
        {
            if (_screenChangedSubscribed)
            {
                EventBus<ScreenChangedEvent>.Unsubscribe(HandleScreenChanged);
                _screenChangedSubscribed = false;
            }

            if (boardView != null)
            {
                boardView.GeckoExitedVisual -= HandleGeckoExitedVisual;
            }

            KillClearColorSequence();
            KillWinSlowMo();
            KillPhaseTransition();
        }

        private void OnDestroy()
        {
            if (_screenChangedSubscribed)
            {
                EventBus<ScreenChangedEvent>.Unsubscribe(HandleScreenChanged);
                _screenChangedSubscribed = false;
            }

            KillClearColorSequence();
            KillWinSlowMo();
            KillPhaseTransition();
            UnsubscribeModels();
            UnsubscribeDrag();
        }

        private void HandleScreenChanged(ScreenChangedEvent evt)
        {
            if (evt.IsMenu)
            {
                KillClearColorSequence();
            }
        }

        private void ValidateLevelData(LevelData level, PictureData pictureData, int levelIndex)
        {
            _validationErrors.Clear();
            LevelValidator.CheckStructure(level, pictureData, _validationErrors);
            LevelValidator.CheckColorInvariant(level, pictureData, _validationErrors);

            if (_validationErrors.Count > 0)
            {
                Debug.LogError(
                    $"[GameplayController] Dữ liệu màn '{level.id}' (#{levelIndex}) có {_validationErrors.Count} lỗi (vẫn thử chạy):\n"
                    + string.Join("\n", _validationErrors),
                    this);
            }
        }

        private void EvaluateRules()
        {
            if (_state != GameState.Playing || _board == null || _picture == null || _tray == null)
            {
                return;
            }

            UpdateEndgameSpeedBoost();

            if (IsBoardClearedWithPhasesLeft())
            {
                return;
            }

            bool simBusy = _sim != null && _sim.IsBusy;
            GameOutcome outcome = GameRules.Evaluate(_board, _picture, _tray, simBusy, _sim);
            if (outcome != GameOutcome.None)
            {
                EndLevel(outcome);
            }
        }

        private void EndLevel(GameOutcome outcome)
        {
            KillClearColorSequence();
            KillPhaseTransition();
            _exitCombo.Reset();
            _lastOutcome = outcome;
            GameState nextState = outcome == GameOutcome.Won ? GameState.Won : GameState.Lost;
            SetState(nextState);

            if (trayView != null)
            {
                trayView.UpdateFullWarning(false);
            }

            if (drag != null)
            {
                drag.Enabled = false;
            }

            bool won = outcome == GameOutcome.Won;
            _lastWinStars = StarRules.Compute(won, _usedBooster, _maxTrayOccupied);
            WinRevealSeconds = 0f;

            if (won)
            {
                AudioManager.Play(SoundId.Win);
                AudioManager.Vibrate(HapticType.Medium);
                PlayWinSlowMo();
                WinRevealSeconds = pictureView != null ? pictureView.PlayWinReveal() : 0f;
            }
            else if (outcome == GameOutcome.TrayFull)
            {
                AudioManager.Play(SoundId.TrayFull);
                AudioManager.Vibrate(HapticType.Heavy);
            }
            else
            {
                AudioManager.Play(SoundId.Lose);
                AudioManager.Vibrate(HapticType.Heavy);
            }

            if (won && !_isPlayTest)
            {
                if (_progress != null && _save != null)
                {
                    if (_currentLevelIndex > _progress.highestCompleted)
                    {
                        _progress.highestCompleted = _currentLevelIndex;
                    }

                    _progress.RecordStars(_currentLevelIndex, _lastWinStars);

                    int count = LevelCount;
                    _progress.currentLevel = count > 0 ? (_currentLevelIndex + 1) % count : 0;
                    _save.MarkDirty();
                }

                EventBus<LevelCompletedEvent>.Raise(new LevelCompletedEvent(_currentLevelIndex, _currentLevelHard, _lastWinStars));
            }

            LevelEnded?.Invoke(outcome);
        }

        private void SetState(GameState nextState)
        {
            _state = nextState;
            EventBus<GameStateChangedEvent>.Raise(new GameStateChangedEvent(nextState));
        }

        /// <summary>Làm chậm thời gian một nhịp ngắn khi vừa thắng rồi trả về tốc độ gốc trước khi popup mở.</summary>
        private void PlayWinSlowMo()
        {
            KillWinSlowMo();

            _timeScaleBeforeSlowMo = Time.timeScale;
            float targetScale = _timeScaleBeforeSlowMo * WinSlowMoScale;

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            seq.Append(DOTween.To(() => Time.timeScale, v => Time.timeScale = v, targetScale, WinSlowMoDrop)
                .SetEase(Ease.OutQuad));
            seq.Append(DOTween.To(() => Time.timeScale, v => Time.timeScale = v, _timeScaleBeforeSlowMo, WinSlowMoRecover)
                .SetEase(Ease.OutQuad));
            seq.OnKill(() =>
            {
                if (_slowMoSequence == seq)
                {
                    _slowMoSequence = null;
                    Time.timeScale = _timeScaleBeforeSlowMo;
                }
            });

            _slowMoSequence = seq;
        }

        private void KillWinSlowMo()
        {
            if (_slowMoSequence == null)
            {
                return;
            }

            Sequence seq = _slowMoSequence;
            bool wasActive = seq.IsActive();
            _slowMoSequence = null;
            if (wasActive)
            {
                seq.Kill();
                Time.timeScale = _timeScaleBeforeSlowMo;
            }
        }

        private bool HasTraySpace()
        {
            return _tray != null && _tray.HasSpace;
        }

        private Vector2? HoleScreenPoint(Cell cell)
        {
            if (_camera == null || boardView == null)
            {
                return null;
            }

            return (Vector2)_camera.WorldToScreenPoint(boardView.CellToWorld(cell, 0.55f));
        }

        /// <summary>Hệ số cao độ âm chui lỗ theo chuỗi combo: ngoài combo = 1, từ con thứ 2 tăng 0,06 mỗi bậc (tối đa 8 bậc).</summary>
        public static float ComputeExitComboPitch(int combo)
        {
            return combo >= 2 ? 1f + (ExitComboPitchStep * Mathf.Min(combo - 1, ExitComboPitchMaxSteps)) : 1f;
        }

        private void HandleBoardGeckoExited(ExitInfo info)
        {
            if (_tray == null)
            {
                return;
            }

            int combo = _exitCombo.Register(Time.unscaledTime);
            if (combo >= 2)
            {
                Praised?.Invoke(FeelCurves.PraiseTier(combo, PraiseTierCount) - 1, HoleScreenPoint(info.HoleCell));
            }

            // Tiếng chui lỗ phát theo từng đốt trong GeckoView.PlayDivePops (chuỗi "bụp" cao dần như Gecko Out),
            // nhân thêm hệ số cao độ khi đang trong chuỗi combo (n ≥ 2).
            if (boardView != null)
            {
                GeckoView exitingView = boardView.GetGeckoView(info.GeckoId);
                if (exitingView != null)
                {
                    exitingView.SetExitComboPitch(ComputeExitComboPitch(combo));
                }
            }
            float launchDelay = 0f;
            float speedScale = EffectiveSpeedMultiplier > 0.01f ? EffectiveSpeedMultiplier : 1f;
            float baseCometDuration = trayView != null ? trayView.CometFlightDuration : 0.52f;
            float cometDuration = baseCometDuration / speedScale;
            bool hasComet = trayView != null && boardView != null && Application.isPlaying;
            if (hasComet)
            {
                int cellCount = info.Cells != null ? info.Cells.Length : 3;
                float diveDuration = GeckoView.EstimateExitDuration(cellCount) / speedScale;
                launchDelay = Mathf.Clamp(diveDuration * 0.72f, 0.06f, 0.34f);
                Vector3 holeWorld = boardView.CellToWorld(info.HoleCell, 0.25f);
                trayView.PrepareNextArrival(holeWorld, launchDelay, cometDuration);
            }

            if (_tray.TryPush(info.Color, info.Value, info.GeckoId, out int slotIndex) && hasComet && _sim != null)
            {
                _sim.DelaySlotLaunch(slotIndex, launchDelay + cometDuration + (0.05f / speedScale));
            }

            if (trayView != null)
            {
                trayView.UpdateFullWarning(_state == GameState.Playing);
            }

            UpdateEndgameSpeedBoost();
        }

        private void UpdateEndgameSpeedBoost()
        {
            if (_endgameSpeedBoost || !_endgameBoostEligible || _state != GameState.Playing || _board == null || _tray == null)
            {
                return;
            }

            if (_phaseIndex < PhaseCount - 1)
            {
                return;
            }

            int remaining = CountRemainingGeckoUnits();
            if (remaining > 0 && remaining <= _tray.UnlockedCount)
            {
                _endgameSpeedBoost = true;
            }
        }

        private int CountRemainingGeckoUnits()
        {
            int total = 0;
            if (_board != null)
            {
                _board.TryGetMechanic(out NestedMechanic nested);
                IReadOnlyList<Gecko> geckos = _board.Geckos;
                for (int i = 0; i < geckos.Count; i++)
                {
                    Gecko g = geckos[i];
                    if (g == null || g.IsGone)
                    {
                        continue;
                    }

                    total += Mathf.Max(1, g.Segments.Count);
                    if (nested != null)
                    {
                        total += nested.GetLayerCount(g.Id);
                    }
                }
            }

            if (_tray != null)
            {
                IReadOnlyList<TraySlot> slots = _tray.Slots;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i].IsOccupied)
                    {
                        total++;
                    }
                }
            }

            return total;
        }

        /// <summary>Rắn chui hết vào lỗ (hết hoạt ảnh): rung màn hình nhẹ, mạnh dần theo combo.</summary>
        private void HandleGeckoExitedVisual(Gecko gecko, ExitInfo info)
        {
            if (layout == null)
            {
                return;
            }

            int steps = Mathf.Clamp(_exitCombo.Count - 1, 0, ExitShakeMaxSteps);
            layout.PlayCameraShake(ExitShakeStrength + (ExitShakeComboStep * steps), ExitShakeDuration);
        }

        private void HandleBoardGeckoMoved(Gecko gecko, GeckoEnd end)
        {
            _dragStepCount++;
            // Gam ngũ cung: mỗi bước kéo lên 1 nốt (kiểu DragTick của dự án tham chiếu) thay vì tick đều đều.
            int semis = StepSemitones[Mathf.Clamp(_dragStepCount - 1, 0, StepSemitones.Length - 1)];
            AudioManager.PlayPitched(SoundId.GeckoStep, 0.9f * Mathf.Pow(2f, semis / 12f));
        }

        private void HandleBoardGeckoAdded(Gecko gecko)
        {
            AudioManager.Play(SoundId.SpawnerPop);
        }

        private void HandleBoardGeckoChanged(Gecko gecko)
        {
            AudioManager.Play(SoundId.NestedReveal);
        }

        private void HandleIceCountChanged(int id, int newCount)
        {
            AudioManager.Play(newCount <= 0 ? SoundId.IceBreak : SoundId.IceCrack);
        }

        private void HandleRockChanged(int rockIndex)
        {
            if (_rockMech == null || rockIndex < 0 || rockIndex >= _rockMech.Rocks.Count)
            {
                return;
            }

            AudioManager.Play(_rockMech.Rocks[rockIndex].IsBroken ? SoundId.RockBreak : SoundId.RockHit);
        }

        private void HandleWormAte(int slotIndex, Cell pixelCell)
        {
            float now = Time.unscaledTime;
            if (now - _lastEatAudioTime > EatPitchResetDelay)
            {
                _eatPitchStreak = 0;
            }
            else
            {
                _eatPitchStreak++;
            }

            _lastEatAudioTime = now;
            float pitch = Mathf.Clamp(EatPitchMin + (_eatPitchStreak * EatPitchStep), EatPitchMin, EatPitchMax);
            AudioManager.PlayPitched(SoundId.PixelEat, pitch);
        }

        private void HandleWormSegmentEnteringTray(int slotIndex, int segmentIndex)
        {
            // Pop-pop-pop cao dần mỗi đốt như lúc chui lỗ trên bảng.
            AudioManager.PlayPitched(SoundId.RunnerArrive, GeckoView.DivePopPitch(segmentIndex));
        }

        private void HandleTraySlotFilled(int slotIndex)
        {
            if (_tray == null)
            {
                return;
            }

            int occupied = 0;
            IReadOnlyList<TraySlot> slots = _tray.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].IsOccupied)
                {
                    occupied++;
                }
            }

            if (occupied > _maxTrayOccupied)
            {
                _maxTrayOccupied = occupied;
            }

            AudioManager.Play(SoundId.TrayArrive);

            // Khay vừa nhận tắc kè (có thể vừa đầy): xét lại thắng / thua, không chỉ dựa vào sự kiện thả tay kéo.
            if (_state == GameState.Playing)
            {
                _pendingEvaluate = true;
            }
        }

        private void HandleTraySlotCleared(int slotIndex)
        {
            if (trayView != null)
            {
                trayView.UpdateFullWarning(_state == GameState.Playing);
            }

            UpdateEndgameSpeedBoost();

            if (_state == GameState.Playing)
            {
                _pendingEvaluate = true;
            }
        }

        private void HandleDragGrabbed(Gecko gecko)
        {
            _dragStepCount = 0;
            if (gecko != null && !gecko.IsGone)
            {
                AudioManager.Play(SoundId.GeckoGrab);
                AudioManager.Vibrate(HapticType.Light);
            }

            if (pictureView == null || gecko == null || gecko.IsGone)
            {
                return;
            }

            // Không đứng dậy nếu tắc kè đang bị giấu màu (mystery).
            if (_board != null && _board.TryGetMechanic(out HiddenColorMechanic hidden) && hidden.IsHidden(gecko.Id))
            {
                return;
            }

            if (gecko.HeadColor >= 0)
            {
                pictureView.SetStandUpColor(gecko.HeadColor);
            }
        }

        private void HandleDragEnded(Gecko gecko)
        {
            if (pictureView != null)
            {
                pictureView.SetStandUpColor(-1);
            }

            if (_state == GameState.Playing)
            {
                _pendingEvaluate = true;
            }
        }

        // Giữ ngón cọ vào lỗ khi khay đầy: chỉ rung khay + haptic 1 lần mỗi FullTrayFeedbackCooldown.
        private void PlayFullTrayFeedback()
        {
            if (Time.unscaledTime < _nextFullTrayFeedbackTime)
            {
                return;
            }

            _nextFullTrayFeedbackTime = Time.unscaledTime + FullTrayFeedbackCooldown;
            AudioManager.Play(SoundId.TrayFull);
            AudioManager.Vibrate(HapticType.Warning);
            if (trayView != null)
            {
                trayView.PlayFullReject();
            }
        }

        private void HandleDragBlocked(Gecko gecko, StepBlock block)
        {
            if (block != StepBlock.None && block != StepBlock.OutOfBounds && block != StepBlock.NotAdjacent && block != StepBlock.Self)
            {
                if (block == StepBlock.TrayFull)
                {
                    PlayFullTrayFeedback();
                }
                else
                {
                    AudioManager.Play(SoundId.MoveBlocked);
                    AudioManager.Vibrate(HapticType.Medium);
                }
            }

            MoveBlocked?.Invoke(block);
        }

        private void SubscribeDrag()
        {
            if (drag == null || _dragSubscribed)
            {
                return;
            }

            drag.Grabbed += HandleDragGrabbed;
            drag.DragEnded += HandleDragEnded;
            drag.Blocked += HandleDragBlocked;
            _dragSubscribed = true;
        }

        private void UnsubscribeDrag()
        {
            if (drag == null || !_dragSubscribed)
            {
                return;
            }

            drag.Grabbed -= HandleDragGrabbed;
            drag.DragEnded -= HandleDragEnded;
            drag.Blocked -= HandleDragBlocked;
            _dragSubscribed = false;
        }

        private void UnsubscribeModels()
        {
            UnsubscribeBoard();
            _board = null;

            if (_tray != null)
            {
                _tray.SlotFilled -= HandleTraySlotFilled;
                _tray.SlotCleared -= HandleTraySlotCleared;
                _tray = null;
            }

            if (_sim != null)
            {
                _sim.WormAte -= HandleWormAte;
                _sim.WormSegmentEnteringTray -= HandleWormSegmentEnteringTray;
                _sim = null;
            }

            _picture = null;
        }

        /// <summary>Gỡ sự kiện / mechanic của bảng hiện tại (không đặt <c>_board</c> về null).</summary>
        private void UnsubscribeBoard()
        {
            if (_frozenGeckoMech != null)
            {
                _frozenGeckoMech.CountChanged -= HandleIceCountChanged;
                _frozenGeckoMech = null;
            }

            if (_frozenHoleMech != null)
            {
                _frozenHoleMech.CountChanged -= HandleIceCountChanged;
                _frozenHoleMech = null;
            }

            if (_rockMech != null)
            {
                _rockMech.Changed -= HandleRockChanged;
                _rockMech = null;
            }

            if (_board != null)
            {
                _board.GeckoExited -= HandleBoardGeckoExited;
                _board.GeckoMoved -= HandleBoardGeckoMoved;
                _board.GeckoAdded -= HandleBoardGeckoAdded;
                _board.GeckoChanged -= HandleBoardGeckoChanged;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (layout == null)
            {
                layout = GetComponent<GameplayLayout>();
            }

            if (boardView == null)
            {
                boardView = GetComponent<BoardView>();
            }

            if (mechanicsView == null)
            {
                mechanicsView = GetComponent<MechanicsView>();
            }

            if (pictureView == null)
            {
                pictureView = GetComponent<PictureView>();
            }

            if (trayView == null)
            {
                trayView = GetComponent<TrayView>();
            }

            if (wormView == null)
            {
                wormView = GetComponent<WormView>();
            }

            if (drag == null)
            {
                drag = GetComponent<DragController>();
            }
        }
#endif
    }
}
