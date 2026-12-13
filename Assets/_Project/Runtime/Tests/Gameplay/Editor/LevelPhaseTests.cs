using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: màn nhiều phase kiểu HoleOut (T-114): <see cref="LevelData.phases"/>, bất biến màu theo tổng mọi phase,
    /// kiểm cỡ bảng của phase sau và <see cref="LevelPlaytester.Verify"/> đi hết mọi phase.
    /// </summary>
    public class LevelPhaseTests
    {
        private const int TotalPixels = 15 * 15;

        [Test]
        public void PhaseCount_GetPhaseBoard_ForPhase_DungVoiMan1VaMan2Phase()
        {
            LevelData single = new LevelData { board = new BoardData { rows = 3, cols = 3 } };
            Assert.AreEqual(1, single.PhaseCount);
            Assert.AreSame(single.board, single.GetPhaseBoard(0));

            LevelData level = CreateTwoPhaseLevel();
            Assert.AreEqual(2, level.PhaseCount);
            Assert.AreSame(level.board, level.GetPhaseBoard(0));
            Assert.AreSame(level.phases[0], level.GetPhaseBoard(1));

            LevelData second = level.ForPhase(1);
            Assert.AreSame(level.phases[0], second.board);
            Assert.AreEqual(1, second.PhaseCount);
            Assert.AreEqual(level.id, second.id);
            Assert.AreEqual(2, level.PhaseCount, "ForPhase không được đổi màn gốc.");
        }

        [Test]
        public void CheckColorInvariant_CongMoiPhase_ThieuPhase2ThiLoiDuThiQua()
        {
            PictureData picture = CreateSolidPicture();
            LevelData level = CreateTwoPhaseLevel();

            List<string> errors = new List<string>();
            Assert.IsTrue(LevelValidator.CheckColorInvariant(level, picture, errors), string.Join("\n", errors));

            level.phases.Clear();
            errors.Clear();
            Assert.IsFalse(LevelValidator.CheckColorInvariant(level, picture, errors));
            Assert.IsNotEmpty(errors);
        }

        [Test]
        public void CheckStructure_Phase2KhacCoBang_BaoLoi()
        {
            PictureData picture = CreateSolidPicture();
            LevelData level = CreateTwoPhaseLevel();

            List<string> errors = new List<string>();
            Assert.IsTrue(LevelValidator.CheckStructure(level, picture, errors), string.Join("\n", errors));

            level.phases[0].rows = 4;
            errors.Clear();
            Assert.IsFalse(LevelValidator.CheckStructure(level, picture, errors));
            Assert.IsTrue(errors.Exists(e => e.Contains("Phase 2 khác cỡ bảng phase 1")), string.Join("\n", errors));
        }

        [Test]
        public void Verify_Man2Phase_ThangKhiDiHetMoiPhase()
        {
            PictureData picture = CreateSolidPicture();
            LevelData level = CreateTwoPhaseLevel();

            VerifyResult result = LevelPlaytester.Verify(level, picture, new List<int> { 0, 0 });
            Assert.IsTrue(result.Won, result.FailureReason);

            VerifyResult onlyFirst = LevelPlaytester.Verify(level, picture, new List<int> { 0 });
            Assert.IsFalse(onlyFirst.Won, "Chỉ giải phase 1 thì tranh còn pixel, không được thắng.");
        }

        private static PictureData CreateSolidPicture()
        {
            List<string> rows = new List<string>();
            for (int r = 0; r < 15; r++)
            {
                rows.Add(new string('R', 15));
            }

            return new PictureData
            {
                id = "phase_15x15",
                name = "Tranh phase",
                theme = "Test",
                source = string.Empty,
                width = 15,
                height = 15,
                palette = new List<PaletteEntry> { new PaletteEntry { key = "R", color = "#f23a46" } },
                rows = rows,
            };
        }

        /// <summary>Mỗi phase: bảng 3x3, 1 tắc kè 2 ô cạnh 1 lỗ màu R; hai phase chia đôi số pixel của tranh.</summary>
        private static BoardData CreatePhaseBoard(int value)
        {
            return new BoardData
            {
                rows = 3,
                cols = 3,
                holes = new List<HoleData>
                {
                    new HoleData { r = 0, c = 0, colors = new List<string> { "R" }, kind = "normal" },
                },
                geckos = new List<GeckoData>
                {
                    new GeckoData
                    {
                        cells = new List<CellData> { new CellData { r = 0, c = 1 }, new CellData { r = 0, c = 2 } },
                        segs = new List<SegmentData> { new SegmentData { color = "R", value = value, len = 2 } },
                    },
                },
            };
        }

        private static LevelData CreateTwoPhaseLevel()
        {
            int first = TotalPixels / 2 + 1;
            return new LevelData
            {
                id = "lvl_two_phase",
                pictureId = "phase_15x15",
                traySlots = 4,
                board = CreatePhaseBoard(first),
                phases = new List<BoardData> { CreatePhaseBoard(TotalPixels - first) },
            };
        }
    }
}
