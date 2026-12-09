using System.Collections.Generic;
using NUnit.Framework;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử 5 cơ chế bảng đầu tiên (tắc kè đóng băng, lỗ đóng băng, đá có số,
    /// khóa &amp; chìa, lỗ nhả tắc kè), nhân bản <see cref="BoardModel.Clone"/>,
    /// dựng màn bằng <see cref="LevelBuilder"/>, kiểm hợp lệ bằng <see cref="LevelValidator"/>
    /// và tương tác với <see cref="MoveFinder"/> / <see cref="GameRules"/>.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class MechanicsTests
    {
        private static PictureData CreateValid21x14Picture()
        {
            // 21x14 = 294 pixel: 10 hàng trên màu R (210), 4 hàng dưới màu B (84).
            List<string> rows = new List<string>(14);
            string redRow = new string('R', 21);
            string blueRow = new string('B', 21);
            for (int r = 0; r < 10; r++)
            {
                rows.Add(redRow);
            }

            for (int r = 0; r < 4; r++)
            {
                rows.Add(blueRow);
            }

            return new PictureData
            {
                id = "mech_pic_21x14",
                name = "Tranh test cơ chế",
                theme = "Test",
                source = string.Empty,
                width = 21,
                height = 14,
                palette = new List<PaletteEntry>
                {
                    new PaletteEntry { key = "R", color = "#f23a46" },
                    new PaletteEntry { key = "B", color = "#2fc4f2" },
                },
                rows = rows,
            };
        }

        private static PictureModel BuildSmallPicture(params string[] rows)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            int[] colors = new int[width * height];

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    char ch = rows[r][c];
                    colors[r * width + c] = ch == '.' ? PictureModel.Empty : ch - 'A';
                }
            }

            return new PictureModel(width, height, colors);
        }

        [Test]
        public void FrozenGecko_BiBangKhongKeoDuoc_SauNLuotTanBangVaKeoDuoc()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko frozenGecko = board.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko helper1 = board.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            Gecko helper2 = board.AddGecko(1, 5, new[] { new Cell(3, 1), new Cell(3, 2) });
            board.AddHole(new Cell(0, 0), 0);
            board.AddHole(new Cell(2, 0), 1);
            board.AddHole(new Cell(3, 0), 1);

            FrozenGeckoMechanic frozen = new FrozenGeckoMechanic();
            frozen.SetFrozen(frozenGecko.Id, 2);
            board.AddMechanic(frozen);

            List<(int Id, int Count)> changes = new List<(int, int)>();
            frozen.CountChanged += (id, count) =>
            {
                changes.Add((id, count));
            };

            // Đang đóng băng N = 2: không kéo, không vào lỗ, lý do = GeckoFrozen.
            Assert.IsFalse(board.CanMove(frozenGecko));
            Assert.IsFalse(board.CanExit(frozenGecko, GeckoEnd.Head));
            Assert.AreEqual(StepBlock.GeckoFrozen, board.GetMoveBlock(frozenGecko));
            Assert.AreEqual(StepBlock.GeckoFrozen, board.CheckStep(frozenGecko, GeckoEnd.Head, new Cell(1, 1)).Block);
            Assert.AreEqual(StepBlock.GeckoFrozen, board.CheckStep(frozenGecko, GeckoEnd.Head, new Cell(0, 0)).Block);

            // Lượt 1: helper1 vào lỗ -> N giảm còn 1, vẫn bị băng.
            Assert.IsTrue(board.TryStep(helper1, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.AreEqual(1, frozen.GetCount(frozenGecko.Id));
            Assert.AreEqual(StepBlock.GeckoFrozen, board.CheckStep(frozenGecko, GeckoEnd.Head, new Cell(1, 1)).Block);

            // Lượt 2: helper2 vào lỗ -> N về 0, tan băng và kéo / vào lỗ được.
            Assert.IsTrue(board.TryStep(helper2, GeckoEnd.Head, new Cell(3, 0)).Ok);
            Assert.AreEqual(0, frozen.GetCount(frozenGecko.Id));
            Assert.IsTrue(board.CanMove(frozenGecko));
            Assert.AreEqual(StepBlock.None, board.GetMoveBlock(frozenGecko));

            StepResult moveRes = board.TryStep(frozenGecko, GeckoEnd.Head, new Cell(1, 1));
            Assert.IsTrue(moveRes.Ok);

            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual((frozenGecko.Id, 1), changes[0]);
            Assert.AreEqual((frozenGecko.Id, 0), changes[1]);
        }

        [Test]
        public void FrozenHole_BiBangKhongVaoDuoc_SauNLuotMoRa()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko mainGecko = board.AddGecko(0, 10, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko helper1 = board.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            Gecko helper2 = board.AddGecko(1, 5, new[] { new Cell(3, 1), new Cell(3, 2) });
            Hole frozenHole = board.AddHole(new Cell(0, 0), 0);
            board.AddHole(new Cell(2, 0), 1);
            board.AddHole(new Cell(3, 0), 1);

            FrozenHoleMechanic frozen = new FrozenHoleMechanic();
            frozen.SetFrozen(frozenHole.Id, 2);
            board.AddMechanic(frozen);

            List<(int Id, int Count)> changes = new List<(int, int)>();
            frozen.CountChanged += (id, count) =>
            {
                changes.Add((id, count));
            };

            // Lỗ đóng băng N = 2 -> HoleFrozen.
            Assert.IsFalse(board.IsHoleOpen(frozenHole));
            Assert.AreEqual(StepBlock.HoleFrozen, board.GetHoleBlock(frozenHole));
            StepResult blocked = board.CheckStep(mainGecko, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsFalse(blocked.Ok);
            Assert.AreEqual(StepBlock.HoleFrozen, blocked.Block);
            Assert.AreEqual(frozenHole.Id, blocked.HoleId);

            // Lượt 1: N -> 1, vẫn HoleFrozen.
            Assert.IsTrue(board.TryStep(helper1, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.AreEqual(1, frozen.GetCount(frozenHole.Id));
            Assert.AreEqual(StepBlock.HoleFrozen, board.CheckStep(mainGecko, GeckoEnd.Head, new Cell(0, 0)).Block);

            // Lượt 2: N -> 0, lỗ mở và tắc kè vào được.
            Assert.IsTrue(board.TryStep(helper2, GeckoEnd.Head, new Cell(3, 0)).Ok);
            Assert.AreEqual(0, frozen.GetCount(frozenHole.Id));
            Assert.IsTrue(board.IsHoleOpen(frozenHole));
            Assert.AreEqual(StepBlock.None, board.GetHoleBlock(frozenHole));

            StepResult enter = board.TryStep(mainGecko, GeckoEnd.Head, new Cell(0, 0));
            Assert.IsTrue(enter.Ok);
            Assert.IsTrue(enter.EntersHole);
            Assert.IsTrue(mainGecko.IsGone);

            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual((frozenHole.Id, 1), changes[0]);
            Assert.AreEqual((frozenHole.Id, 0), changes[1]);
        }

        [Test]
        public void Rock_ChanOVoiObstacle_SauNLuotVoVaDiQuaDuoc()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko walker = board.AddGecko(0, 10, new[] { new Cell(0, 2), new Cell(0, 3) });
            Gecko helper1 = board.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            Gecko helper2 = board.AddGecko(1, 5, new[] { new Cell(3, 1), new Cell(3, 2) });
            board.AddHole(new Cell(2, 0), 1);
            board.AddHole(new Cell(3, 0), 1);

            RockMechanic rocks = new RockMechanic();
            rocks.AddRock(new Cell(0, 1), 2);
            board.AddMechanic(rocks);

            List<int> changedIndices = new List<int>();
            rocks.Changed += idx =>
            {
                changedIndices.Add(idx);
            };

            // Đá N = 2 chặn ô (0,1) bằng StepBlock.Obstacle.
            Assert.IsFalse(rocks.Rocks[0].IsBroken);
            Assert.AreEqual(2, rocks.Rocks[0].Count);
            Assert.AreEqual(StepBlock.Obstacle, board.CheckStep(walker, GeckoEnd.Head, new Cell(0, 1)).Block);

            // Lượt 1: đá còn 1, vẫn chặn.
            Assert.IsTrue(board.TryStep(helper1, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.AreEqual(1, rocks.Rocks[0].Count);
            Assert.IsFalse(rocks.Rocks[0].IsBroken);
            Assert.AreEqual(StepBlock.Obstacle, board.CheckStep(walker, GeckoEnd.Head, new Cell(0, 1)).Block);

            // Lượt 2: đá về 0 -> vỡ, đi qua được.
            Assert.IsTrue(board.TryStep(helper2, GeckoEnd.Head, new Cell(3, 0)).Ok);
            Assert.AreEqual(0, rocks.Rocks[0].Count);
            Assert.IsTrue(rocks.Rocks[0].IsBroken);

            StepResult pass = board.TryStep(walker, GeckoEnd.Head, new Cell(0, 1));
            Assert.IsTrue(pass.Ok);
            Assert.AreEqual(new Cell(0, 1), walker.Cells[0]);

            Assert.AreEqual(2, changedIndices.Count);
            Assert.AreEqual(0, changedIndices[0]);
            Assert.AreEqual(0, changedIndices[1]);
        }

        [Test]
        public void LockKey_HaiChiaVangMoKhoaVang_ChiaBacKhongMoKhoaVang()
        {
            BoardModel board = new BoardModel(6, 5);
            Gecko lockedGold1 = board.AddGecko(0, 8, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko lockedGold2 = board.AddGecko(0, 8, new[] { new Cell(1, 1), new Cell(1, 2) });
            Gecko goldKey1 = board.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            Gecko goldKey2 = board.AddGecko(1, 5, new[] { new Cell(3, 1), new Cell(3, 2) });
            Gecko silverKey = board.AddGecko(2, 5, new[] { new Cell(4, 1), new Cell(4, 2) });
            board.AddHole(new Cell(2, 0), 1);
            board.AddHole(new Cell(3, 0), 1);
            board.AddHole(new Cell(4, 0), 2);

            LockKeyMechanic lockKey = new LockKeyMechanic();
            lockKey.AddLock(lockedGold1.Id, MechanicKeys.LockGold);
            lockKey.AddLock(lockedGold2.Id, MechanicKeys.LockGold);
            lockKey.AddKey(goldKey1.Id, MechanicKeys.LockGold);
            lockKey.AddKey(goldKey2.Id, MechanicKeys.LockGold);
            lockKey.AddKey(silverKey.Id, MechanicKeys.LockSilver);
            lockKey.FinalizeNeeds();
            board.AddMechanic(lockKey);

            int changedEvents = 0;
            lockKey.Changed += () =>
            {
                changedEvents++;
            };

            Assert.IsTrue(lockKey.IsLocked(lockedGold1.Id, out string color1));
            Assert.AreEqual(MechanicKeys.LockGold, color1);
            Assert.AreEqual(2, lockKey.GetMissingKeys(MechanicKeys.LockGold));
            Assert.AreEqual(1, lockKey.GetMissingKeys(MechanicKeys.LockSilver));
            Assert.IsTrue(lockKey.HasKey(goldKey1.Id, out string kCol));
            Assert.AreEqual(MechanicKeys.LockGold, kCol);
            Assert.AreEqual(StepBlock.GeckoLocked, board.CheckStep(lockedGold1, GeckoEnd.Head, new Cell(0, 0)).Block);

            // Chìa bạc vào lỗ: không ảnh hưởng khóa vàng.
            Assert.IsTrue(board.TryStep(silverKey, GeckoEnd.Head, new Cell(4, 0)).Ok);
            Assert.AreEqual(0, lockKey.GetMissingKeys(MechanicKeys.LockSilver));
            Assert.AreEqual(2, lockKey.GetMissingKeys(MechanicKeys.LockGold));
            Assert.IsTrue(lockKey.IsLocked(lockedGold1.Id, out _));
            Assert.AreEqual(StepBlock.GeckoLocked, board.CheckStep(lockedGold1, GeckoEnd.Head, new Cell(0, 0)).Block);

            // Chìa vàng 1 vào lỗ: còn thiếu 1 chìa vàng -> vẫn khóa.
            Assert.IsTrue(board.TryStep(goldKey1, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.IsFalse(lockKey.HasKey(goldKey1.Id, out _));
            Assert.AreEqual(1, lockKey.GetMissingKeys(MechanicKeys.LockGold));
            Assert.IsTrue(lockKey.IsLocked(lockedGold1.Id, out _));
            Assert.IsTrue(lockKey.IsLocked(lockedGold2.Id, out _));
            Assert.AreEqual(StepBlock.GeckoLocked, board.CheckStep(lockedGold1, GeckoEnd.Head, new Cell(0, 0)).Block);

            // Chìa vàng 2 vào lỗ: đủ chìa -> mọi tắc kè khóa vàng đều mở.
            Assert.IsTrue(board.TryStep(goldKey2, GeckoEnd.Head, new Cell(3, 0)).Ok);
            Assert.AreEqual(0, lockKey.GetMissingKeys(MechanicKeys.LockGold));
            Assert.IsFalse(lockKey.IsLocked(lockedGold1.Id, out _));
            Assert.IsFalse(lockKey.IsLocked(lockedGold2.Id, out _));
            Assert.IsTrue(board.TryStep(lockedGold1, GeckoEnd.Head, new Cell(0, 0)).Ok);
            Assert.IsTrue(board.TryStep(lockedGold2, GeckoEnd.Head, new Cell(1, 0)).Ok);

            Assert.AreEqual(3, changedEvents);
        }

        [Test]
        public void LockKey_TacKeNhieuDoanMangChia_ChiTinhChiaMotLan()
        {
            BoardModel board = new BoardModel(5, 5);
            Gecko locked = board.AddGecko(0, 5, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko multiKey = board.AddGecko(
                new[] { new Cell(2, 1), new Cell(2, 2), new Cell(2, 3), new Cell(2, 4) },
                new[]
                {
                    new GeckoSegment(1, 4, 2),
                    new GeckoSegment(2, 4, 2),
                });
            Gecko otherKey = board.AddGecko(1, 4, new[] { new Cell(4, 1), new Cell(4, 2) });
            board.AddHole(new Cell(2, 0), new[] { 1, 2 }, HoleKind.Normal);
            board.AddHole(new Cell(4, 0), 1);

            LockKeyMechanic lockKey = new LockKeyMechanic();
            lockKey.AddLock(locked.Id, MechanicKeys.LockGold);
            lockKey.AddKey(multiKey.Id, MechanicKeys.LockGold);
            lockKey.AddKey(otherKey.Id, MechanicKeys.LockGold);
            lockKey.FinalizeNeeds();
            board.AddMechanic(lockKey);

            // Đoạn 1 của multiKey vào lỗ: trừ 1 chìa (2 -> 1), chìa không còn trên multiKey.
            Assert.IsTrue(board.TryStep(multiKey, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.IsFalse(multiKey.IsGone);
            Assert.IsFalse(lockKey.HasKey(multiKey.Id, out _));
            Assert.AreEqual(1, lockKey.GetMissingKeys(MechanicKeys.LockGold));

            // Đoạn 2 của multiKey vào lỗ: không trừ thêm chìa (vẫn còn thiếu 1 chìa từ otherKey).
            Assert.IsTrue(board.TryStep(multiKey, GeckoEnd.Head, new Cell(2, 0)).Ok);
            Assert.IsTrue(multiKey.IsGone);
            Assert.AreEqual(1, lockKey.GetMissingKeys(MechanicKeys.LockGold));
            Assert.IsTrue(lockKey.IsLocked(locked.Id, out _));
        }

        [Test]
        public void Spawner_N1SauMotLuotNhaDungThongSo_DauXaNhatVaPhatGeckoAdded()
        {
            BoardModel board = new BoardModel(5, 5);
            // Tường hàng 1 để ép đường tham lam từ spawner (2,0) đi thẳng sang phải: (2,1) -> (2,2) -> (2,3).
            board.SetWall(new Cell(1, 0), true);
            board.SetWall(new Cell(1, 1), true);
            board.SetWall(new Cell(1, 2), true);
            board.SetWall(new Cell(1, 3), true);

            Gecko helper = board.AddGecko(0, 5, new[] { new Cell(4, 1), new Cell(4, 2) });
            board.AddHole(new Cell(4, 0), 0);

            SpawnerMechanic spawners = new SpawnerMechanic();
            spawners.AddSpawner(new Cell(2, 0), 1, color: 2, value: 13, len: 3);
            board.AddMechanic(spawners);

            List<Gecko> addedGeckos = new List<Gecko>();
            board.GeckoAdded += g =>
            {
                addedGeckos.Add(g);
            };

            List<(int Index, Gecko Gecko)> spawnedEvents = new List<(int, Gecko)>();
            spawners.Spawned += (idx, g) =>
            {
                spawnedEvents.Add((idx, g));
            };

            // Trước khi nhả: ô spawner bị chặn (Obstacle).
            Assert.IsFalse(spawners.Spawners[0].IsSpawned);
            Assert.AreEqual(1, spawners.Spawners[0].Count);
            Assert.IsTrue(spawners.IsCellBlocked(board, new Cell(2, 0)));

            // Sau 1 lượt: N -> 0, nhả tắc kè mới.
            Assert.IsTrue(board.TryStep(helper, GeckoEnd.Head, new Cell(4, 0)).Ok);

            Assert.IsTrue(spawners.Spawners[0].IsSpawned);
            Assert.AreEqual(0, spawners.Spawners[0].Count);
            Assert.IsFalse(spawners.IsCellBlocked(board, new Cell(2, 0)));

            Assert.AreEqual(1, addedGeckos.Count);
            Assert.AreEqual(1, spawnedEvents.Count);
            Assert.AreEqual(0, spawnedEvents[0].Index);

            Gecko spawned = spawnedEvents[0].Gecko;
            Assert.AreSame(spawned, addedGeckos[0]);
            Assert.AreEqual(2, spawned.HeadColor);
            Assert.AreEqual(13, spawned.TotalValue);
            Assert.AreEqual(3, spawned.Cells.Count);

            // Đường tìm được là (2,1)->(2,2)->(2,3); đảo ngược nên đầu ở ô xa spawner nhất (2,3).
            Assert.AreEqual(new Cell(2, 3), spawned.Cells[0]);
            Assert.AreEqual(new Cell(2, 2), spawned.Cells[1]);
            Assert.AreEqual(new Cell(2, 1), spawned.Cells[2]);

            // Lưới chiếm ô của BoardModel được cập nhật đầy đủ.
            Assert.AreEqual(spawned.Id, board.GeckoIdAt(new Cell(2, 3)));
            Assert.AreEqual(spawned.Id, board.GeckoIdAt(new Cell(2, 2)));
            Assert.AreEqual(spawned.Id, board.GeckoIdAt(new Cell(2, 1)));
        }

        [Test]
        public void Spawner_BiBitKinKhongNha_MoChoKhiKeoThiNhaTrongOnStep()
        {
            BoardModel board = new BoardModel(4, 5);
            // Hàng 1 là tường chắn dưới spawner (0,0) và hành lang hàng 0.
            board.SetWall(new Cell(1, 0), true);
            board.SetWall(new Cell(1, 1), true);
            board.SetWall(new Cell(1, 2), true);

            // Blocker chiếm (0,3) và (1,3), khiến hành lang chỉ còn 2 ô trống (0,1), (0,2) (< len = 3).
            Gecko blocker = board.AddGecko(0, 4, new[] { new Cell(0, 3), new Cell(1, 3) });
            Gecko helper = board.AddGecko(1, 4, new[] { new Cell(3, 1), new Cell(3, 2) });
            board.AddHole(new Cell(3, 0), 1);

            SpawnerMechanic spawners = new SpawnerMechanic();
            spawners.AddSpawner(new Cell(0, 0), 1, color: 2, value: 9, len: 3);
            board.AddMechanic(spawners);

            List<Gecko> addedGeckos = new List<Gecko>();
            board.GeckoAdded += g =>
            {
                addedGeckos.Add(g);
            };

            // Lượt 1: N về 0 nhưng chỉ có 2 ô trống -> khác prototype, phải đủ Len = 3 nên CHƯA nhả.
            Assert.IsTrue(board.TryStep(helper, GeckoEnd.Head, new Cell(3, 0)).Ok);
            Assert.AreEqual(0, spawners.Spawners[0].Count);
            Assert.IsFalse(spawners.Spawners[0].IsSpawned);
            Assert.AreEqual(0, addedGeckos.Count);

            // Kéo đuôi blocker xuống (2,3) -> ô (0,3) được giải phóng trong OnStep -> spawner nhả ngay!
            StepResult step = board.TryStep(blocker, GeckoEnd.Tail, new Cell(2, 3));
            Assert.IsTrue(step.Ok);
            Assert.IsTrue(spawners.Spawners[0].IsSpawned);
            Assert.AreEqual(1, addedGeckos.Count);

            Gecko spawned = addedGeckos[0];
            Assert.AreEqual(3, spawned.Cells.Count);
            Assert.AreEqual(new Cell(0, 3), spawned.Cells[0]);
            Assert.AreEqual(new Cell(0, 2), spawned.Cells[1]);
            Assert.AreEqual(new Cell(0, 1), spawned.Cells[2]);
            Assert.AreEqual(spawned.Id, board.GeckoIdAt(new Cell(0, 3)));
        }

        [Test]
        public void Clone_DocLapTrangThaiCa5CoChe_KhongAnhHuongBanGoc()
        {
            BoardModel original = new BoardModel(6, 6);
            original.SetWall(new Cell(4, 1), true);
            original.SetWall(new Cell(4, 2), true);

            Gecko frozenGecko = original.AddGecko(0, 5, new[] { new Cell(0, 1), new Cell(0, 2) });
            Gecko lockedGecko = original.AddGecko(0, 5, new[] { new Cell(1, 1), new Cell(1, 2) });
            Gecko keyGecko = original.AddGecko(1, 5, new[] { new Cell(2, 1), new Cell(2, 2) });
            Hole frozenHole = original.AddHole(new Cell(0, 0), 0);
            original.AddHole(new Cell(2, 0), 1);

            FrozenGeckoMechanic origFrozenGecko = new FrozenGeckoMechanic();
            origFrozenGecko.SetFrozen(frozenGecko.Id, 1);

            FrozenHoleMechanic origFrozenHole = new FrozenHoleMechanic();
            origFrozenHole.SetFrozen(frozenHole.Id, 1);

            RockMechanic origRock = new RockMechanic();
            origRock.AddRock(new Cell(3, 3), 1);

            LockKeyMechanic origLockKey = new LockKeyMechanic();
            origLockKey.AddLock(lockedGecko.Id, MechanicKeys.LockGold);
            origLockKey.AddKey(keyGecko.Id, MechanicKeys.LockGold);
            origLockKey.FinalizeNeeds();

            SpawnerMechanic origSpawner = new SpawnerMechanic();
            origSpawner.AddSpawner(new Cell(5, 0), 1, color: 0, value: 6, len: 2);

            original.AddMechanic(origFrozenGecko);
            original.AddMechanic(origFrozenHole);
            original.AddMechanic(origRock);
            original.AddMechanic(origLockKey);
            original.AddMechanic(origSpawner);

            int originalEvents = 0;
            original.GeckoAdded += _ => { originalEvents++; };
            origFrozenGecko.CountChanged += (_, __) => { originalEvents++; };
            origFrozenHole.CountChanged += (_, __) => { originalEvents++; };
            origRock.Changed += _ => { originalEvents++; };
            origLockKey.Changed += () => { originalEvents++; };
            origSpawner.Spawned += (_, __) => { originalEvents++; };

            BoardModel clone = original.Clone();

            // Trên bản sao: cho keyGecko vào lỗ -> tan băng gecko & hole, vỡ đá, mở khóa, nhả spawner.
            Assert.IsTrue(clone.TryStep(clone.Geckos[keyGecko.Id], GeckoEnd.Head, new Cell(2, 0)).Ok);

            FrozenGeckoMechanic cloneFrozenGecko = LevelBuilder.FindMechanic<FrozenGeckoMechanic>(clone);
            FrozenHoleMechanic cloneFrozenHole = LevelBuilder.FindMechanic<FrozenHoleMechanic>(clone);
            RockMechanic cloneRock = LevelBuilder.FindMechanic<RockMechanic>(clone);
            LockKeyMechanic cloneLockKey = LevelBuilder.FindMechanic<LockKeyMechanic>(clone);
            SpawnerMechanic cloneSpawner = LevelBuilder.FindMechanic<SpawnerMechanic>(clone);

            Assert.AreEqual(0, cloneFrozenGecko.GetCount(frozenGecko.Id));
            Assert.AreEqual(0, cloneFrozenHole.GetCount(frozenHole.Id));
            Assert.IsTrue(cloneRock.Rocks[0].IsBroken);
            Assert.IsFalse(cloneLockKey.IsLocked(lockedGecko.Id, out _));
            Assert.IsTrue(cloneSpawner.Spawners[0].IsSpawned);
            Assert.AreEqual(4, clone.Geckos.Count);

            // Bản gốc hoàn toàn không đổi và không phát bất kỳ sự kiện nào.
            Assert.AreEqual(0, originalEvents);
            Assert.AreEqual(1, origFrozenGecko.GetCount(frozenGecko.Id));
            Assert.AreEqual(1, origFrozenHole.GetCount(frozenHole.Id));
            Assert.IsFalse(origRock.Rocks[0].IsBroken);
            Assert.AreEqual(1, origRock.Rocks[0].Count);
            Assert.IsTrue(origLockKey.IsLocked(lockedGecko.Id, out _));
            Assert.AreEqual(1, origLockKey.GetMissingKeys(MechanicKeys.LockGold));
            Assert.IsFalse(origSpawner.Spawners[0].IsSpawned);
            Assert.AreEqual(1, origSpawner.Spawners[0].Count);
            Assert.AreEqual(3, original.Geckos.Count);
        }

        [Test]
        public void LevelBuilder_JsonDu5CoCheDungDung_VaJsonCuKhongCoCoChe()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData level = new LevelData
            {
                id = "all_5_mechanics",
                pictureId = picture.id,
                traySlots = 4,
                board = new BoardData
                {
                    rows = 6,
                    cols = 6,
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "R" }, kind = "normal", frozen = 2 },
                        new HoleData { r = 2, c = 0, colors = new List<string> { "B" }, kind = "normal" },
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 0, c = 1 },
                                new CellData { r = 0, c = 2 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "R", value = 150, len = 2 },
                            },
                            frozen = 3,
                            lockColor = MechanicKeys.LockGold,
                        },
                        new GeckoData
                        {
                            cells = new List<CellData>
                            {
                                new CellData { r = 2, c = 1 },
                                new CellData { r = 2, c = 2 },
                            },
                            segs = new List<SegmentData>
                            {
                                new SegmentData { color = "B", value = 84, len = 2 },
                            },
                            keyColor = MechanicKeys.LockGold,
                        },
                    },
                    objects = new List<ObjectData>
                    {
                        new ObjectData
                        {
                            type = MechanicKeys.Rock,
                            cells = new List<CellData> { new CellData { r = 4, c = 4 } },
                            n = 2,
                        },
                        new ObjectData
                        {
                            type = MechanicKeys.Spawner,
                            cells = new List<CellData> { new CellData { r = 5, c = 0 } },
                            n = 1,
                            spec = new SpawnSpec { color = "R", value = 60, len = 2 },
                        },
                    },
                },
            };

            // Round-trip qua JSON để kiểm tra tuần tự hóa Unity JsonUtility.
            LevelData restored = LevelData.FromJson(level.ToJson());
            BoardModel board = LevelBuilder.BuildBoard(restored, picture);

            Assert.AreEqual(5, board.Mechanics.Count);

            FrozenGeckoMechanic frozenGeckos = LevelBuilder.FindMechanic<FrozenGeckoMechanic>(board);
            FrozenHoleMechanic frozenHoles = LevelBuilder.FindMechanic<FrozenHoleMechanic>(board);
            RockMechanic rocks = LevelBuilder.FindMechanic<RockMechanic>(board);
            LockKeyMechanic lockKeys = LevelBuilder.FindMechanic<LockKeyMechanic>(board);
            SpawnerMechanic spawners = LevelBuilder.FindMechanic<SpawnerMechanic>(board);

            Assert.IsNotNull(frozenGeckos);
            Assert.IsNotNull(frozenHoles);
            Assert.IsNotNull(rocks);
            Assert.IsNotNull(lockKeys);
            Assert.IsNotNull(spawners);
            Assert.IsTrue(board.TryGetMechanic(out SpawnerMechanic spawnerViaBoard));
            Assert.AreSame(spawners, spawnerViaBoard);

            Assert.AreEqual(3, frozenGeckos.GetCount(0));
            Assert.AreEqual(0, frozenGeckos.GetCount(1));
            Assert.AreEqual(2, frozenHoles.GetCount(0));
            Assert.AreEqual(0, frozenHoles.GetCount(1));

            Assert.AreEqual(1, rocks.Rocks.Count);
            Assert.AreEqual(new Cell(4, 4), rocks.Rocks[0].Cell);
            Assert.AreEqual(2, rocks.Rocks[0].Count);

            Assert.IsTrue(lockKeys.IsLocked(0, out string lockCol));
            Assert.AreEqual(MechanicKeys.LockGold, lockCol);
            Assert.IsTrue(lockKeys.HasKey(1, out string keyCol));
            Assert.AreEqual(MechanicKeys.LockGold, keyCol);
            Assert.AreEqual(1, lockKeys.GetMissingKeys(MechanicKeys.LockGold));

            Assert.AreEqual(1, spawners.Spawners.Count);
            Assert.AreEqual(new Cell(5, 0), spawners.Spawners[0].Cell);
            Assert.AreEqual(1, spawners.Spawners[0].Count);
            Assert.AreEqual(0, spawners.Spawners[0].Color); // 'R' = index 0 trong bảng màu
            Assert.AreEqual(60, spawners.Spawners[0].Value);
            Assert.AreEqual(2, spawners.Spawners[0].Len);

            // JSON đời cũ không có trường cơ chế mới vẫn đọc bình thường và không gắn cơ chế nào.
            const string legacyJson = @"{
                ""id"": ""legacy_01"",
                ""pictureId"": ""mech_pic_21x14"",
                ""hard"": false,
                ""introMechanics"": [],
                ""traySlots"": 4,
                ""board"": {
                    ""rows"": 4,
                    ""cols"": 4,
                    ""walls"": [{ ""r"": 3, ""c"": 3 }],
                    ""holes"": [{ ""r"": 0, ""c"": 0, ""colors"": [""R""], ""kind"": ""normal"" }],
                    ""geckos"": [{
                        ""cells"": [{ ""r"": 0, ""c"": 1 }, { ""r"": 0, ""c"": 2 }],
                        ""segs"": [{ ""color"": ""R"", ""value"": 210, ""len"": 2 }]
                    }]
                }
            }";

            LevelData legacyLevel = LevelData.FromJson(legacyJson);
            BoardModel legacyBoard = LevelBuilder.BuildBoard(legacyLevel, picture);
            Assert.AreEqual(0, legacyBoard.Mechanics.Count);
            Assert.IsNull(LevelBuilder.FindMechanic<FrozenGeckoMechanic>(legacyBoard));
        }

        [Test]
        public void LevelValidator_BatBienMauTinhSpawner_VaKiemLoiCoChe()
        {
            PictureData picture = CreateValid21x14Picture();
            LevelData valid = new LevelData
            {
                id = "val_ok",
                pictureId = picture.id,
                traySlots = 4,
                board = new BoardData
                {
                    rows = 6,
                    cols = 6,
                    holes = new List<HoleData>
                    {
                        new HoleData { r = 0, c = 0, colors = new List<string> { "R" }, kind = "normal", frozen = 2 },
                        new HoleData { r = 2, c = 0, colors = new List<string> { "B" }, kind = "normal" },
                    },
                    geckos = new List<GeckoData>
                    {
                        new GeckoData
                        {
                            cells = new List<CellData> { new CellData { r = 0, c = 1 }, new CellData { r = 0, c = 2 } },
                            segs = new List<SegmentData> { new SegmentData { color = "R", value = 150, len = 2 } },
                            frozen = 1,
                            lockColor = MechanicKeys.LockGold,
                        },
                        new GeckoData
                        {
                            cells = new List<CellData> { new CellData { r = 2, c = 1 }, new CellData { r = 2, c = 2 } },
                            segs = new List<SegmentData> { new SegmentData { color = "B", value = 84, len = 2 } },
                            keyColor = MechanicKeys.LockGold,
                        },
                    },
                    objects = new List<ObjectData>
                    {
                        new ObjectData
                        {
                            type = MechanicKeys.Rock,
                            cells = new List<CellData> { new CellData { r = 4, c = 4 } },
                            n = 1,
                        },
                        new ObjectData
                        {
                            type = MechanicKeys.Spawner,
                            cells = new List<CellData> { new CellData { r = 5, c = 0 } },
                            n = 0,
                            spec = new SpawnSpec { color = "R", value = 60, len = 3 },
                        },
                    },
                },
            };

            List<string> okErrors = new List<string>();
            Assert.IsTrue(LevelValidator.CheckColorInvariant(valid, picture, okErrors), string.Join("; ", okErrors));
            Assert.IsTrue(LevelValidator.CheckStructure(valid, picture, okErrors), string.Join("; ", okErrors));

            // Lệch bất biến màu khi giá trị spawner sai (150 + 50 = 200 != 210).
            valid.board.objects[1].spec.value = 50;
            List<string> invErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckColorInvariant(valid, picture, invErrors));
            Assert.AreEqual(1, invErrors.Count);
            Assert.AreEqual("Màu R: tắc kè 200, tranh 210", invErrors[0]);
            valid.board.objects[1].spec.value = 60;

            // Khóa không có chìa cùng màu -> lỗi.
            valid.board.geckos[1].keyColor = string.Empty;
            List<string> missingKeyErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(valid, picture, missingKeyErrors));
            Assert.Greater(missingKeyErrors.Count, 0);

            // Tắc kè vừa khóa vừa mang chìa cùng màu -> lỗi.
            valid.board.geckos[0].keyColor = MechanicKeys.LockGold;
            List<string> selfKeyErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(valid, picture, selfKeyErrors));
            Assert.Greater(selfKeyErrors.Count, 0);
            valid.board.geckos[0].keyColor = string.Empty;
            valid.board.geckos[1].keyColor = MechanicKeys.LockGold;

            // Đá n = 0 và spawner len > 9 và frozen > 9 -> lỗi.
            valid.board.objects[0].n = 0;
            valid.board.objects[1].spec.len = 10;
            valid.board.holes[0].frozen = 10;
            List<string> rangeErrors = new List<string>();
            Assert.IsFalse(LevelValidator.CheckStructure(valid, picture, rangeErrors));
            Assert.GreaterOrEqual(rangeErrors.Count, 3);
        }

        [Test]
        public void MoveFinderVaGameRules_ChiConTacKeBiBang_BaoKhongConNuocDi()
        {
            BoardModel board = new BoardModel(3, 3);
            Gecko frozenGecko = board.AddGecko(0, 4, new[] { new Cell(1, 1), new Cell(1, 2) });
            board.AddHole(new Cell(1, 0), 0);

            FrozenGeckoMechanic frozen = new FrozenGeckoMechanic();
            frozen.SetFrozen(frozenGecko.Id, 1);
            board.AddMechanic(frozen);

            Assert.IsFalse(MoveFinder.HasAnyExit(board));

            PictureModel picture = BuildSmallPicture("AA", "AA");
            TrayModel tray = new TrayModel();
            Assert.AreEqual(GameOutcome.NoMoves, GameRules.Evaluate(board, picture, tray, false));
        }
    }
}
