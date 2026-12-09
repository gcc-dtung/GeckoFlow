using System;
using System.Collections.Generic;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Section <c>"tutorial"</c> trong save: lưu trạng thái hoàn thành tutorial màn 1–2,
    /// danh sách cơ chế đã xem popup giới thiệu và danh sách màn đã chạy tutorial.
    /// </summary>
    [Serializable]
    public class TutorialSave
    {
        public const string Key = "tutorial";

        /// <summary>Đúng khi người chơi đã hoàn thành tutorial màn 1–2 (hoặc đã thắng màn 2).</summary>
        public bool tutorialDone;

        /// <summary>Danh sách mã cơ chế đã xem popup giới thiệu (ví dụ: "frozen_gecko", "rock").</summary>
        public List<string> seenMechanics = new List<string>();

        /// <summary>Danh sách <see cref="LevelData.id"/> đã chạy xong (hoặc bỏ qua) tutorial.</summary>
        public List<string> completedTutorialLevels = new List<string>();
    }

    /// <summary>
    /// Lớp logic thuần C# thao tác trên <see cref="TutorialSave"/> qua <see cref="ISaveService"/>:
    /// lọc cơ chế chưa xem (tối đa 2 trang / màn), đánh dấu đã xem / đã xong tutorial, tôn trọng cờ Play-test (không lưu)
    /// và hỗ trợ đặt lại cho Cheat. Tách khỏi MonoBehaviour để kiểm thử EditMode trực tiếp.
    /// </summary>
    public sealed class TutorialProgress
    {
        /// <summary>Số trang popup giới thiệu cơ chế tối đa trên mỗi màn chơi (GDD 8.3).</summary>
        public const int MaxMechanicPagesPerLevel = 2;

        /// <summary>Chỉ số màn 0-based đánh dấu hoàn thành cụm tutorial màn 1–2 (màn 2 = chỉ số 1).</summary>
        public const int FinalTutorialLevelIndex = 1;

        private readonly ISaveService _save;
        private readonly TutorialSave _data;

        /// <summary>Dữ liệu save sống gắn với section <see cref="TutorialSave.Key"/>.</summary>
        public TutorialSave Data => _data;

        /// <summary>Đúng nếu người chơi đã hoàn thành cụm tutorial màn 1–2.</summary>
        public bool IsTutorialDone => _data != null && _data.tutorialDone;

        /// <summary>Khởi tạo bộ quản lý tiến trình tutorial từ <paramref name="save"/> (<c>null</c> = chỉ nhớ tạm trong phiên).</summary>
        public TutorialProgress(ISaveService save)
        {
            _save = save;
            _data = save != null ? save.Get<TutorialSave>(TutorialSave.Key) : new TutorialSave();
            EnsureLists();
        }

        /// <summary>Kiểm tra cơ chế <paramref name="mechanicId"/> đã được người chơi xem popup hay chưa.</summary>
        public bool HasSeenMechanic(string mechanicId)
        {
            if (string.IsNullOrEmpty(mechanicId))
            {
                return false;
            }

            EnsureLists();
            return _data.seenMechanics.Contains(mechanicId);
        }

        /// <summary>
        /// Lọc danh sách mã cơ chế cần giới thiệu cho màn hiện tại (bỏ trùng, tối đa <paramref name="maxCount"/> mục).
        /// Ở chế độ Play-test (<paramref name="isPlayTest"/> = <c>true</c>): vẫn trả về cả các cơ chế đã xem để tiện thử.
        /// </summary>
        public List<string> GetUnseenMechanics(
            IReadOnlyList<string> introMechanics,
            bool isPlayTest,
            int maxCount = MaxMechanicPagesPerLevel)
        {
            List<string> result = new List<string>();
            if (introMechanics == null || introMechanics.Count == 0 || maxCount <= 0)
            {
                return result;
            }

            EnsureLists();
            for (int i = 0; i < introMechanics.Count && result.Count < maxCount; i++)
            {
                string id = introMechanics[i];
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }

                if (result.Contains(id))
                {
                    continue;
                }

                if (!isPlayTest && _data.seenMechanics.Contains(id))
                {
                    continue;
                }

                result.Add(id);
            }

            return result;
        }

        /// <summary>Đánh dấu danh sách cơ chế là đã xem và gọi <see cref="ISaveService.MarkDirty"/> (bỏ qua khi Play-test).</summary>
        public void MarkMechanicsSeen(IReadOnlyList<string> mechanicIds, bool isPlayTest)
        {
            if (isPlayTest || mechanicIds == null || mechanicIds.Count == 0)
            {
                return;
            }

            EnsureLists();
            bool changed = false;
            for (int i = 0; i < mechanicIds.Count; i++)
            {
                string id = mechanicIds[i];
                if (!string.IsNullOrEmpty(id) && !_data.seenMechanics.Contains(id))
                {
                    _data.seenMechanics.Add(id);
                    changed = true;
                }
            }

            if (changed)
            {
                _save?.MarkDirty();
            }
        }

        /// <summary>Kiểm tra màn <paramref name="levelId"/> đã hoàn thành (hoặc bỏ qua) tutorial hay chưa.</summary>
        public bool HasCompletedLevelTutorial(string levelId, int levelIndex = -1)
        {
            string key = ResolveLevelKey(levelId, levelIndex);
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            EnsureLists();
            return _data.completedTutorialLevels.Contains(key);
        }

        /// <summary>Kiểm tra màn chơi có nên chạy tutorial hay không (có bước tutorial và chưa xong, hoặc đang Play-test).</summary>
        public bool ShouldPlayLevelTutorial(LevelData level, int levelIndex, bool isPlayTest)
        {
            if (level == null || level.tutorial == null || level.tutorial.Count == 0)
            {
                return false;
            }

            if (isPlayTest)
            {
                return true;
            }

            return !HasCompletedLevelTutorial(level.id, levelIndex);
        }

        /// <summary>
        /// Ghi nhận hoàn thành (hoặc bỏ qua) tutorial của màn <paramref name="levelId"/>.
        /// Nếu <paramref name="levelIndex"/> &gt;= 1 (từ màn 2 trở đi) thì đồng thời bật <see cref="TutorialSave.tutorialDone"/>.
        /// Ở chế độ Play-test: không ghi gì vào save.
        /// </summary>
        public void MarkLevelTutorialCompleted(string levelId, int levelIndex, bool isPlayTest)
        {
            if (isPlayTest)
            {
                return;
            }

            EnsureLists();
            bool changed = false;
            string key = ResolveLevelKey(levelId, levelIndex);
            if (!string.IsNullOrEmpty(key) && !_data.completedTutorialLevels.Contains(key))
            {
                _data.completedTutorialLevels.Add(key);
                changed = true;
            }

            if (levelIndex >= FinalTutorialLevelIndex && !_data.tutorialDone)
            {
                _data.tutorialDone = true;
                changed = true;
            }

            if (changed)
            {
                _save?.MarkDirty();
            }
        }

        /// <summary>Đánh dấu đã hoàn thành tutorial màn 1–2 (gọi khi thắng màn 2 trở đi, bỏ qua nếu Play-test).</summary>
        public void MarkTutorialDone(bool isPlayTest)
        {
            if (isPlayTest || _data.tutorialDone)
            {
                return;
            }

            _data.tutorialDone = true;
            _save?.MarkDirty();
        }

        /// <summary>Xóa danh sách cơ chế đã xem để xem lại các popup giới thiệu cơ chế (Cheat).</summary>
        public void ResetSeenMechanics()
        {
            EnsureLists();
            if (_data.seenMechanics.Count == 0)
            {
                return;
            }

            _data.seenMechanics.Clear();
            _save?.MarkDirty();
        }

        /// <summary>Xóa toàn bộ dữ liệu tutorial để chơi lại từ đầu (Cheat).</summary>
        public void ResetAll()
        {
            EnsureLists();
            _data.tutorialDone = false;
            _data.seenMechanics.Clear();
            _data.completedTutorialLevels.Clear();
            _save?.MarkDirty();
        }

        private void EnsureLists()
        {
            if (_data.seenMechanics == null)
            {
                _data.seenMechanics = new List<string>();
            }

            if (_data.completedTutorialLevels == null)
            {
                _data.completedTutorialLevels = new List<string>();
            }
        }

        private static string ResolveLevelKey(string levelId, int levelIndex)
        {
            if (!string.IsNullOrEmpty(levelId))
            {
                return levelId;
            }

            return levelIndex >= 0 ? $"level_{levelIndex}" : string.Empty;
        }
    }
}
