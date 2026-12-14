using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Leaderboard;
using SnackyGo.Features.Profile;
using SnackyGo.Features.Teams;
using SnackyGo.Shared;

namespace SnackyGo.Game
{
    /// <summary>
    /// Tab Xếp hạng: bảng giả lập offline (chưa có server), chuyển thể từ TestProject LeaderboardPanel.
    /// - Weekly: số màn thắng trong tuần; 3 người đầu lên bục, còn lại vào danh sách; đồng hồ tới hết tuần (thứ Hai 00:00 UTC).
    ///   Điểm bot theo luật bám đuổi (<see cref="WeeklyContest"/>, <see cref="WeeklyBots"/>).
    /// - Players: cả danh sách từ hạng 1, người chơi = level hiện tại, bot điểm cố định theo seed.
    /// - Teams: top đội của <see cref="TeamService"/> (logo, tên, điểm đội), đội đang ở được tô sáng.
    /// Dòng nhân từ dòng mẫu (tắt sẵn). Xếp lại khi bật panel và khi đổi tab con.
    /// </summary>
    public class LeaderboardPanel : MenuPanel
    {
        private enum Board { Weekly, Players, Teams }

        [SerializeField] private string[] rivalNames = { "Noodle", "Ziggy", "Mango", "Pickle", "Slinky", "Biscuit", "Wasabi", "Coco", "Sprout", "Taffy", "Kiwi", "Doodle", "Pretzel", "Jelly" };
        [SerializeField] private WeeklyBots.Settings weeklyBots = WeeklyBots.Settings.Default;
        [Tooltip("Điểm bot bảng All Time (level)")]
        [SerializeField] private Vector2Int allTimeScore = new Vector2Int(5, 120);
        [Tooltip("Avatar bot chọn ngẫu nhiên; phần tử 0 là avatar người chơi mặc định")]
        [SerializeField] private Sprite[] avatars = new Sprite[0];

        [Header("Tab con (Weekly, Players, Teams)")]
        [SerializeField] private Button[] tabButtons = new Button[3];
        [SerializeField] private GameObject[] tabActive = new GameObject[3];
        [Tooltip("Khung cuộc thi tuần (bục 3 người), chỉ hiện ở Weekly")]
        [SerializeField] private GameObject podium;
        [SerializeField] private int teamCount = 20;
        [SerializeField] private RectTransform listArea;
        [Tooltip("Mép trên vùng danh sách (offsetMax.y) khi có bục / khi không có bục")]
        [SerializeField] private float listTopWeekly = -1000f;
        [SerializeField] private float listTopAllTime = -420f; // Players / Teams

        [Header("View")]
        [SerializeField] private TMP_Text[] podiumNames = new TMP_Text[3];
        [SerializeField] private TMP_Text[] podiumScores = new TMP_Text[3];
        [SerializeField] private Image[] podiumAvatars = new Image[3];
        [SerializeField] private LeaderboardRow rowTemplate;
        [SerializeField] private TMP_Text timerText;

        private PlayerProfileService _profile;
        private Func<int> _currentLevel;
        private TeamService _teams;
        private WeeklyContest _contest;
        private readonly List<LeaderboardRow> _rows = new List<LeaderboardRow>();
        private Board _board = Board.Weekly;

        private struct Entry
        {
            public string Name;
            public int Score;
            public int Avatar;
            public bool IsLocal;
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable. <paramref name="currentLevel"/>: số level hiện tại (bắt đầu 1).</summary>
        public void Init(PlayerProfileService profile, ISaveService save, IClock clock, Func<int> currentLevel, TeamService teams = null)
        {
            _teams = teams;
            _profile = profile;
            _currentLevel = currentLevel;
            _contest?.Dispose();
            _contest = new WeeklyContest(save, clock, weeklyBots);
        }

        private void OnDestroy()
        {
            _contest?.Dispose();
            _contest = null;
        }

        private void Awake()
        {
            for (int i = 0; i < tabButtons.Length; i++)
            {
                Board b = (Board)i;
                if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => Show(b));
            }
        }

        private void OnEnable() => Show(_board);

        protected override void OnShown() => Show(_board);

