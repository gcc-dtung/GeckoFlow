using System;
using System.Text;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Features.Profile
{
    /// <summary>
    /// Hồ sơ người chơi máy này: tạo lần đầu (ID 8 số, tên "Player xxxx"), đổi tên. Bảng xếp hạng / Đội đọc tên + avatar.
    /// Rút gọn từ TestProject PlayerProfileService (bỏ chỉ số, khung, kiểu tên, huy hiệu).
    /// </summary>
    public sealed class PlayerProfileService
    {
        public const int NameMinLength = 2;
        public const int NameMaxLength = 16;

        private readonly ISaveService _save;
        private readonly ProfileSave _data;

        public event Action Changed;

        public PlayerProfileService(ISaveService save, IClock clock)
        {
            _save = save;
            _data = save.Get<ProfileSave>(ProfileSave.Key);
            bool changed = false;
            if (string.IsNullOrEmpty(_data.playerId))
            {
                _data.playerId = new Random().Next(10_000_000, 100_000_000).ToString();
                changed = true;
            }
            if (string.IsNullOrEmpty(_data.name))
            {
                _data.name = "Player " + _data.playerId.Substring(_data.playerId.Length - 4);
                changed = true;
            }
            if (_data.createdAt <= 0)
            {
                _data.createdAt = clock != null ? clock.UtcNowSeconds : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                changed = true;
            }
            if (changed)
            {
                _save.MarkDirty();
            }
        }

        public string PlayerId => _data.playerId;
        public string Name => _data.name;
        public int AvatarId => _data.avatar;

        /// <summary>Đổi tên (cắt khoảng trắng, bỏ ký tự điều khiển, 2..16 ký tự). False nếu tên không hợp lệ.</summary>
        public bool Rename(string name)
        {
            string clean = Clean(name);
            if (clean.Length < NameMinLength)
            {
                return false;
            }
            if (_data.name != clean)
            {
                _data.name = clean;
                _save.MarkDirty();
                Changed?.Invoke();
            }
            return true;
        }

        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
            {
                if (!char.IsControl(c))
                {
                    sb.Append(c);
                }
            }
            string s = sb.ToString().Trim();
            return s.Length > NameMaxLength ? s.Substring(0, NameMaxLength).Trim() : s;
        }
    }
}
