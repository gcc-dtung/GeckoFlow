#if UNITY_EDITOR
using System;
using UnityEngine;
#endif

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cầu nối truyền dữ liệu màn chơi tạm từ Level Editor sang Play mode thông qua <c>SessionState</c>.
    /// Màn Play-test chỉ được tiêu thụ một lần duy nhất khi <see cref="GameplayController.Init"/> chạy.
    /// </summary>
    public static class PlayTestLevel
    {
        /// <summary>Khóa lưu chuỗi JSON màn Play-test trong <c>UnityEditor.SessionState</c>.</summary>
        public const string SessionKey = "SnackyGo.PlayTestLevelJson";

        /// <summary>Đúng nếu hiện đang có chuỗi JSON màn Play-test chờ nạp trong Editor.</summary>
        public static bool HasPending
        {
            get
            {
#if UNITY_EDITOR
                return !string.IsNullOrWhiteSpace(UnityEditor.SessionState.GetString(SessionKey, string.Empty));
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Ghi chuỗi JSON màn chơi để lần vào Play kế tiếp nạp ngay thay cho màn mặc định.
        /// Truyền chuỗi rỗng hoặc <c>null</c> để xóa dữ liệu chờ.
        /// </summary>
        public static void Set(string levelJson)
        {
#if UNITY_EDITOR
            if (string.IsNullOrWhiteSpace(levelJson))
            {
                UnityEditor.SessionState.EraseString(SessionKey);
                return;
            }

            UnityEditor.SessionState.SetString(SessionKey, levelJson);
#endif
        }

        /// <summary>
        /// Đọc và xóa ngay dữ liệu màn Play-test (chỉ dùng một lần).
        /// Ngoài Editor luôn trả về <c>false</c>; nếu JSON lỗi sẽ ghi cảnh báo và trả về <c>false</c>.
        /// </summary>
        public static bool TryConsume(out LevelData level)
        {
            level = null;
#if UNITY_EDITOR
            string json = UnityEditor.SessionState.GetString(SessionKey, string.Empty);
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            UnityEditor.SessionState.EraseString(SessionKey);

            try
            {
                level = LevelData.FromJson(json);
                return level != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayTestLevel] Không thể giải mã JSON màn Play-test: {ex.Message}");
                level = null;
                return false;
            }
#else
            return false;
#endif
        }
    }
}
