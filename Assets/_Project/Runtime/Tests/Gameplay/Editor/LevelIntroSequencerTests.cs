using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử phần thuần <see cref="LevelIntroRunner"/>:
    /// chạy theo thứ tự <see cref="ILevelIntro.Order"/>, khóa input ngay và mở khóa khi xong / hủy,
    /// xử lý <see cref="ILevelIntro.StartDelay"/> và <see cref="ISelfManagedInputIntro"/>.
    /// </summary>
    public class LevelIntroSequencerTests
    {
        private sealed class FakeIntro : ILevelIntro
        {
            public int Order { get; }
            public float StartDelay { get; }
            public bool ShouldPlayResult { get; set; } = true;
            public int PlayCount { get; private set; }
            public int CancelCount { get; private set; }
            public Action PendingDone { get; private set; }
            private readonly List<string> _log;
            private readonly string _name;

            public FakeIntro(string name, int order, List<string> log, float startDelay = 0f)
            {
                _name = name;
                Order = order;
                _log = log;
                StartDelay = startDelay;
            }

            public bool ShouldPlay(LevelIntroContext context) => ShouldPlayResult;

            public void Play(LevelIntroContext context, Action onDone)
            {
                PlayCount++;
                _log.Add($"play:{_name}");
                PendingDone = onDone;
            }

            public void Complete()
            {
                Action cb = PendingDone;
                PendingDone = null;
                cb?.Invoke();
            }

            public void Cancel()
            {
                CancelCount++;
                PendingDone = null;
                _log.Add($"cancel:{_name}");
            }
        }

        private sealed class FakeSelfManagedIntro : ILevelIntro, ISelfManagedInputIntro
        {
            public int Order { get; }
            public float StartDelay { get; }
            public Action PendingDone { get; private set; }
            public int CancelCount { get; private set; }
            private readonly List<string> _log;
            private readonly string _name;

            public FakeSelfManagedIntro(string name, int order, List<string> log, float startDelay = 0f)
            {
                _name = name;
                Order = order;
                _log = log;
                StartDelay = startDelay;
            }

            public bool ShouldPlay(LevelIntroContext context) => true;

            public void Play(LevelIntroContext context, Action onDone)
            {
                _log.Add($"play:{_name}");
                PendingDone = onDone;
            }

            public void Complete()
            {
                Action cb = PendingDone;
                PendingDone = null;
                cb?.Invoke();
            }

            public void Cancel()
            {
                CancelCount++;
                PendingDone = null;
                _log.Add($"cancel:{_name}");
            }
        }

        [Test]
        public void ChayTheoThuTuOrder_VaMoKhoaInputKhiXongHet()
        {
            List<string> log = new List<string>();
            bool inputLocked = false;
            FakeIntro tutorial = new FakeIntro("tutorial", 20, log);
            FakeIntro mechanic = new FakeIntro("mechanic", 10, log);

            // Cố tình truyền ngược thứ tự để kiểm tra tự sắp xếp theo Order.
            LevelIntroRunner runner = new LevelIntroRunner(
                new ILevelIntro[] { tutorial, mechanic },
                locked => inputLocked = locked);

            bool started = runner.Begin(new LevelIntroContext(null, null, 0, false));

            Assert.IsTrue(started);
            Assert.IsTrue(runner.IsRunning);
            Assert.IsTrue(inputLocked);
            Assert.AreSame(mechanic, runner.Current);
            Assert.AreEqual(1, mechanic.PlayCount);
            Assert.AreEqual(0, tutorial.PlayCount);

            mechanic.Complete();

            Assert.IsTrue(runner.IsRunning);
            Assert.IsTrue(inputLocked);
            Assert.AreSame(tutorial, runner.Current);
            Assert.AreEqual(1, tutorial.PlayCount);

            tutorial.Complete();

            Assert.IsFalse(runner.IsRunning);
            Assert.IsNull(runner.Current);
            Assert.IsFalse(inputLocked);
            CollectionAssert.AreEqual(new[] { "play:mechanic", "play:tutorial" }, log);
        }

        [Test]
        public void KhongCoIntroNaoCanChay_KhongKhoaInput()
        {
            List<string> log = new List<string>();
            bool inputLocked = false;
            FakeIntro mechanic = new FakeIntro("mechanic", 10, log) { ShouldPlayResult = false };

            LevelIntroRunner runner = new LevelIntroRunner(
                new ILevelIntro[] { mechanic },
                locked => inputLocked = locked);

            bool started = runner.Begin(new LevelIntroContext(null, null, 0, false));

            Assert.IsFalse(started);
            Assert.IsFalse(runner.IsRunning);
            Assert.IsFalse(inputLocked);
            Assert.AreEqual(0, mechanic.PlayCount);
        }

        [Test]
        public void CancelGiuaChung_HuyIntroHienTaiKhongChayTiepVaMoKhoa()
        {
            List<string> log = new List<string>();
            bool inputLocked = false;
            FakeIntro mechanic = new FakeIntro("mechanic", 10, log);
            FakeIntro tutorial = new FakeIntro("tutorial", 20, log);

            LevelIntroRunner runner = new LevelIntroRunner(
                new ILevelIntro[] { mechanic, tutorial },
                locked => inputLocked = locked);

            runner.Begin(new LevelIntroContext(null, null, 0, false));
            Assert.IsTrue(inputLocked);

            runner.Cancel();

            Assert.IsFalse(runner.IsRunning);
            Assert.IsNull(runner.Current);
            Assert.IsFalse(inputLocked);
            Assert.AreEqual(1, mechanic.CancelCount);
            Assert.AreEqual(0, tutorial.PlayCount);
            CollectionAssert.AreEqual(new[] { "play:mechanic", "cancel:mechanic" }, log);
        }

        [Test]
        public void StartDelay_GiuKhoaTrongLucChoVaCancelHuyDuocDelay()
        {
            List<string> log = new List<string>();
            bool inputLocked = false;
            Action pendingDelay = null;
            int cancelDelayCount = 0;
            FakeIntro mechanic = new FakeIntro("mechanic", 10, log, startDelay: 0.25f);

            LevelIntroRunner runner = new LevelIntroRunner(
                new ILevelIntro[] { mechanic },
                locked => inputLocked = locked,
                scheduleDelay: (_, cb) => pendingDelay = cb,
                cancelDelay: () =>
                {
                    cancelDelayCount++;
                    pendingDelay = null;
                });

            runner.Begin(new LevelIntroContext(null, null, 0, false));

            Assert.IsTrue(runner.IsRunning);
            Assert.IsTrue(inputLocked);
            Assert.AreEqual(0, mechanic.PlayCount);
            Assert.IsNotNull(pendingDelay);

            // Hủy trong lúc đang chờ StartDelay -> không chạy Play và mở khóa input.
            runner.Cancel();
            Assert.IsFalse(runner.IsRunning);
            Assert.IsFalse(inputLocked);
            Assert.AreEqual(0, mechanic.PlayCount);
            Assert.Greater(cancelDelayCount, 0);

            // Chạy lại và cho hết delay -> chạy Play rồi xong mở khóa.
            runner.Begin(new LevelIntroContext(null, null, 0, false));
            Assert.IsNotNull(pendingDelay);
            pendingDelay();
            Assert.AreEqual(1, mechanic.PlayCount);

            mechanic.Complete();
            Assert.IsFalse(runner.IsRunning);
            Assert.IsFalse(inputLocked);
        }

        [Test]
        public void SelfManagedInputIntro_NhaKhoaRunnerTrongLucChayVaKhoaLaiChoIntroSau()
        {
            List<string> log = new List<string>();
            bool runnerLocked = false;
            FakeSelfManagedIntro tutorial = new FakeSelfManagedIntro("tutorial", 20, log);
            FakeIntro after = new FakeIntro("after", 30, log);

            LevelIntroRunner runner = new LevelIntroRunner(
                new ILevelIntro[] { tutorial, after },
                locked => runnerLocked = locked);

            runner.Begin(new LevelIntroContext(null, null, 0, false));

            // Trong lúc LevelTutorial (ISelfManagedInputIntro) chạy, runner nhả khóa của riêng mình để tutorial tự khóa/mở từng bước.
            Assert.AreSame(tutorial, runner.Current);
            Assert.IsFalse(runnerLocked);

            // Khi tutorial xong và chuyển sang intro thường kế tiếp, runner khóa lại ngay.
            tutorial.Complete();
            Assert.AreSame(after, runner.Current);
            Assert.IsTrue(runnerLocked);

            after.Complete();
            Assert.IsFalse(runner.IsRunning);
            Assert.IsFalse(runnerLocked);
        }
    }
}
