using System.Collections.Generic;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử tiến trình màn (<see cref="ProgressSave"/>) trên <see cref="GameplayController"/>:
    /// không tự nạp màn 0 khi có save, thắng màn thường / khó, thắng màn cuối quay về 0, Play-test không ghi tiến trình,
    /// <see cref="GameplayController.NextLevel"/> dùng màn đã lưu và <c>Pause</c> / <c>Resume</c>.
    /// </summary>
    public class ProgressSaveTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();
        private readonly List<LevelCompletedEvent> _completedEvents = new List<LevelCompletedEvent>();

        private GameplayController _controller;
        private LevelDatabase _database;
        private JsonFileSaveService _save;

        [SetUp]
        public void SetUp()
        {
            PlayTestLevel.Set(null);
            _completedEvents.Clear();
            EventBus<LevelCompletedEvent>.Subscribe(OnLevelCompleted);

            _save = new JsonFileSaveService(null);
            _database = CreateTestDatabase();

            GameObject go = new GameObject("TestGameplayController");
            _createdObjects.Add(go);
            _controller = go.AddComponent<GameplayController>();
        }

        [TearDown]
        public void TearDown()
        {
            EventBus<LevelCompletedEvent>.Unsubscribe(OnLevelCompleted);
            PlayTestLevel.Set(null);

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
            _controller = null;
            _database = null;
            _save = null;
        }

        [Test]
        public void InitCoSave_KhongTuNapManVaGiuSavedLevelIndex()
        {
            _controller.Init(_database, null, _save);

            Assert.AreEqual(0, _controller.SavedLevelIndex);
            Assert.AreEqual(-1, _controller.HighestCompletedLevel);
            Assert.AreEqual(GameState.Paused, _controller.State);
            Assert.IsFalse(_controller.IsPlaying);
        }

        [Test]
        public void ThangManThuong_CapNhatProgressSaveVaPhatLevelCompletedEvent()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadSavedLevel();

            _controller.CheatWin();

            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            Assert.AreEqual(1, progress.currentLevel);
            Assert.AreEqual(0, progress.highestCompleted);
            Assert.AreEqual(1, _controller.SavedLevelIndex);

            Assert.AreEqual(1, _completedEvents.Count);
            Assert.AreEqual(0, _completedEvents[0].LevelIndex);
            Assert.IsFalse(_completedEvents[0].Hard);
        }

        [Test]
        public void ThangManCuoi_QuayVe0VaGiuHighestCompleted()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadLevel(1); // màn cuối (chỉ số 1 trong database 2 màn, hard = true)

            _controller.CheatWin();

            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            Assert.AreEqual(0, progress.currentLevel);
            Assert.AreEqual(1, progress.highestCompleted);
            Assert.AreEqual(0, _controller.SavedLevelIndex);

            Assert.AreEqual(1, _completedEvents.Count);
            Assert.AreEqual(1, _completedEvents[0].LevelIndex);
            Assert.IsTrue(_completedEvents[0].Hard);
        }

        [Test]
        public void NextLevel_DungCurrentLevelDaLuu()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadSavedLevel();
            _controller.CheatWin(); // currentLevel đã chuyển thành 1

            _controller.NextLevel();
            Assert.AreEqual(1, _controller.CurrentLevelIndex);

            _controller.CheatWin(); // thắng màn cuối -> currentLevel quay về 0
            _controller.NextLevel();
            Assert.AreEqual(0, _controller.CurrentLevelIndex);
        }

        [Test]
        public void PlayTest_ThangKhongGhiTienTrinhVaKhongPhatLevelCompletedEvent()
        {
            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            progress.currentLevel = 1;
            progress.highestCompleted = 0;

            _controller.Init(_database, null, _save);
            LevelData playTestData = CreateLevelData("playtest_lvl", hard: true);
            _controller.LoadLevelData(playTestData);

            Assert.IsTrue(_controller.IsPlayTest);
            _controller.CheatWin();

            Assert.AreEqual(1, progress.currentLevel);
            Assert.AreEqual(0, progress.highestCompleted);
            Assert.AreEqual(0, _completedEvents.Count);
        }

        [Test]
        public void SavedLevelIndex_KepTrongPhamViHopLe()
        {
            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            progress.currentLevel = 99;
            _controller.Init(_database, null, _save);
            Assert.AreEqual(1, _controller.SavedLevelIndex);

            progress.currentLevel = -5;
            Assert.AreEqual(0, _controller.SavedLevelIndex);
        }

        [Test]
        public void PauseVaResume_DoiTrangThaiVaIsPlaying()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadSavedLevel();
            Assert.IsTrue(_controller.IsPlaying);

            _controller.Pause();
            Assert.AreEqual(GameState.Paused, _controller.State);
            Assert.IsFalse(_controller.IsPlaying);

            _controller.Resume();
            Assert.AreEqual(GameState.Playing, _controller.State);
            Assert.IsTrue(_controller.IsPlaying);
        }

        [Test]
        public void ProgressSave_GiuSaoCaoNhatVaTinhTotalStars()
        {
            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            Assert.AreEqual(0, progress.TotalStars);
            Assert.AreEqual(0, progress.GetStars(0));

            Assert.IsTrue(progress.RecordStars(0, 3));
            Assert.AreEqual(3, progress.GetStars(0));
            Assert.AreEqual(3, progress.TotalStars);

            // Chơi lại đạt ít sao hơn -> giữ nguyên kỷ lục 3 sao.
            Assert.IsFalse(progress.RecordStars(0, 2));
            Assert.IsFalse(progress.RecordStars(0, 3));
            Assert.AreEqual(3, progress.GetStars(0));
            Assert.AreEqual(3, progress.TotalStars);

            // Ghi màn cách quãng (bỏ qua màn 1) -> màn 1 mặc định 0, TotalStars = 3 + 2.
            Assert.IsTrue(progress.RecordStars(2, 2));
            Assert.AreEqual(0, progress.GetStars(1));
            Assert.AreEqual(2, progress.GetStars(2));
            Assert.AreEqual(5, progress.TotalStars);

            // Phá kỷ lục màn 2 từ 2 -> 3 sao.
            Assert.IsTrue(progress.RecordStars(2, 3));
            Assert.AreEqual(3, progress.GetStars(2));
            Assert.AreEqual(6, progress.TotalStars);

            // Kẹp giá trị ngoài phạm vi (4 -> 3, âm -> 0).
            Assert.IsTrue(progress.RecordStars(1, 5));
            Assert.AreEqual(3, progress.GetStars(1));
            Assert.AreEqual(9, progress.TotalStars);

            progress.ClearStars();
            Assert.AreEqual(0, progress.TotalStars);
            Assert.AreEqual(0, progress.GetStars(0));
        }

        [Test]
        public void ThangMan_TinhSaoTheoKhay_GhiKylucCaoNhatVaPhatTrongEvent()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadLevel(0);

            // Khay chỉ chạm tối đa 3 ô -> thắng được 3 sao.
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 1, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 2, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 3, out _));
            Assert.AreEqual(3, _controller.MaxTrayOccupied);

            _controller.CheatWin();

            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            Assert.AreEqual(3, _controller.LastWinStars);
            Assert.AreEqual(3, _completedEvents[0].Stars);
            Assert.AreEqual(3, progress.GetStars(0));
            Assert.AreEqual(3, progress.TotalStars);

            // Chơi lại màn 0: reset bộ đếm khay, lần này chạm đủ 4 ô -> chỉ đạt 2 sao, kỷ lục màn 0 vẫn giữ 3.
            _controller.LoadLevel(0);
            Assert.AreEqual(0, _controller.MaxTrayOccupied);
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 1, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 2, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 3, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 4, out _));
            Assert.AreEqual(4, _controller.MaxTrayOccupied);

            _controller.CheatWin();

            Assert.AreEqual(2, _controller.LastWinStars);
            Assert.AreEqual(2, _completedEvents[1].Stars);
            Assert.AreEqual(3, progress.GetStars(0));
            Assert.AreEqual(3, progress.TotalStars);

            // Thắng màn 1 khi chạm đủ 4 ô + dùng booster -> 1 sao, TotalStars = 3 + 1 = 4.
            _controller.LoadLevel(1);
            _controller.MarkBoosterUsed();
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 1, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 2, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 3, out _));
            Assert.IsTrue(_controller.Tray.TryPush(0, 1, 4, out _));
            _controller.CheatWin();

            Assert.AreEqual(1, _controller.LastWinStars);
            Assert.AreEqual(1, _completedEvents[2].Stars);
            Assert.AreEqual(1, progress.GetStars(1));
            Assert.AreEqual(4, progress.TotalStars);
        }

        [Test]
        public void PlayTest_ThangKhongGhiSaoVaoProgressSave()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadLevelData(CreateLevelData("playtest_star", hard: false));

            _controller.CheatWin();

            ProgressSave progress = _save.Get<ProgressSave>(ProgressSave.Key);
            Assert.AreEqual(3, _controller.LastWinStars);
            Assert.AreEqual(0, progress.TotalStars);
            Assert.AreEqual(0, progress.GetStars(0));
        }

        [Test]
        public void UnlockAllLevelsVaClearStars_CapNhatDungProgressSave()
        {
            _controller.Init(_database, null, _save);
            _controller.LoadLevel(0);
            _controller.CheatWin();
            Assert.AreEqual(3, _controller.TotalStars);

            _controller.UnlockAllLevels();
            Assert.AreEqual(_database.LevelCount - 1, _controller.HighestCompletedLevel);

            _controller.ClearStars();
            Assert.AreEqual(0, _controller.TotalStars);
            Assert.AreEqual(0, _controller.GetLevelStars(0));
        }

        [TestCase(-1, -1, false)]
        [TestCase(0, -1, true)]
        [TestCase(1, -1, false)]
        [TestCase(0, 0, true)]
        [TestCase(1, 0, true)]
        [TestCase(2, 0, false)]
        [TestCase(5, 4, true)]
        [TestCase(6, 4, false)]
        [TestCase(0, -5, true)]
        [TestCase(1, int.MaxValue, true)]
        public void LevelSelectRules_IsUnlocked_KiemTraManKhoaVaMo(int index, int highestCompleted, bool expected)
        {
            Assert.AreEqual(expected, LevelSelectRules.IsUnlocked(index, highestCompleted));
        }

        [Test]
        public void LevelSelectRules_ComputeNewMechanicFlags_NhanDienLanDauVaIntroMechanics()
        {
            LevelData lvl1 = CreateLevelData("l1", hard: false); // Cơ bản, không có mechanic mới.
            LevelData lvl2 = CreateLevelData("l2", hard: false);
            lvl2.board.geckos[0].frozen = 3; // Lần đầu xuất hiện băng (không cần khai báo introMechanics).

            LevelData lvl3 = CreateLevelData("l3", hard: false);
            lvl3.board.geckos[0].frozen = 2; // Lặp lại băng -> không còn là NEW.

            LevelData lvl4 = CreateLevelData("l4", hard: false);
            lvl4.introMechanics.Add(MechanicKeys.Rock); // Khai báo tường minh introMechanics -> NEW.

            LevelData lvl5 = CreateLevelData("l5", hard: false);
            lvl5.board.geckos[0].hidden = 2; // Lần đầu xuất hiện giấu màu -> NEW.

            LevelData lvl6 = CreateLevelData("l6", hard: false);
            lvl6.board.holes[0].frozen = 2; // Lỗ đóng băng tách biệt với tắc kè đóng băng -> NEW.

            bool[] flags = LevelSelectRules.ComputeNewMechanicFlags(new[] { lvl1, lvl2, lvl3, lvl4, lvl5, lvl6 });
            Assert.AreEqual(new[] { false, true, false, true, true, true }, flags);
        }

        private void OnLevelCompleted(LevelCompletedEvent evt)
        {
            _completedEvents.Add(evt);
        }

        private LevelDatabase CreateTestDatabase()
        {
            PictureData picture = new PictureData
            {
                id = "test_pic",
                name = "Test",
                // Kích thước hợp lệ theo LevelValidator (21x14); chỉ 4 pixel màu "a" ở hàng đáy, khớp value 4 của tắc kè.
                width = 21,
                height = 14,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "a", color = "#FF0000" }
                },
                rows = CreatePictureRows()
            };

            TextAsset picAsset = new TextAsset(picture.ToJson()) { name = "test_pic" };
            TextAsset level0Asset = new TextAsset(CreateLevelData("lvl_0", hard: false).ToJson()) { name = "lvl_0" };
            TextAsset level1Asset = new TextAsset(CreateLevelData("lvl_1", hard: true).ToJson()) { name = "lvl_1" };
            _createdObjects.Add(picAsset);
            _createdObjects.Add(level0Asset);
            _createdObjects.Add(level1Asset);

            LevelDatabase db = ScriptableObject.CreateInstance<LevelDatabase>();
            _createdObjects.Add(db);

            SerializedObject so = new SerializedObject(db);
            SerializedProperty levelsProp = so.FindProperty("levels");
            levelsProp.arraySize = 2;
            levelsProp.GetArrayElementAtIndex(0).objectReferenceValue = level0Asset;
            levelsProp.GetArrayElementAtIndex(1).objectReferenceValue = level1Asset;

            SerializedProperty picsProp = so.FindProperty("pictures");
            picsProp.arraySize = 1;
            picsProp.GetArrayElementAtIndex(0).objectReferenceValue = picAsset;

            so.ApplyModifiedPropertiesWithoutUndo();
            return db;
        }

        private static List<string> CreatePictureRows()
        {
            List<string> rows = new List<string>();
            for (int r = 0; r < 13; r++)
            {
                rows.Add(new string('.', 21));
            }

            rows.Add("aaaa" + new string('.', 17));
            return rows;
        }

        private static LevelData CreateLevelData(string id, bool hard)
        {
            return new LevelData
            {
                id = id,
                pictureId = "test_pic",
                hard = hard,
                traySlots = 4,
                board = new BoardData
                {
                    rows = 3,
                    cols = 3,
                    holes = new List<HoleData>
                    {
                        new HoleData
                        {
                            r = 0,
                            c = 0,
                            colors = new List<string> { "a" },
                            kind = "normal"
                        }
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 1, c = 0 },
                                new CellData { r = 2, c = 0 }
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "a", value = 4, len = 2 }
                            }
                        }
                    }
                }
            };
        }
    }
}
