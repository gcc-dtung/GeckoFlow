using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Phần rắn của hiệu ứng vào màn (do <see cref="PictureView"/> điều phối, chạy cùng lúc sóng tranh):
    /// rắn nằm sẵn trên bảng, lần lượt pop nhẹ 1 cái (<see cref="GeckoView.PlayPunch()"/>) theo sóng lan từ tâm bảng, tính ở ô đầu rắn.
    /// </summary>
    public partial class BoardView
    {
        // Giây trễ thêm cho mỗi ô khoảng cách (ô đầu rắn) tính từ tâm bảng.
        private const float SnakeWaveStep = 0.06f;
        // Thời gian pop của GeckoView.PlayPunch (0,08 + 0,18 giây).
        private const float SnakePopTime = 0.26f;

        private readonly List<Tween> _introTweens = new List<Tween>();

        /// <summary>Độ trễ sóng của ô <paramref name="cell"/>: khoảng cách (đơn vị ô) tới tâm lưới × <paramref name="step"/>.</summary>
        public static float WaveDelay(Cell cell, int rows, int cols, float step)
        {
            float dr = cell.R - ((rows - 1) * 0.5f);
            float dc = cell.C - ((cols - 1) * 0.5f);
            return Mathf.Sqrt((dr * dr) + (dc * dc)) * step;
        }

        /// <summary>Cho mọi rắn pop nhẹ theo sóng sau <paramref name="startDelay"/> giây. Trả về thời điểm con cuối pop xong.</summary>
        internal float PlaySnakeIntro(float startDelay)
        {
            StopIntro();
            if (_board == null)
            {
                return 0f;
            }

            float end = 0f;
            for (int i = 0; i < _activeGeckoCount; i++)
            {
                GeckoView view = _geckoPool[i];
                Gecko gecko = view != null ? view.Gecko : null;
                if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0 || !view.gameObject.activeSelf)
                {
                    continue;
                }

                float delay = startDelay + WaveDelay(gecko.Cells[0], _board.Rows, _board.Cols, SnakeWaveStep);
                end = Mathf.Max(end, delay + SnakePopTime);
                _introTweens.Add(DOVirtual.DelayedCall(delay, view.PlayPunch).SetLink(view.gameObject));
            }

            return end;
        }

        /// <summary>Hủy các lượt pop rắn còn chờ (pop đang chạy tự về cỡ gốc khi bị kill).</summary>
        internal void StopIntro()
        {
            for (int i = 0; i < _introTweens.Count; i++)
            {
                _introTweens[i]?.Kill();
            }

            _introTweens.Clear();
        }
    }
}
