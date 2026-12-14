using System;
using NUnit.Framework;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Features.Lives.Tests
{
    public sealed class LivesTests
    {
        private sealed class FakeClock : IClock
        {
            public long Now = 1_000_000;
            public long UtcNowSeconds => Now;
            public DateTime LocalNow => DateTimeOffset.FromUnixTimeSeconds(Now).LocalDateTime;
            public event Action Synced { add { } remove { } }
        }

        [Test]
        public void Consume_FromFull_StartsRefillTimer()
        {
            var model = new LivesModel(5, 1800, 5, 0);
            Assert.That(model.TryConsume(100), Is.True);
            Assert.That(model.Lives, Is.EqualTo(4));
            Assert.That(model.SecondsToNext(100), Is.EqualTo(1800));
            Assert.That(model.SecondsToNext(700), Is.EqualTo(1200));
        }

        [Test]
        public void Refresh_AddsElapsedRefills_AndStopsWhenFull()
        {
            var model = new LivesModel(5, 1800, 1, 100);
            Assert.That(model.Refresh(100 + 1800 * 2 + 5), Is.True);
            Assert.That(model.Lives, Is.EqualTo(3));
            Assert.That(model.SecondsToNext(100 + 1800 * 2 + 5), Is.EqualTo(1795));
            model.Refresh(100 + 1800 * 10);
            Assert.That(model.IsFull, Is.True);
            Assert.That(model.RefillStart, Is.EqualTo(0));
        }

        [Test]
        public void Consume_AtZero_Fails()
        {
            var model = new LivesModel(5, 1800, 0, 100);
            Assert.That(model.TryConsume(200), Is.False);
            Assert.That(model.Lives, Is.EqualTo(0));
        }

        [Test]
        public void ClockGoesBack_RestartsTimerInsteadOfGranting()
        {
            var model = new LivesModel(5, 1800, 2, 5000);
            Assert.That(model.Refresh(1000), Is.False);
            Assert.That(model.Lives, Is.EqualTo(2));
            Assert.That(model.SecondsToNext(1000), Is.EqualTo(1800));
        }

        [Test]
        public void Service_NewPlayerFull_LevelFailedConsumes_AndSaves()
        {
            var save = new JsonFileSaveService(null);
            var clock = new FakeClock();
            var lives = new LivesService(save, clock, 5, 1800);
            Assert.That(lives.Current, Is.EqualTo(5));

            EventBus<LevelFailedEvent>.Raise(default);
            Assert.That(lives.Current, Is.EqualTo(4));
            Assert.That(save.Get<LivesSave>(LivesSave.Key).lives, Is.EqualTo(4));

            clock.Now += 1800;
            Assert.That(lives.Current, Is.EqualTo(5));
            Assert.That(lives.IsFull, Is.True);
        }
    }
}
