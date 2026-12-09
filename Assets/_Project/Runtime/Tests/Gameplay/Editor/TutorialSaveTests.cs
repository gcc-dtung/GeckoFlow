using System.Collections.Generic;
using SnackyGo.Core.Foundation;
using SnackyGo.Game;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử <see cref="TutorialSave"/>, <see cref="TutorialProgress"/> (đánh dấu cơ chế đã xem,
    /// giới hạn 2 trang / màn, Play-test không lưu, hoàn thành tutorial màn 1–2, đặt lại cho Cheat)
    /// và điều kiện bỏ qua Menu lần mở đầu trên <see cref="ScreenFlow"/>.
    /// </summary>
    public class TutorialSaveTests
    {
        private JsonFileSaveService _save;
        private TutorialProgress _progress;

        [SetUp]
        public void SetUp()
        {
            _save = new JsonFileSaveService(null);
            _progress = new TutorialProgress(_save);
        }

        [Test]
        public void CoCheMoi_GioiHanToiDa2TrangVaKhongTrungLap()
        {
            List<string> ids = new List<string> { "frozen_gecko", "frozen_gecko", "rock", "spawner" };

            List<string> unseen = _progress.GetUnseenMechanics(ids, isPlayTest: false);

            CollectionAssert.AreEqual(new[] { "frozen_gecko", "rock" }, unseen);
        }

        [Test]
        public void DanhDauCoCheDaXem_LanSauKhongHienLai()
        {
            List<string> ids = new List<string> { "frozen_gecko", "rock" };

            _progress.MarkMechanicsSeen(ids, isPlayTest: false);

            Assert.IsTrue(_progress.HasSeenMechanic("frozen_gecko"));
            Assert.IsTrue(_progress.HasSeenMechanic("rock"));
            Assert.AreEqual(0, _progress.GetUnseenMechanics(ids, isPlayTest: false).Count);
        }

        [Test]
        public void PlayTest_VanHienCoCheDaXemVaKhongLuuSave()
        {
            _progress.MarkMechanicsSeen(new[] { "frozen_gecko" }, isPlayTest: false);

            // Play-test vẫn trả về cả cơ chế đã xem để thử popup.
            List<string> playTestList = _progress.GetUnseenMechanics(
                new[] { "frozen_gecko", "lock_key" },
                isPlayTest: true);
            CollectionAssert.AreEqual(new[] { "frozen_gecko", "lock_key" }, playTestList);

            // Đánh dấu xem trong Play-test không lưu lock_key vào save.
            _progress.MarkMechanicsSeen(playTestList, isPlayTest: true);
            Assert.IsFalse(_progress.HasSeenMechanic("lock_key"));
        }

        [Test]
        public void HoanThanhTutorialMan1VaMan2_ChiBatTutorialDoneTuMan2()
        {
            LevelData level1 = CreateTutorialLevel("lvl_01");
            LevelData level2 = CreateTutorialLevel("lvl_02");

            Assert.IsTrue(_progress.ShouldPlayLevelTutorial(level1, levelIndex: 0, isPlayTest: false));
            _progress.MarkLevelTutorialCompleted(level1.id, levelIndex: 0, isPlayTest: false);

            Assert.IsFalse(_progress.ShouldPlayLevelTutorial(level1, levelIndex: 0, isPlayTest: false));
            Assert.IsFalse(_progress.IsTutorialDone);

            // Xong tutorial màn 2 (chỉ số 1) -> bật tutorialDone.
            _progress.MarkLevelTutorialCompleted(level2.id, levelIndex: 1, isPlayTest: false);

            Assert.IsTrue(_progress.IsTutorialDone);
            Assert.IsFalse(_progress.ShouldPlayLevelTutorial(level2, levelIndex: 1, isPlayTest: false));
        }

        [Test]
        public void PlayTest_TutorialLuonChayVaKhongLuuCompletedHayTutorialDone()
        {
            LevelData level2 = CreateTutorialLevel("lvl_02");

            _progress.MarkLevelTutorialCompleted(level2.id, levelIndex: 1, isPlayTest: true);

            Assert.IsFalse(_progress.IsTutorialDone);
            Assert.IsFalse(_progress.HasCompletedLevelTutorial(level2.id, levelIndex: 1));
            Assert.IsTrue(_progress.ShouldPlayLevelTutorial(level2, levelIndex: 1, isPlayTest: false));

            // Ngay cả khi đã xong tutorial ở chế độ thường, Play-test vẫn chạy lại.
            _progress.MarkLevelTutorialCompleted(level2.id, levelIndex: 1, isPlayTest: false);
            Assert.IsTrue(_progress.ShouldPlayLevelTutorial(level2, levelIndex: 1, isPlayTest: true));
        }

        [Test]
        public void ResetSeenMechanicsVaResetAll_HoatDongDungChoCheat()
        {
            _progress.MarkMechanicsSeen(new[] { "rock", "spawner" }, isPlayTest: false);
            _progress.MarkLevelTutorialCompleted("lvl_02", levelIndex: 1, isPlayTest: false);

            _progress.ResetSeenMechanics();
            Assert.IsFalse(_progress.HasSeenMechanic("rock"));
            Assert.IsFalse(_progress.HasSeenMechanic("spawner"));
            Assert.IsTrue(_progress.IsTutorialDone);
            Assert.IsTrue(_progress.HasCompletedLevelTutorial("lvl_02", levelIndex: 1));

            _progress.ResetAll();
            Assert.IsFalse(_progress.IsTutorialDone);
            Assert.IsFalse(_progress.HasCompletedLevelTutorial("lvl_02", levelIndex: 1));
            Assert.AreEqual(0, _progress.Data.seenMechanics.Count);
        }

        [Test]
        public void ScreenFlow_ShouldAutoEnterFirstTutorial_ChiTrueKhiChuaXongVaOMan0()
        {
            TutorialSave save = new TutorialSave { tutorialDone = false };

            Assert.IsTrue(ScreenFlow.ShouldAutoEnterFirstTutorial(save, savedLevelIndex: 0));
            Assert.IsFalse(ScreenFlow.ShouldAutoEnterFirstTutorial(save, savedLevelIndex: 1));

            save.tutorialDone = true;
            Assert.IsFalse(ScreenFlow.ShouldAutoEnterFirstTutorial(save, savedLevelIndex: 0));
            Assert.IsFalse(ScreenFlow.ShouldAutoEnterFirstTutorial(null, savedLevelIndex: 0));
        }

        private static LevelData CreateTutorialLevel(string id)
        {
            return new LevelData
            {
                id = id,
                tutorial = new List<TutorialStepData>
                {
                    new TutorialStepData { kind = TutorialStepKinds.Info, message = "Xin chào" }
                }
            };
        }
    }
}
