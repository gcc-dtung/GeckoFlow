using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử model lõi của bảng tắc kè (<see cref="BoardModel"/>, <see cref="Gecko"/>,
    /// <see cref="Hole"/>, <see cref="StepResult"/> và <see cref="IBoardMechanic"/>).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class BoardModelTests
    {
        /// <summary>Cơ chế giả dùng để kiểm thử các điểm hook và nhân bản của <see cref="BoardModel"/>.</summary>
        private sealed class FakeMechanic : BoardMechanicBase
        {
            public bool HasBlockedCell;
            public Cell BlockedCell;
            public int FrozenGeckoId = -1;
            public int CannotExitGeckoId = -1;
            public int ClosedHoleId = -1;
            public bool HasForbiddenEnterCell;
            public Cell ForbiddenEnterCell;
            public StepBlock EnterBlockReason = StepBlock.Mechanic;

            public int StepCount;
            public int ExitCount;
            public int TurnCount;
            public readonly List<string> CallLog = new List<string>();

            public override bool IsCellBlocked(BoardModel board, Cell cell)
            {
                return HasBlockedCell && cell == BlockedCell;
            }

            public override bool CanMove(BoardModel board, Gecko gecko)
            {
                return gecko.Id != FrozenGeckoId;
            }

            public override bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end)
            {
                return gecko.Id != CannotExitGeckoId;
            }

            public override bool IsHoleOpen(BoardModel board, Hole hole)
            {
                return hole.Id != ClosedHoleId;
            }

            public override StepBlock CheckEnterCell(BoardModel board, Gecko gecko, GeckoEnd end, Cell cell, int dir)
            {
                if (HasForbiddenEnterCell && cell == ForbiddenEnterCell)
                {
                    return EnterBlockReason;
                }

                return StepBlock.None;
            }

            public override void OnStep(BoardModel board, Gecko gecko, GeckoEnd end)
            {
                StepCount++;
                CallLog.Add("OnStep");
            }

            public override void OnGeckoExited(BoardModel board, Gecko gecko, ExitInfo info)
            {
                ExitCount++;
                CallLog.Add("OnGeckoExited");
            }

            public override void OnTurn(BoardModel board)
            {
                TurnCount++;
                CallLog.Add("OnTurn");
            }

            public override IBoardMechanic Clone()
            {
                FakeMechanic copy = new FakeMechanic
                {
                    HasBlockedCell = HasBlockedCell,
                    BlockedCell = BlockedCell,
                    FrozenGeckoId = FrozenGeckoId,
                    CannotExitGeckoId = CannotExitGeckoId,
                    ClosedHoleId = ClosedHoleId,
                    HasForbiddenEnterCell = HasForbiddenEnterCell,
                    ForbiddenEnterCell = ForbiddenEnterCell,
                    EnterBlockReason = EnterBlockReason,
                    StepCount = StepCount,
                    ExitCount = ExitCount,
                    TurnCount = TurnCount,
                };
                copy.CallLog.AddRange(CallLog);
                return copy;
            }
        }

        [Test]
        public void TryStep_BiChanBoiTuongTacKeKhacThanMinhNgoaiBienVaKhongKe_KhongDoiTrangThai()
        {
            BoardModel board = new BoardModel(4, 4);
            board.SetWall(new Cell(0, 1), true);

            Gecko g1 = board.AddGecko(0, 10, new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0) });
            Gecko g2 = board.AddGecko(1, 5, new[] { new Cell(1, 1), new Cell(1, 2) });

            int movedCount = 0;
            board.GeckoMoved += (g, end) =>
            {
                movedCount++;
            };

            // Tường ở (0,1) chặn đầu g1.
            StepResult wallRes = board.TryStep(g1, GeckoEnd.Head, new Cell(0, 1));
            Assert.IsFalse(wallRes.Ok);
            Assert.AreEqual(StepBlock.Wall, wallRes.Block);
            Assert.AreEqual(1, wallRes.Dir);

            // Chính thân mình ở (1,0).
            StepResult selfRes = board.TryStep(g1, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsFalse(selfRes.Ok);
            Assert.AreEqual(StepBlock.Self, selfRes.Block);
            Assert.AreEqual(2, selfRes.Dir);

            // Ngoài biên phía trên (-1,0) và bên trái (0,-1).
            StepResult oobRes = board.TryStep(g1, GeckoEnd.Head, new Cell(-1, 0));
            Assert.IsFalse(oobRes.Ok);
            Assert.AreEqual(StepBlock.OutOfBounds, oobRes.Block);
            Assert.AreEqual(-1, oobRes.Dir);

            // Không kề 4 hướng (ô chéo (1,1) từ đầu (0,0), hoặc ô xa (3,3)).
            StepResult nonAdjRes = board.TryStep(g1, GeckoEnd.Head, new Cell(1, 1));
            Assert.IsFalse(nonAdjRes.Ok);
            Assert.AreEqual(StepBlock.NotAdjacent, nonAdjRes.Block);
            Assert.AreEqual(-1, nonAdjRes.Dir);

            // Tắc kè khác chiếm giữ: g2 bước sang trái từ (1,1) vào (1,0) của g1.
            StepResult occRes = board.TryStep(g2, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsFalse(occRes.Ok);
            Assert.AreEqual(StepBlock.Occupied, occRes.Block);
            Assert.AreEqual(3, occRes.Dir);

            // Không có thay đổi trạng thái nào xảy ra.
            Assert.AreEqual(0, movedCount);
            Assert.AreEqual(new Cell(0, 0), g1.Cells[0]);
            Assert.AreEqual(new Cell(1, 0), g1.Cells[1]);
            Assert.AreEqual(new Cell(2, 0), g1.Cells[2]);
            Assert.AreEqual(g1.Id, board.GeckoIdAt(new Cell(0, 0)));
            Assert.AreEqual(g2.Id, board.GeckoIdAt(new Cell(1, 1)));
        }

        [Test]
        public void TryStep_KeoDauVaKeoDuoi_DichChuyenThanVaCapNhatLuoiChiemChoDung()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g = board.AddGecko(0, 12, new[] { new Cell(1, 1), new Cell(1, 2), new Cell(2, 2) });

            List<(int Id, GeckoEnd End)> moves = new List<(int, GeckoEnd)>();
            board.GeckoMoved += (gecko, end) =>
            {
                moves.Add((gecko.Id, end));
            };

            // Kéo đầu lên (0,1): thân thành [(0,1), (1,1), (1,2)], ô cũ (2,2) được giải phóng.
            StepResult headStep = board.TryStep(g, GeckoEnd.Head, new Cell(0, 1));
            Assert.IsTrue(headStep.Ok);
            Assert.IsFalse(headStep.EntersHole);
            Assert.AreEqual(-1, headStep.HoleId);
            Assert.AreEqual(0, headStep.Dir);

            Assert.AreEqual(new Cell(0, 1), g.Cells[0]);
            Assert.AreEqual(new Cell(1, 1), g.Cells[1]);
            Assert.AreEqual(new Cell(1, 2), g.Cells[2]);
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(0, 1)));
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(2, 2)));

            // Kéo đuôi sang phải tới (1,3): thân thành [(1,1), (1,2), (1,3)], ô đầu cũ (0,1) được giải phóng.
            StepResult tailStep = board.TryStep(g, GeckoEnd.Tail, new Cell(1, 3));
            Assert.IsTrue(tailStep.Ok);
            Assert.IsFalse(tailStep.EntersHole);
            Assert.AreEqual(1, tailStep.Dir);

            Assert.AreEqual(new Cell(1, 1), g.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), g.Cells[1]);
            Assert.AreEqual(new Cell(1, 3), g.Cells[2]);
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(0, 1)));
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 3)));

            Assert.AreEqual(2, moves.Count);
            Assert.AreEqual((g.Id, GeckoEnd.Head), moves[0]);
            Assert.AreEqual((g.Id, GeckoEnd.Tail), moves[1]);
        }

        [Test]
        public void TryStep_VaoLoDungMau_TacKeRoiBangLoBienMatTangLuotVaGiaiPhongO()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g1 = board.AddGecko(2, 15, new[] { new Cell(1, 1), new Cell(1, 2), new Cell(1, 3) });
            Gecko g2 = board.AddGecko(3, 8, new[] { new Cell(2, 1), new Cell(2, 2) });
            Hole hole = board.AddHole(new Cell(1, 0), 2);

            List<ExitInfo> exits = new List<ExitInfo>();
            List<int> turns = new List<int>();
            board.GeckoExited += info =>
            {
                exits.Add(info);
            };
            board.TurnAdvanced += t =>
            {
                turns.Add(t);
            };

            StepResult res = board.TryStep(g1, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(res.Ok);
            Assert.IsTrue(res.EntersHole);
            Assert.AreEqual(hole.Id, res.HoleId);
            Assert.AreEqual(3, res.Dir);

            Assert.IsTrue(g1.IsGone);
            Assert.IsTrue(hole.IsGone);
            Assert.AreEqual(-1, hole.CurrentColor);
            Assert.AreEqual(-1, board.HoleIdAt(new Cell(1, 0)));
            Assert.AreEqual(1, board.Turns);

            // Kiểm tra ExitInfo chính xác.
            Assert.AreEqual(1, exits.Count);
            ExitInfo info = exits[0];
            Assert.AreEqual(g1.Id, info.GeckoId);
            Assert.AreEqual(2, info.Color);
            Assert.AreEqual(15, info.Value);
            Assert.AreEqual(GeckoEnd.Head, info.End);
            Assert.AreEqual(hole.Id, info.HoleId);
            Assert.AreEqual(new Cell(1, 0), info.HoleCell);
            Assert.AreEqual(3, info.Cells.Length);
            Assert.AreEqual(new Cell(1, 1), info.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), info.Cells[1]);
            Assert.AreEqual(new Cell(1, 3), info.Cells[2]);

            Assert.AreEqual(1, turns.Count);
            Assert.AreEqual(1, turns[0]);

            // Các ô thân cũ của g1 và ô lỗ đã biến mất đều trống, g2 có thể bước vào.
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 3)));

            StepResult enterFreedCell = board.TryStep(g2, GeckoEnd.Head, new Cell(1, 1));
            Assert.IsTrue(enterFreedCell.Ok);
            StepResult enterGoneHole = board.TryStep(g2, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(enterGoneHole.Ok);
            Assert.IsFalse(enterGoneHole.EntersHole);
        }

        [Test]
        public void TryStep_VaoLoSaiMau_TraVeHoleWrongColorVaKhongDoiTrangThai()
        {
            BoardModel board = new BoardModel(3, 3);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2) });
            Hole hole = board.AddHole(new Cell(0, 0), 1);

            int exitEvents = 0;
            board.GeckoExited += _ =>
            {
                exitEvents++;
            };

            StepResult res = board.TryStep(g, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsFalse(res.Ok);
            Assert.IsFalse(res.EntersHole);
            Assert.AreEqual(StepBlock.HoleWrongColor, res.Block);
            Assert.AreEqual(hole.Id, res.HoleId);

            Assert.IsFalse(g.IsGone);
            Assert.IsFalse(hole.IsGone);
            Assert.AreEqual(1, hole.CurrentColor);
            Assert.AreEqual(0, board.Turns);
            Assert.AreEqual(0, exitEvents);
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(0, 1)));
        }

        [Test]
        public void TryStep_KhayDay_TraVeTrayFullVaKhongChoVaoLo()
        {
            BoardModel board = new BoardModel(3, 3);
            Gecko g = board.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2) });
            Hole hole = board.AddHole(new Cell(0, 0), 0);

            board.HasTraySpace = () => false;

            StepResult blocked = board.TryStep(g, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsFalse(blocked.Ok);
            Assert.AreEqual(StepBlock.TrayFull, blocked.Block);
            Assert.AreEqual(hole.Id, blocked.HoleId);
            Assert.IsFalse(g.IsGone);
            Assert.IsFalse(hole.IsGone);
            Assert.AreEqual(0, board.Turns);

            // Khi khay trống trở lại thì vào lỗ thành công.
            board.HasTraySpace = () => true;
            StepResult ok = board.TryStep(g, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsTrue(ok.Ok);
            Assert.IsTrue(ok.EntersHole);
            Assert.IsTrue(g.IsGone);
            Assert.AreEqual(1, board.Turns);
        }

        [Test]
        public void TryStep_TacKeNhieuDoan_DoanDauVaoLoPhanConLaiTruotTheoVaDoiMauDau()
        {
            BoardModel board = new BoardModel(4, 5);
            Gecko g = board.AddGecko(
                new[] { new Cell(1, 1), new Cell(1, 2), new Cell(1, 3), new Cell(1, 4) },
                new[]
                {
                    new GeckoSegment(0, 10, 2),
                    new GeckoSegment(1, 7, 2),
                });
            Hole redHole = board.AddHole(new Cell(1, 0), 0);

            Assert.AreEqual(0, g.HeadColor);
            Assert.AreEqual(1, g.TailColor);
            Assert.AreEqual(17, g.TotalValue);

            ExitInfo capturedInfo = default;
            board.GeckoExited += info =>
            {
                capturedInfo = info;
            };

            StepResult res = board.TryStep(g, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(res.Ok);
            Assert.IsTrue(res.EntersHole);

            // Tắc kè vẫn còn đoạn thứ hai trượt tiến về phía lỗ thành [(1,1), (1,2)] và màu đầu đổi thành 1.
            Assert.IsFalse(g.IsGone);
            Assert.IsTrue(redHole.IsGone);
            Assert.AreEqual(1, g.Segments.Count);
            Assert.AreEqual(1, g.HeadColor);
            Assert.AreEqual(1, g.TailColor);
            Assert.AreEqual(7, g.TotalValue);

            Assert.AreEqual(2, g.Cells.Count);
            Assert.AreEqual(new Cell(1, 1), g.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), g.Cells[1]);

            // Ô ở đầu xa (1,3), (1,4) được giải phóng; hai ô đầu [(1,1), (1,2)] vẫn thuộc về g sau khi trượt.
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 3)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 4)));

            // ExitInfo ghi đúng các ô của đoạn đầu trước khi trượt, theo thứ tự từ đầu vào trong.
            Assert.AreEqual(0, capturedInfo.Color);
            Assert.AreEqual(10, capturedInfo.Value);
            Assert.AreEqual(2, capturedInfo.Cells.Length);
            Assert.AreEqual(new Cell(1, 1), capturedInfo.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), capturedInfo.Cells[1]);
        }

        [Test]
        public void TryStep_TacKeNhieuDoan_DoanDuoiVaoLo_ExitInfoSapTuDuoiVaoTrong()
        {
            BoardModel board = new BoardModel(3, 5);
            Gecko g = board.AddGecko(
                new[] { new Cell(1, 0), new Cell(1, 1), new Cell(1, 2), new Cell(1, 3) },
                new[]
                {
                    new GeckoSegment(0, 6, 2),
                    new GeckoSegment(1, 9, 2),
                });
            board.AddHole(new Cell(1, 4), 1);

            ExitInfo capturedInfo = default;
            board.GeckoExited += info =>
            {
                capturedInfo = info;
            };

            StepResult res = board.TryStep(g, GeckoEnd.Tail, new Cell(1, 4));
            Assert.IsTrue(res.Ok);
            Assert.IsTrue(res.EntersHole);

            Assert.IsFalse(g.IsGone);
            Assert.AreEqual(0, g.HeadColor);
            Assert.AreEqual(0, g.TailColor);
            Assert.AreEqual(2, g.Cells.Count);
            Assert.AreEqual(new Cell(1, 2), g.Cells[0]);
            Assert.AreEqual(new Cell(1, 3), g.Cells[1]);

            // Ô ở đầu xa (1,0), (1,1) được giải phóng; hai ô cuối [(1,2), (1,3)] vẫn thuộc về g sau khi trượt.
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 0)));
            Assert.AreEqual(-1, board.GeckoIdAt(new Cell(1, 1)));
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 2)));
            Assert.AreEqual(g.Id, board.GeckoIdAt(new Cell(1, 3)));

            // Đầu mút vào lỗ là đuôi (1,3), đi dần vào trong là (1,2).
            Assert.AreEqual(GeckoEnd.Tail, capturedInfo.End);
            Assert.AreEqual(1, capturedInfo.Color);
            Assert.AreEqual(9, capturedInfo.Value);
            Assert.AreEqual(2, capturedInfo.Cells.Length);
            Assert.AreEqual(new Cell(1, 3), capturedInfo.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), capturedInfo.Cells[1]);
        }

        [Test]
        public void LoVinhVien_DungMotLanRoiDongLaiVaChanBuocSau()
        {
            BoardModel board = new BoardModel(3, 4);
            Gecko g1 = board.AddGecko(0, 5, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko g2 = board.AddGecko(0, 5, new[] { new Cell(1, 0), new Cell(2, 0) });
            Hole permHole = board.AddHole(new Cell(0, 0), 0, HoleKind.Permanent);

            Assert.IsTrue(board.IsHoleOpen(permHole));

            // Lần 1: g1 vào được, lỗ không biến mất mà đánh dấu IsUsed = true.
            StepResult first = board.TryStep(g1, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsTrue(first.Ok);
            Assert.IsTrue(first.EntersHole);
            Assert.IsTrue(g1.IsGone);
            Assert.IsFalse(permHole.IsGone);
            Assert.IsTrue(permHole.IsUsed);
            Assert.IsFalse(board.IsHoleOpen(permHole));
            Assert.AreEqual(permHole.Id, board.HoleIdAt(new Cell(0, 0)));

            // Lần 2: g2 cùng màu bị chặn với lý do HoleClosed.
            StepResult second = board.TryStep(g2, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsFalse(second.Ok);
            Assert.AreEqual(StepBlock.HoleClosed, second.Block);
            Assert.AreEqual(permHole.Id, second.HoleId);
            Assert.IsFalse(g2.IsGone);
            Assert.AreEqual(1, board.Turns);
        }

        [Test]
        public void LoNhieuMau_DoiSangMauKeTiepSauKhiNhanConThuNhat()
        {
            BoardModel board = new BoardModel(3, 4);
            Gecko g1 = board.AddGecko(0, 5, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko g2 = board.AddGecko(1, 5, new[] { new Cell(1, 0), new Cell(2, 0) });
            Hole multiHole = board.AddHole(new Cell(0, 0), new[] { 0, 1 }, HoleKind.Normal);

            Assert.AreEqual(0, multiHole.CurrentColor);

            // Trước lượt 1, g2 màu 1 chưa vào được.
            Assert.AreEqual(StepBlock.HoleWrongColor, board.CheckStep(g2, GeckoEnd.Head, new Cell(0, 0)).Block);

            // g1 màu 0 vào -> lỗ chuyển sang màu 1 và vẫn mở.
            Assert.IsTrue(board.TryStep(g1, GeckoEnd.Head, new Cell(0, 0)).Ok);
            Assert.IsFalse(multiHole.IsGone);
            Assert.AreEqual(1, multiHole.CurrentColor);
            Assert.IsTrue(board.IsHoleOpen(multiHole));

            // g2 màu 1 vào -> hết màu, lỗ biến mất.
            Assert.IsTrue(board.TryStep(g2, GeckoEnd.Head, new Cell(0, 0)).Ok);
            Assert.IsTrue(multiHole.IsGone);
            Assert.AreEqual(-1, multiHole.CurrentColor);
            Assert.AreEqual(-1, board.HoleIdAt(new Cell(0, 0)));
            Assert.AreEqual(2, board.Turns);
        }

        [Test]
        public void AddGecko_DuLieuKhongHopLe_NemArgumentException()
        {
            BoardModel board = new BoardModel(4, 4);
            board.SetWall(new Cell(0, 0), true);
            board.AddHole(new Cell(0, 3), 0);
            board.AddGecko(0, 5, new[] { new Cell(2, 2), new Cell(2, 3) });

            // Rỗng hoặc null.
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, null));
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, Array.Empty<Cell>()));

            // Ngoài biên.
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(-1, 0), new Cell(0, 1) }));
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(3, 3), new Cell(3, 4) }));

            // Hai ô liên tiếp không kề 4 hướng (chéo hoặc cách xa).
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(1, 0), new Cell(2, 1) }));
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(1, 0), new Cell(1, 2) }));

            // Trùng ô trong thân.
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(1, 0), new Cell(1, 1), new Cell(1, 0) }));

            // Chồng lên tường / tắc kè khác / lỗ.
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(0, 0), new Cell(0, 1) }));
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(2, 1), new Cell(2, 2) }));
            Assert.Throws<ArgumentException>(() => board.AddGecko(0, 5, new[] { new Cell(0, 2), new Cell(0, 3) }));

            // Nhiều đoạn: tổng Length không khớp số ô hoặc Length <= 0 hoặc danh sách đoạn rỗng.
            Assert.Throws<ArgumentException>(() => board.AddGecko(
                new[] { new Cell(3, 0), new Cell(3, 1), new Cell(3, 2) },
                new[] { new GeckoSegment(0, 5, 1), new GeckoSegment(1, 5, 1) }));
            Assert.Throws<ArgumentException>(() => board.AddGecko(
                new[] { new Cell(3, 0), new Cell(3, 1) },
                new[] { new GeckoSegment(0, 5, 0), new GeckoSegment(1, 5, 2) }));
            Assert.Throws<ArgumentException>(() => board.AddGecko(
                new[] { new Cell(3, 0), new Cell(3, 1) },
                Array.Empty<GeckoSegment>()));

            // Sau tất cả các lần thêm lỗi, chỉ có đúng 1 tắc kè hợp lệ ban đầu.
            Assert.AreEqual(1, board.Geckos.Count);
        }

        [Test]
        public void FakeMechanic_ChanOCamDiChuyenVaNhanHookOnTurnSauMoiLanVaoLo()
        {
            BoardModel board = new BoardModel(4, 4);
            Gecko g1 = board.AddGecko(0, 10, new[] { new Cell(1, 1), new Cell(1, 2) });
            Gecko g2 = board.AddGecko(1, 8, new[] { new Cell(3, 1), new Cell(3, 2) });
            Hole hole = board.AddHole(new Cell(1, 0), 0);

            FakeMechanic mechanic = new FakeMechanic
            {
                HasBlockedCell = true,
                BlockedCell = new Cell(0, 1),
                FrozenGeckoId = g2.Id,
            };
            board.AddMechanic(mechanic);

            // Cơ chế chặn ô tĩnh -> Obstacle.
            StepResult obstacleRes = board.TryStep(g1, GeckoEnd.Head, new Cell(0, 1));
            Assert.IsFalse(obstacleRes.Ok);
            Assert.AreEqual(StepBlock.Obstacle, obstacleRes.Block);

            // Cơ chế cấm di chuyển g2 -> GeckoCannotMove.
            Assert.IsFalse(board.CanMove(g2));
            StepResult frozenRes = board.TryStep(g2, GeckoEnd.Head, new Cell(2, 1));
            Assert.IsFalse(frozenRes.Ok);
            Assert.AreEqual(StepBlock.GeckoCannotMove, frozenRes.Block);

            // Cơ chế chặn vào ô bằng CheckEnterCell -> Mechanic.
            mechanic.HasForbiddenEnterCell = true;
            mechanic.ForbiddenEnterCell = new Cell(2, 1);
            StepResult mechRes = board.TryStep(g1, GeckoEnd.Head, new Cell(2, 1));
            Assert.IsFalse(mechRes.Ok);
            Assert.AreEqual(StepBlock.Mechanic, mechRes.Block);
            mechanic.HasForbiddenEnterCell = false;

            // Cơ chế đóng lỗ -> HoleClosed.
            mechanic.ClosedHoleId = hole.Id;
            Assert.IsFalse(board.IsHoleOpen(hole));
            Assert.AreEqual(StepBlock.HoleClosed, board.CheckStep(g1, GeckoEnd.Head, new Cell(1, 0)).Block);
            mechanic.ClosedHoleId = -1;

            // Cơ chế cấm vào lỗ -> GeckoCannotExit.
            mechanic.CannotExitGeckoId = g1.Id;
            Assert.IsFalse(board.CanExit(g1, GeckoEnd.Head));
            Assert.AreEqual(StepBlock.GeckoCannotExit, board.CheckStep(g1, GeckoEnd.Head, new Cell(1, 0)).Block);
            mechanic.CannotExitGeckoId = -1;

            // Bước thường gọi OnStep.
            Assert.IsTrue(board.TryStep(g1, GeckoEnd.Head, new Cell(2, 1)).Ok);
            Assert.AreEqual(1, mechanic.StepCount);
            Assert.AreEqual(0, mechanic.TurnCount);

            // Đi ngược đầu lên lại (1,1) không được (thân đang ở (2,1),(1,1)), kéo đầu sang trái (2,0) rồi lên lỗ (1,0).
            Assert.IsTrue(board.TryStep(g1, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.AreEqual(2, mechanic.StepCount);

            List<string> eventOrder = new List<string>();
            board.GeckoExited += _ =>
            {
                eventOrder.Add("GeckoExited");
            };
            board.TurnAdvanced += _ =>
            {
                eventOrder.Add("TurnAdvanced");
            };

            mechanic.CallLog.Clear();
            StepResult exitRes = board.TryStep(g1, GeckoEnd.Head, new Cell(1, 0));
            Assert.IsTrue(exitRes.Ok);
            Assert.IsTrue(exitRes.EntersHole);

            Assert.AreEqual(1, mechanic.ExitCount);
            Assert.AreEqual(1, mechanic.TurnCount);
            Assert.AreEqual(2, mechanic.CallLog.Count);
            Assert.AreEqual("OnGeckoExited", mechanic.CallLog[0]);
            Assert.AreEqual("OnTurn", mechanic.CallLog[1]);
            Assert.AreEqual(2, eventOrder.Count);
            Assert.AreEqual("GeckoExited", eventOrder[0]);
            Assert.AreEqual("TurnAdvanced", eventOrder[1]);
        }

        [Test]
        public void Clone_DocLapVoiBanGoc_KeCaCoCheVaKhongSaoChepSuKien()
        {
            BoardModel original = new BoardModel(4, 4);
            original.SetWall(new Cell(3, 3), true);
            Gecko origGecko = original.AddGecko(0, 10, new[] { new Cell(1, 1), new Cell(1, 2) });
            Hole origHole = original.AddHole(new Cell(1, 0), 0);

            bool trayHasSpace = true;
            original.HasTraySpace = () => trayHasSpace;

            FakeMechanic origMechanic = new FakeMechanic();
            original.AddMechanic(origMechanic);

            int originalEventCount = 0;
            original.GeckoMoved += (g, end) =>
            {
                originalEventCount++;
            };
            original.GeckoExited += _ =>
            {
                originalEventCount++;
            };
            original.TurnAdvanced += _ =>
            {
                originalEventCount++;
            };

            BoardModel clone = original.Clone();

            // Delegate HasTraySpace được giữ tham chiếu.
            trayHasSpace = false;
            Assert.AreEqual(StepBlock.TrayFull, clone.CheckStep(clone.Geckos[0], GeckoEnd.Head, new Cell(1, 0)).Block);
            trayHasSpace = true;

            // Di chuyển và cho tắc kè vào lỗ trên bản sao không ảnh hưởng bản gốc và không kích hoạt event của bản gốc.
            Assert.IsTrue(clone.TryStep(clone.Geckos[0], GeckoEnd.Head, new Cell(0, 1)).Ok);
            Assert.IsTrue(clone.TryStep(clone.Geckos[0], GeckoEnd.Head, new Cell(0, 0)).Ok);
            Assert.IsTrue(clone.TryStep(clone.Geckos[0], GeckoEnd.Head, new Cell(1, 0)).Ok);

            Assert.IsTrue(clone.Geckos[0].IsGone);
            Assert.IsTrue(clone.Holes[0].IsGone);
            Assert.AreEqual(1, clone.Turns);
            Assert.AreEqual(1, ((FakeMechanic)clone.Mechanics[0]).TurnCount);

            // Bản gốc hoàn toàn không đổi.
            Assert.AreEqual(0, originalEventCount);
            Assert.IsFalse(origGecko.IsGone);
            Assert.AreEqual(new Cell(1, 1), origGecko.Cells[0]);
            Assert.AreEqual(new Cell(1, 2), origGecko.Cells[1]);
            Assert.AreEqual(origGecko.Id, original.GeckoIdAt(new Cell(1, 1)));
            Assert.IsFalse(origHole.IsGone);
            Assert.AreEqual(origHole.Id, original.HoleIdAt(new Cell(1, 0)));
            Assert.AreEqual(0, original.Turns);
            Assert.AreEqual(0, origMechanic.StepCount);
            Assert.AreEqual(0, origMechanic.TurnCount);
        }
    }
}
