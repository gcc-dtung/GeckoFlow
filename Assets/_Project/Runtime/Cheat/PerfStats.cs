#if !DISABLE_CHEATS
using Unity.Profiling;
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Số liệu render để so FPS với số draw call / batch (ProfilerRecorder, chỉ chạy khi bộ đếm FPS đang bật).
    /// Bản build thường (không Development Build) không có số liệu: <see cref="Available"/> = false.
    /// </summary>
    public static class PerfStats
    {
        private static ProfilerRecorder _draw, _batches, _setPass, _tris;
        private static bool _on;

        public static bool Available => _on && _draw.Valid;
        public static long DrawCalls { get; private set; }
        public static long Batches { get; private set; }
        public static long SetPassCalls { get; private set; }
        public static long Triangles { get; private set; }

        // Tắt Domain Reload: recorder cũ đã bị hủy, nên xóa cờ để lần Play sau tạo lại.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _on = false;

        /// <summary>Bật / tắt thu số liệu (gọi đều đặn, chỉ tạo / hủy recorder khi trạng thái đổi) và đọc giá trị frame mới nhất.</summary>
        public static void Sync(bool enable)
        {
            if (enable && !_on)
            {
                _draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
                _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                _on = true;
            }
            else if (!enable && _on)
            {
                Dispose();
            }

            if (!Available) return;
            DrawCalls = _draw.LastValue;
            Batches = _batches.LastValue;
            SetPassCalls = _setPass.LastValue;
            Triangles = _tris.LastValue;
        }

        public static void Dispose()
        {
            _draw.Dispose();
            _batches.Dispose();
            _setPass.Dispose();
            _tris.Dispose();
            _on = false;
        }

        /// <summary>Hai dòng chữ cho ô đếm (rỗng dòng 2 khi không có số liệu).</summary>
        public static string Line() => Available
            ? $"DC {DrawCalls} · Batch {Batches} · SetPass {SetPassCalls}\nTri {Triangles / 1000f:0.#}k"
            : "Không có số render\n(cần Development Build)";
    }
}
#endif
