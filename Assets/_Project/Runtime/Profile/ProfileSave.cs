using System;

namespace SnackyGo.Features.Profile
{
    /// <summary>Hồ sơ người chơi máy này (section "profile"): ID, tên hiển thị, avatar.</summary>
    [Serializable]
    public class ProfileSave
    {
        public const string Key = "profile";

        public string playerId;  // 8 số ngẫu nhiên, tạo lần đầu
        public string name;      // tên hiển thị
        public int avatar;       // chỉ số avatar (bảng xếp hạng / đội)
        public long createdAt;   // unix giây, lần đầu mở game
    }
}