        private void Show(Board board)
        {
            _board = board;
            for (int i = 0; i < tabActive.Length; i++)
            {
                if (tabActive[i] != null) tabActive[i].SetActive(i == (int)board);
            }
            bool weekly = board == Board.Weekly;
            if (podium != null) podium.SetActive(weekly);
            if (listArea != null)
            {
                Vector2 max = listArea.offsetMax;
                max.y = weekly ? listTopWeekly : listTopAllTime;
                listArea.offsetMax = max;
            }
            if (board == Board.Teams) RefreshTeams();
            else Refresh(weekly);
            if (timerText != null && _contest != null)
            {
                TimeSpan left = _contest.TimeLeft;
                if (left.Days > 0) timerText.SetText("{0}d {1}h", left.Days, left.Hours);
                else timerText.SetText("{0}h {1}m", left.Hours, left.Minutes);
            }
        }

        private void Refresh(bool weekly)
        {
            if (rowTemplate == null) return;
            List<Entry> entries = BuildEntries(weekly);
            int podiumCount = weekly ? podiumNames.Length : 0;

            for (int i = 0; i < podiumCount && i < entries.Count; i++)
            {
                if (podiumNames[i] != null) podiumNames[i].SetText(entries[i].Name);
                if (podiumScores[i] != null) podiumScores[i].SetText("{0}", entries[i].Score);
                Sprite s = AvatarSprite(entries[i].Avatar);
                if (podiumAvatars[i] != null && s != null) podiumAvatars[i].sprite = s;
            }

            int listCount = Mathf.Max(0, entries.Count - podiumCount);
            EnsureRows(listCount);
            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < listCount;
                _rows[i].gameObject.SetActive(used);
                if (!used) continue;
                Entry e = entries[i + podiumCount];
                _rows[i].Set(i + podiumCount + 1, e.Name, e.Score, AvatarSprite(e.Avatar), e.IsLocal);
            }
        }

        private void RefreshTeams()
        {
            if (rowTemplate == null || _teams == null) return;
            List<TeamInfo> top = _teams.Top(teamCount);
            EnsureRows(top.Count);
            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < top.Count;
                _rows[i].gameObject.SetActive(used);
                if (!used) continue;
                TeamInfo t = top[i];
                _rows[i].Set(i + 1, t.name, _teams.ScoreOf(t), _teams.Database.Logo(t.logo), _teams.IsMine(t));
            }
        }

        private void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                LeaderboardRow row = Instantiate(rowTemplate, rowTemplate.transform.parent);
                row.gameObject.SetActive(true);
                _rows.Add(row);
            }
        }

        private List<Entry> BuildEntries(bool weekly)
        {
            var rng = new System.Random(weekly && _contest != null ? _contest.Week : 7919);
            int avatarCount = avatars != null ? avatars.Length : 0;
            int[] weeklyScores = weekly && _contest != null ? _contest.RivalScores(rivalNames.Length) : null;

            var entries = new List<Entry>(rivalNames.Length + 1);
            for (int i = 0; i < rivalNames.Length; i++)
            {
                int allTime = rng.Next(allTimeScore.x, allTimeScore.y + 1);
                entries.Add(new Entry
                {
                    Name = rivalNames[i],
                    Score = weeklyScores != null ? weeklyScores[i] : allTime,
                    Avatar = avatarCount > 0 ? rng.Next(avatarCount) : 0,
                });
            }
            int level = _currentLevel != null ? _currentLevel() : 1;
            entries.Add(new Entry
            {
                Name = _profile != null ? _profile.Name : "You",
                Score = weekly ? (_contest != null ? _contest.PlayerScore : 0) : level,
                Avatar = _profile != null ? _profile.AvatarId : 0,
                IsLocal = true,
            });
            entries.Sort((a, b) => b.Score != a.Score ? b.Score.CompareTo(a.Score) : a.IsLocal ? -1 : b.IsLocal ? 1 : 0);
            return entries;
        }

        private Sprite AvatarSprite(int id)
        {
            if (avatars == null || avatars.Length == 0) return null;
            return avatars[id >= 0 && id < avatars.Length ? id : 0];
        }
    }
}
