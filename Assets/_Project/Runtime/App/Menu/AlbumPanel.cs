using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using SnackyGo.Features.Gameplay;
using SnackyGo.Shared;

namespace SnackyGo.Game
{
    /// <summary>
    /// Tab Bộ sưu tập: album tranh pixel của mọi màn trong LevelDatabase. Màn đã thắng hiện tranh đủ màu,
    /// màn chưa qua hiện tranh xám mờ + ổ khóa. Vẽ lại khi mở tab; texture chỉ tạo lại khi ô đổi trạng thái.
    /// </summary>
    public class AlbumPanel : MenuPanel
    {
        [SerializeField] private AlbumCell cellTemplate;
        [SerializeField] private TMP_Text progressText;

        private LevelDatabase _levels;
        private Func<int> _currentLevel;
        private readonly List<AlbumCell> _cells = new List<AlbumCell>();
        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private readonly List<int> _state = new List<int>(); // -1 chưa vẽ, 0 khóa, 1 mở

        /// <summary><paramref name="currentLevelNumber"/>: số màn đang chơi (bắt đầu 1); các màn trước đó đã thắng.</summary>
        public void Init(LevelDatabase levels, Func<int> currentLevelNumber)
        {
            _levels = levels;
            _currentLevel = currentLevelNumber;
        }

        private void OnEnable() => Refresh();

        protected override void OnShown() => Refresh();

        private void OnDestroy()
        {
            for (int i = 0; i < _textures.Count; i++)
            {
                if (_textures[i] != null) Destroy(_textures[i]);
            }
            _textures.Clear();
        }

        public void Refresh()
        {
            if (_levels == null || cellTemplate == null) return;
            int count = _levels.LevelCount;
            int cleared = Mathf.Clamp((_currentLevel != null ? _currentLevel() : 1) - 1, 0, count);
            if (progressText != null) progressText.SetText("{0}/{1}", cleared, count);

            while (_cells.Count < count)
            {
                AlbumCell cell = Instantiate(cellTemplate, cellTemplate.transform.parent);
                cell.gameObject.SetActive(true);
                _cells.Add(cell);
                _textures.Add(null);
                _state.Add(-1);
            }

            for (int i = 0; i < count; i++)
            {
                int state = i < cleared ? 1 : 0;
                if (_state[i] == state) continue;
                _state[i] = state;
                if (_textures[i] != null) Destroy(_textures[i]);
                PictureData pic = _levels.GetPicture(_levels.GetLevel(i).pictureId);
                _textures[i] = pic != null && pic.width > 0 && pic.height > 0 ? pic.ToTexture(state == 1 ? 1f : 0f) : null;
                _cells[i].Set(i + 1, _textures[i], state == 1);
            }
        }
    }
}
