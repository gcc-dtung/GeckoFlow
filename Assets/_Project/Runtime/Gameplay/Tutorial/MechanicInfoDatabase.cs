using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Thông tin hiển thị trong popup giới thiệu một cơ chế bảng (GDD mục 5.2, 8.3).
    /// </summary>
    [Serializable]
    public class MechanicInfo
    {
        /// <summary>Mã định danh cơ chế khớp với <see cref="LevelData.introMechanics"/> (vd: "frozen_gecko").</summary>
        public string id;

        /// <summary>Tên tiếng Việt hiển thị trên tiêu đề popup.</summary>
        public string title;

        /// <summary>Một câu ngắn giải thích luật cơ chế.</summary>
        [TextArea(2, 4)]
        public string rule;

        /// <summary>Ảnh icon minh họa thật; nếu để trống popup sẽ hiện ô màu cùng chữ cái đầu của tên.</summary>
        public Sprite icon;

        /// <summary>Màu nền ô biểu tượng dự phòng khi chưa có <see cref="icon"/>.</summary>
        public Color badgeColor = new Color32(0x2F, 0x80, 0xED, 0xFF);
    }

    /// <summary>
    /// Bảng thông tin giới thiệu các cơ chế gameplay (<c>Data/Config/MechanicInfoDatabase.asset</c>).
    /// Gán vào <c>GameConfig.mechanicInfos</c> để <see cref="MechanicIntro"/> tra cứu khi vào màn có cơ chế mới.
    /// </summary>
    [CreateAssetMenu(menuName = "SnackyGo/Config/Mechanic Info Database", fileName = "MechanicInfoDatabase")]
    public class MechanicInfoDatabase : ScriptableObject
    {
        public List<MechanicInfo> entries = new List<MechanicInfo>();

        /// <summary>Tìm thông tin cơ chế theo <paramref name="mechanicId"/>; trả về <c>null</c> nếu không có.</summary>
        public MechanicInfo Get(string mechanicId)
        {
            if (entries == null || string.IsNullOrEmpty(mechanicId))
            {
                return null;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                MechanicInfo entry = entries[i];
                if (entry != null && string.Equals(entry.id, mechanicId, StringComparison.Ordinal))
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Tạo danh sách 9 cơ chế mặc định theo GDD mục 5.2 (đợt 1 + đợt 2).</summary>
        public static List<MechanicInfo> CreateDefaultEntries()
        {
            return new List<MechanicInfo>
            {
                new MechanicInfo
                {
                    id = "frozen_gecko",
                    title = "Tắc kè đóng băng",
                    rule = "Không kéo được. Mỗi lượt băng giảm 1, về 0 thì vỡ.",
                    badgeColor = new Color32(0x45, 0xB8, 0xF5, 0xFF)
                },
                new MechanicInfo
                {
                    id = "frozen_hole",
                    title = "Lỗ đóng băng",
                    rule = "Chưa vào được tới khi băng tan (mỗi lượt −1).",
                    badgeColor = new Color32(0x2E, 0x86, 0xDE, 0xFF)
                },
                new MechanicInfo
                {
                    id = "rock",
                    title = "Đá có số",
                    rule = "Chặn ô. Mỗi lượt −1, về 0 thì vỡ.",
                    badgeColor = new Color32(0x7F, 0x8C, 0x8D, 0xFF)
                },
                new MechanicInfo
                {
                    id = "lock_key",
                    title = "Khóa & chìa",
                    rule = "Tắc kè bị khóa mở khi mọi tắc kè mang chìa cùng màu đã vào lỗ.",
                    badgeColor = new Color32(0xF3, 0x9C, 0x12, 0xFF)
                },
                new MechanicInfo
                {
                    id = "spawner",
                    title = "Ổ nhả tắc kè",
                    rule = "Đếm về 0 thì nhả 1 tắc kè ra ô trống bên cạnh.",
                    badgeColor = new Color32(0x9B, 0x59, 0xB6, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.HiddenColor,
                    title = "Giấu màu",
                    rule = "Thân vân xám có dấu ? và số lượt còn lại. Kéo được nhưng chưa vào lỗ được; mỗi lượt −1, về 0 thì lộ màu.",
                    badgeColor = new Color32(0xD5, 0xD2, 0xC8, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.Nested,
                    title = "Lồng nhau",
                    rule = "Vào lỗ xong, tắc kè bên trong lộ ra ngay tại chỗ (màu ở giữa lưng).",
                    badgeColor = new Color32(0xE6, 0x7E, 0x22, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.ColorFloor,
                    title = "Sàn màu",
                    rule = "Ô sàn màu chỉ cho tắc kè cùng màu đi qua.",
                    badgeColor = new Color32(0x1A, 0xBC, 0x9C, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.Linked,
                    title = "Dính nối đuôi",
                    rule = "Nhiều đoạn màu đi như 1 con. Đoạn ở đầu vào lỗ đúng màu thì tách ra.",
                    badgeColor = new Color32(0xE8, 0x43, 0x93, 0xFF)
                }
            };
        }

        /// <summary>Tra cứu thông tin dự phòng cho các cơ chế mặc định khi chưa gán asset <see cref="MechanicInfoDatabase"/>.</summary>
        public static MechanicInfo GetFallback(string mechanicId)
        {
            if (string.IsNullOrEmpty(mechanicId))
            {
                return null;
            }

            List<MechanicInfo> defaults = CreateDefaultEntries();
            for (int i = 0; i < defaults.Count; i++)
            {
                if (string.Equals(defaults[i].id, mechanicId, StringComparison.Ordinal))
                {
                    return defaults[i];
                }
            }

            return new MechanicInfo
            {
                id = mechanicId,
                title = mechanicId,
                rule = string.Empty,
                badgeColor = new Color32(0x2F, 0x80, 0xED, 0xFF)
            };
        }

        private void Reset()
        {
            FillDefaults();
        }

        /// <summary>Điền sẵn 9 cơ chế mặc định theo GDD 5.2 (đợt 1 + đợt 2).</summary>
        [ContextMenu("Điền 9 cơ chế mặc định")]
        public void FillDefaults()
        {
            entries = CreateDefaultEntries();
        }
    }
}
