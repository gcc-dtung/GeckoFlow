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
                    title = "Frozen Snake",
                    rule = "Can't move. Ice drops by 1 each move, breaks at 0.",
                    badgeColor = new Color32(0x45, 0xB8, 0xF5, 0xFF)
                },
                new MechanicInfo
                {
                    id = "frozen_hole",
                    title = "Frozen Hole",
                    rule = "Closed until the ice melts (−1 each move).",
                    badgeColor = new Color32(0x2E, 0x86, 0xDE, 0xFF)
                },
                new MechanicInfo
                {
                    id = "rock",
                    title = "Rock",
                    rule = "Blocks the tile. −1 each move, breaks at 0.",
                    badgeColor = new Color32(0x7F, 0x8C, 0x8D, 0xFF)
                },
                new MechanicInfo
                {
                    id = "lock_key",
                    title = "Lock & Key",
                    rule = "Unlocks when every snake with a matching key is home.",
                    badgeColor = new Color32(0xF3, 0x9C, 0x12, 0xFF)
                },
                new MechanicInfo
                {
                    id = "spawner",
                    title = "Snake Nest",
                    rule = "At 0 it releases a snake next to it.",
                    badgeColor = new Color32(0x9B, 0x59, 0xB6, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.HiddenColor,
                    title = "Hidden Colour",
                    rule = "Grey snake with a ?. Can move but can't go home; −1 each move, colour shows at 0.",
                    badgeColor = new Color32(0xD5, 0xD2, 0xC8, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.Nested,
                    title = "Nested",
                    rule = "When it goes home, the snake inside pops out (colour on its back).",
                    badgeColor = new Color32(0xE6, 0x7E, 0x22, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.ColorFloor,
                    title = "Colour Floor",
                    rule = "Only the same colour can cross.",
                    badgeColor = new Color32(0x1A, 0xBC, 0x9C, 0xFF)
                },
                new MechanicInfo
                {
                    id = MechanicKeys.Linked,
                    title = "Linked",
                    rule = "Moves as one. The head splits off at a matching hole.",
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
