using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cơ chế khóa &amp; chìa trên tắc kè (GDD mục 5.2): tắc kè bị xích khóa màu (vàng / bạc / đồng) không thể kéo.
    /// Khi tắc kè mang chìa cùng màu vào lỗ lần đầu, số chìa còn thiếu của màu đó giảm 1; đủ hết chìa cùng màu thì mọi tắc kè khóa màu đó mở.
    /// </summary>
    public sealed class LockKeyMechanic : BoardMechanicBase
    {
        private readonly Dictionary<int, string> _lockedGeckos;
        private readonly Dictionary<int, string> _keys;
        private readonly Dictionary<string, int> _missingKeys;
        private readonly List<int> _unlockBuffer;

        /// <summary>Phát ra khi một chìa vừa được dùng (giảm số chìa còn thiếu hoặc mở khóa một màu).</summary>
        public event Action Changed;

        /// <summary>Khởi tạo cơ chế khóa &amp; chìa trống.</summary>
        public LockKeyMechanic()
        {
            _lockedGeckos = new Dictionary<int, string>();
            _keys = new Dictionary<int, string>();
            _missingKeys = new Dictionary<string, int>();
            _unlockBuffer = new List<int>();
        }

        private LockKeyMechanic(
            Dictionary<int, string> lockedGeckos,
            Dictionary<int, string> keys,
            Dictionary<string, int> missingKeys)
        {
            _lockedGeckos = lockedGeckos;
            _keys = keys;
            _missingKeys = missingKeys;
            _unlockBuffer = new List<int>();
        }

        /// <summary>Gắn ổ khóa màu <paramref name="lockColor"/> lên tắc kè <paramref name="geckoId"/>.</summary>
        public void AddLock(int geckoId, string lockColor)
        {
            if (string.IsNullOrEmpty(lockColor))
            {
                throw new ArgumentException("Màu khóa không được rỗng.", nameof(lockColor));
            }

            _lockedGeckos[geckoId] = lockColor;
        }

        /// <summary>Gắn chìa màu <paramref name="lockColor"/> lên tắc kè <paramref name="geckoId"/>.</summary>
        public void AddKey(int geckoId, string lockColor)
        {
            if (string.IsNullOrEmpty(lockColor))
            {
                throw new ArgumentException("Màu chìa không được rỗng.", nameof(lockColor));
            }

            if (_keys.TryGetValue(geckoId, out string oldColor))
            {
                if (oldColor == lockColor)
                {
                    return;
                }

                DecrementMissing(oldColor);
            }

            _keys[geckoId] = lockColor;
            IncrementMissing(lockColor);
        }

        /// <summary>
        /// Chốt số chìa cần thiết cho mỗi màu khóa bằng đúng số tắc kè hiện đang mang chìa màu đó (gọi sau khi dựng màn).
        /// </summary>
        public void FinalizeNeeds()
        {
            _missingKeys.Clear();
            foreach (KeyValuePair<int, string> pair in _keys)
            {
                IncrementMissing(pair.Value);
            }
        }

        /// <summary>Kiểm tra tắc kè <paramref name="geckoId"/> hiện có đang bị khóa hay không và trả ra màu khóa tương ứng.</summary>
        public bool IsLocked(int geckoId, out string color)
        {
            if (_lockedGeckos.TryGetValue(geckoId, out string lockColor) && GetMissingKeys(lockColor) > 0)
            {
                color = lockColor;
                return true;
            }

            color = null;
            return false;
        }

        /// <summary>Lấy số chìa còn thiếu để mở mọi ổ khóa có màu <paramref name="color"/>.</summary>
        public int GetMissingKeys(string color)
        {
            if (string.IsNullOrEmpty(color))
            {
                return 0;
            }

            return _missingKeys.TryGetValue(color, out int missing) ? missing : 0;
        }

        /// <summary>Kiểm tra tắc kè <paramref name="geckoId"/> hiện còn mang chìa chưa dùng hay không và trả ra màu chìa.</summary>
        public bool HasKey(int geckoId, out string color)
        {
            if (_keys.TryGetValue(geckoId, out string keyColor))
            {
                color = keyColor;
                return true;
            }

            color = null;
            return false;
        }

        /// <inheritdoc />
        public override bool CanMove(BoardModel board, Gecko gecko)
        {
            return gecko == null || !IsLocked(gecko.Id, out _);
        }

        /// <inheritdoc />
        public override StepBlock GetMoveBlock(BoardModel board, Gecko gecko)
        {
            if (gecko != null && IsLocked(gecko.Id, out _))
            {
                return StepBlock.GeckoLocked;
            }

            return StepBlock.None;
        }

        /// <inheritdoc />
        public override bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            return gecko == null || !IsLocked(gecko.Id, out _);
        }

        /// <inheritdoc />
        public override void OnGeckoExited(BoardModel board, Gecko gecko, ExitInfo info)
        {
            // Chìa chỉ dùng đúng 1 lần khi tắc kè mang chìa vào lỗ lần đầu tiên.
            UseKey(info.GeckoId);
        }

        /// <inheritdoc />
        public override void OnGeckoRemoved(BoardModel board, Gecko gecko)
        {
            // Con mang chìa bị Xóa màu: coi như chìa đã dùng, không thì ổ khóa không bao giờ mở.
            if (gecko != null)
            {
                UseKey(gecko.Id);
            }
        }

        private void UseKey(int geckoId)
        {
            if (!_keys.TryGetValue(geckoId, out string keyColor))
            {
                return;
            }

            _keys.Remove(geckoId);
            DecrementMissing(keyColor);

            if (GetMissingKeys(keyColor) <= 0)
            {
                UnlockColor(keyColor);
            }

            Changed?.Invoke();
        }

        /// <inheritdoc />
        public override bool TryHammer(BoardModel board, Cell cell)
        {
            if (board == null)
            {
                return false;
            }

            int geckoId = board.GeckoIdAt(cell);
            if (geckoId < 0 || !IsLocked(geckoId, out _))
            {
                return false;
            }

            _lockedGeckos.Remove(geckoId);
            Changed?.Invoke();
            return true;
        }

        /// <inheritdoc />
        public override IBoardMechanic Clone()
        {
            Dictionary<int, string> lockedCopy = new Dictionary<int, string>(_lockedGeckos.Count);
            foreach (KeyValuePair<int, string> pair in _lockedGeckos)
            {
                lockedCopy.Add(pair.Key, pair.Value);
            }

            Dictionary<int, string> keysCopy = new Dictionary<int, string>(_keys.Count);
            foreach (KeyValuePair<int, string> pair in _keys)
            {
                keysCopy.Add(pair.Key, pair.Value);
            }

            Dictionary<string, int> missingCopy = new Dictionary<string, int>(_missingKeys.Count);
            foreach (KeyValuePair<string, int> pair in _missingKeys)
            {
                missingCopy.Add(pair.Key, pair.Value);
            }

            return new LockKeyMechanic(lockedCopy, keysCopy, missingCopy);
        }

        private void IncrementMissing(string color)
        {
            if (_missingKeys.TryGetValue(color, out int count))
            {
                _missingKeys[color] = count + 1;
            }
            else
            {
                _missingKeys[color] = 1;
            }
        }

        private void DecrementMissing(string color)
        {
            if (!_missingKeys.TryGetValue(color, out int count))
            {
                return;
            }

            int next = count - 1;
            if (next > 0)
            {
                _missingKeys[color] = next;
            }
            else
            {
                _missingKeys.Remove(color);
            }
        }

        private void UnlockColor(string lockColor)
        {
            _unlockBuffer.Clear();
            foreach (KeyValuePair<int, string> pair in _lockedGeckos)
            {
                if (pair.Value == lockColor)
                {
                    _unlockBuffer.Add(pair.Key);
                }
            }

            for (int i = 0; i < _unlockBuffer.Count; i++)
            {
                _lockedGeckos.Remove(_unlockBuffer[i]);
            }

            _unlockBuffer.Clear();
        }
    }
}
