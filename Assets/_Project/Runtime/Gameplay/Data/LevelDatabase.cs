using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Kho dữ liệu màn chơi và tranh pixel dạng <see cref="ScriptableObject"/>.
    /// Tham chiếu trực tiếp các <see cref="TextAsset"/> JSON (không dùng Resources.Load),
    /// giải mã lười (lazy) và lưu cache trong dictionary.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "SnackyGo/Config/Level Database")]
    public class LevelDatabase : ScriptableObject
    {
        [SerializeField] private List<TextAsset> levels = new List<TextAsset>();
        [SerializeField] private List<TextAsset> pictures = new List<TextAsset>();

        [NonSerialized] private Dictionary<int, LevelData> _levelCache;
        [NonSerialized] private Dictionary<string, PictureData> _pictureCache;
        [NonSerialized] private int _nextPictureIndex;

        /// <summary>Tổng số màn chơi hiện có trong database.</summary>
        public int LevelCount => levels != null ? levels.Count : 0;

        /// <summary>
        /// Lấy <see cref="LevelData"/> theo chỉ số <paramref name="index"/> (0-based).
        /// Giải mã JSON ở lần truy cập đầu tiên rồi trả về bản cache.
        /// </summary>
        public LevelData GetLevel(int index)
        {
            int count = LevelCount;
            if (index < 0 || index >= count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    $"Chỉ số màn {index} nằm ngoài phạm vi 0..{count - 1}.");
            }

            if (_levelCache == null)
            {
                _levelCache = new Dictionary<int, LevelData>();
            }

            if (_levelCache.TryGetValue(index, out LevelData cached))
            {
                return cached;
            }

            TextAsset asset = levels[index];
            if (asset == null)
            {
                throw new InvalidOperationException($"TextAsset màn chơi thứ {index} trong LevelDatabase bị null.");
            }

            LevelData data = LevelData.FromJson(asset.text);
            _levelCache[index] = data;
            return data;
        }

        /// <summary>
        /// Tìm <see cref="PictureData"/> theo mã <paramref name="id"/>; trả về <c>null</c> nếu không tìm thấy.
        /// Giải mã lười từng <see cref="TextAsset"/> cho tới khi gặp đúng <paramref name="id"/> và lưu cache.
        /// </summary>
        public PictureData GetPicture(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (_pictureCache == null)
            {
                _pictureCache = new Dictionary<string, PictureData>();
            }

            if (_pictureCache.TryGetValue(id, out PictureData cached))
            {
                return cached;
            }

            if (pictures == null)
            {
                return null;
            }

            while (_nextPictureIndex < pictures.Count)
            {
                TextAsset asset = pictures[_nextPictureIndex];
                _nextPictureIndex++;

                if (asset == null || string.IsNullOrWhiteSpace(asset.text))
                {
                    continue;
                }

                PictureData parsed = PictureData.FromJson(asset.text);
                string key = !string.IsNullOrEmpty(parsed.id) ? parsed.id : asset.name;
                _pictureCache[key] = parsed;

                if (key == id)
                {
                    return parsed;
                }
            }

            return null;
        }

        private void OnEnable()
        {
            ResetCache();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ResetCache();
        }
#endif

        /// <summary>Xóa cache màn / tranh (Editor gọi khi file JSON trong Data/ đổi để không đọc bản cũ).</summary>
        public void ResetCache()
        {
            _levelCache = null;
            _pictureCache = null;
            _nextPictureIndex = 0;
        }
    }
}
