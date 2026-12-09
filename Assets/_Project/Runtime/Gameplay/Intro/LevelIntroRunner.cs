using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ điều phối hàng đợi <see cref="ILevelIntro"/> thuần C# (tách khỏi MonoBehaviour để dễ kiểm thử EditMode):
    /// sắp xếp theo <see cref="ILevelIntro.Order"/>, khóa input ngay khi có intro cần chạy, chờ <see cref="ILevelIntro.StartDelay"/>,
    /// chạy lần lượt từng intro và mở khóa khi hoàn tất hoặc khi bị <see cref="Cancel"/>.
    /// </summary>
    public sealed class LevelIntroRunner
    {
        private readonly List<ILevelIntro> _intros = new List<ILevelIntro>();
        private readonly List<ILevelIntro> _pending = new List<ILevelIntro>();
        private readonly Action<bool> _setInputLocked;
        private readonly Action<float, Action> _scheduleDelay;
        private readonly Action _cancelDelay;
        private readonly Func<ILevelIntro, bool> _isAlive;

        private LevelIntroContext _context;
        private ILevelIntro _current;
        private int _pendingIndex;
        private int _runId;
        private bool _isRunning;
        private bool _waitingDelay;

        /// <summary>Đúng khi hàng đợi đang chạy hoặc đang chờ độ trễ của một intro.</summary>
        public bool IsRunning => _isRunning;

        /// <summary>Intro hiện đang chạy <see cref="ILevelIntro.Play"/>, hoặc <c>null</c> nếu đang chờ / rảnh.</summary>
        public ILevelIntro Current => _current;

        /// <summary>
        /// Tạo runner điều phối intro.
        /// </summary>
        /// <param name="intros">Danh sách intro cần quản lý (sẽ được tự động sắp xếp tăng dần theo <see cref="ILevelIntro.Order"/>).</param>
        /// <param name="setInputLocked">Callback khóa (<c>true</c>) / mở khóa (<c>false</c>) input.</param>
        /// <param name="scheduleDelay">Callback hẹn gọi hành động sau <c>delay</c> giây; <c>null</c> = chạy ngay.</param>
        /// <param name="cancelDelay">Callback hủy hẹn giờ đang chờ khi bị <see cref="Cancel"/>.</param>
        /// <param name="isAlive">Callback kiểm tra đối tượng intro còn sống (chặn Unity destroyed object); <c>null</c> = chỉ kiểm null.</param>
        public LevelIntroRunner(
            IEnumerable<ILevelIntro> intros,
            Action<bool> setInputLocked,
            Action<float, Action> scheduleDelay = null,
            Action cancelDelay = null,
            Func<ILevelIntro, bool> isAlive = null)
        {
            _setInputLocked = setInputLocked;
            _scheduleDelay = scheduleDelay;
            _cancelDelay = cancelDelay;
            _isAlive = isAlive ?? DefaultIsAlive;
            SetIntros(intros);
        }

        /// <summary>Cập nhật danh sách intro và sắp xếp tăng dần theo <see cref="ILevelIntro.Order"/>.</summary>
        public void SetIntros(IEnumerable<ILevelIntro> intros)
        {
            _intros.Clear();
            if (intros == null)
            {
                return;
            }

            foreach (ILevelIntro intro in intros)
            {
                if (intro != null && !_intros.Contains(intro))
                {
                    _intros.Add(intro);
                }
            }

            _intros.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        /// <summary>
        /// Bắt đầu chạy hàng đợi intro cho màn <paramref name="context"/>.
        /// Hủy mọi intro đang chạy trước đó; nếu có ít nhất 1 intro cần chạy thì khóa input ngay và trả về <c>true</c>.
        /// </summary>
        public bool Begin(LevelIntroContext context)
        {
            Cancel();

            _context = context;
            _pending.Clear();
            for (int i = 0; i < _intros.Count; i++)
            {
                ILevelIntro intro = _intros[i];
                if (_isAlive(intro) && intro.ShouldPlay(context))
                {
                    _pending.Add(intro);
                }
            }

            if (_pending.Count == 0)
            {
                return false;
            }

            _runId++;
            int runId = _runId;
            _pendingIndex = 0;
            _isRunning = true;
            _waitingDelay = false;

            _setInputLocked?.Invoke(true);
            RunNext(runId);
            return true;
        }

        /// <summary>Hủy intro đang chạy và toàn bộ hàng đợi, hủy độ trễ đang chờ và mở khóa input.</summary>
        public void Cancel()
        {
            _runId++;
            _cancelDelay?.Invoke();
            _waitingDelay = false;

            ILevelIntro active = _current;
            _current = null;

            _pending.Clear();
            _pendingIndex = 0;
            _isRunning = false;

            if (active != null && _isAlive(active))
            {
                active.Cancel();
            }

            _setInputLocked?.Invoke(false);
        }

        private void RunNext(int runId)
        {
            while (runId == _runId && _pendingIndex < _pending.Count)
            {
                ILevelIntro intro = _pending[_pendingIndex++];
                if (!_isAlive(intro) || !intro.ShouldPlay(_context))
                {
                    continue;
                }

                float delay = intro.StartDelay;
                if (delay > 0f && _scheduleDelay != null)
                {
                    _setInputLocked?.Invoke(true);
                    _waitingDelay = true;
                    _scheduleDelay(delay, () =>
                    {
                        if (runId != _runId)
                        {
                            return;
                        }

                        _waitingDelay = false;
                        if (!PlayIntro(intro, runId))
                        {
                            return;
                        }

                        RunNext(runId);
                    });
                    return;
                }

                if (!PlayIntro(intro, runId))
                {
                    return;
                }
            }

            if (runId == _runId && _current == null && !_waitingDelay)
            {
                _pending.Clear();
                _pendingIndex = 0;
                _isRunning = false;
                _setInputLocked?.Invoke(false);
            }
        }

        /// <summary>
        /// Gọi <see cref="ILevelIntro.Play"/>. Trả về <c>true</c> nếu intro đã hoàn tất đồng bộ (hoặc bị bỏ qua)
        /// để vòng lặp tiếp tục chạy intro kế; trả về <c>false</c> nếu đang chờ callback bất đồng bộ hoặc đã bị hủy.
        /// </summary>
        private bool PlayIntro(ILevelIntro intro, int runId)
        {
            if (runId != _runId)
            {
                return false;
            }

            if (!_isAlive(intro) || !intro.ShouldPlay(_context))
            {
                return true;
            }

            bool done = false;
            bool inPlayCall = true;
            bool selfManaged = intro is ISelfManagedInputIntro;
            _current = intro;

            intro.Play(_context, () =>
            {
                if (done || runId != _runId)
                {
                    return;
                }

                done = true;
                _current = null;

                if (!inPlayCall)
                {
                    if (_pendingIndex < _pending.Count)
                    {
                        _setInputLocked?.Invoke(true);
                    }

                    RunNext(runId);
                }
            });

            inPlayCall = false;

            if (runId != _runId)
            {
                return false;
            }

            if (done)
            {
                if (_pendingIndex < _pending.Count)
                {
                    _setInputLocked?.Invoke(true);
                }

                return true;
            }

            if (selfManaged)
            {
                _setInputLocked?.Invoke(false);
            }

            return false;
        }

        private static bool DefaultIsAlive(ILevelIntro intro)
        {
            return intro != null;
        }
    }
}
