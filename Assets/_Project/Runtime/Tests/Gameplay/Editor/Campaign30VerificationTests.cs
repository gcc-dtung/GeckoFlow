using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm chứng toàn diện bộ 30 màn chiến dịch (Phương án A) trong <see cref="LevelDatabase"/>:
    /// cấu trúc, bất biến màu, gắn cờ NEW cho đúng 9 cơ chế, mốc Hard (5, 10, 15, 20, 25, 30),
    /// và chạy mô phỏng thật <see cref="LevelPlaytester.Verify"/> (<see cref="WormSim"/> 4 ô khay, ăn từ 4 mép khung).
    /// </summary>
    public class Campaign30VerificationTests
    {
        private const string DatabaseAssetPath = "Assets/_Project/Data/Config/LevelDatabase.asset";
        private const string ManifestRelativePath = "Tools/campaign_30_manifest.json";

        [Serializable]
        private class ManifestWrapper
        {
            public List<ManifestEntry> items;
        }

        [Serializable]
        private class ManifestEntry
        {
            public string id;
            public string pictureId;
            public List<int> solutionOrder;
        }

        [Test]
        public void LevelDatabase_30CampaignLevels_ValidStructureColorBadgesAndWormSimWinnable()
        {
            LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabaseAssetPath);
            Assert.IsNotNull(db, $"Không tìm thấy LevelDatabase tại {DatabaseAssetPath}.");
            Assert.AreEqual(30, db.LevelCount, "LevelDatabase phải chứa đủ 30 màn chiến dịch (Phương án A).");

            string manifestPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ManifestRelativePath));
            Assert.IsTrue(File.Exists(manifestPath), $"Thiếu file lời giải kiểm chứng: {manifestPath}");
            string rawJson = File.ReadAllText(manifestPath);
            ManifestWrapper wrapper = JsonUtility.FromJson<ManifestWrapper>("{\"items\":" + rawJson + "}");
            Assert.IsNotNull(wrapper);
            Assert.IsNotNull(wrapper.items);
            Assert.AreEqual(30, wrapper.items.Count, "Manifest phải chứa đủ 30 lời giải.");

            List<LevelData> allLevels = new List<LevelData>(30);
            List<string> errors = new List<string>();
            HashSet<int> expectedHardLevels = new HashSet<int> { 5, 10, 15, 20, 25, 30 };
            HashSet<int> expectedNewLevels = new HashSet<int> { 3, 6, 8, 11, 13, 16, 19, 21, 26 };

            for (int i = 0; i < 30; i++)
            {
                int lvNum = i + 1;
                LevelData level = db.GetLevel(i);
                Assert.IsNotNull(level, $"Level #{lvNum} bị null.");
                allLevels.Add(level);

                Assert.AreEqual(expectedHardLevels.Contains(lvNum), level.hard, $"Màn {lvNum} ({level.id}) sai cờ hard.");

                PictureData pic = db.GetPicture(level.pictureId);
                Assert.IsNotNull(pic, $"Màn {lvNum} ({level.id}) thiếu tranh '{level.pictureId}' trong LevelDatabase.");

                errors.Clear();
                bool structOk = LevelValidator.CheckStructure(level, pic, errors);
                Assert.IsTrue(structOk, $"Màn {lvNum} ({level.id}) lỗi CheckStructure:\n{string.Join("\n", errors)}");

                errors.Clear();
                bool colorOk = LevelValidator.CheckColorInvariant(level, pic, errors);
                Assert.IsTrue(colorOk, $"Màn {lvNum} ({level.id}) lỗi CheckColorInvariant:\n{string.Join("\n", errors)}");

                // Mọi phase cùng cỡ, bảng <= 8x8, tối đa 3 loại cơ chế trên cả màn.
                for (int p = 0; p < level.PhaseCount; p++)
                {
                    BoardData pb = level.GetPhaseBoard(p);
                    Assert.AreEqual(level.board.rows, pb.rows, $"Màn {lvNum} phase {p + 1} khác số hàng.");
                    Assert.AreEqual(level.board.cols, pb.cols, $"Màn {lvNum} phase {p + 1} khác số cột.");
                    Assert.LessOrEqual(pb.cols, 8, $"Màn {lvNum} phase {p + 1} quá 8 cột.");
                    Assert.LessOrEqual(pb.rows, 8, $"Màn {lvNum} phase {p + 1} quá 8 hàng.");
                }

                HashSet<string> mechanics = new HashSet<string>();
                LevelSelectRules.CollectLevelMechanics(level, mechanics);
                Assert.LessOrEqual(mechanics.Count, 3, $"Màn {lvNum} ({level.id}) có {mechanics.Count} loại cơ chế: {string.Join(", ", mechanics)}.");

                ManifestEntry entry = wrapper.items[i];
                Assert.AreEqual(level.id, entry.id, $"Manifest lệch id ở màn {lvNum}.");

                VerifyResult verify = LevelPlaytester.Verify(level, pic, entry.solutionOrder);
                Assert.IsTrue(
                    verify.Won,
                    $"Màn {lvNum} ({level.id}, pic={level.pictureId}) KHÔNG thắng khi chạy WormSim thật: {verify.FailureReason} (outcome={verify.Outcome}, peakTray={verify.PeakTrayUsed}, moves={verify.Moves})");
            }

            bool[] newFlags = LevelSelectRules.ComputeNewMechanicFlags(allLevels);
            Assert.AreEqual(30, newFlags.Length);
            for (int i = 0; i < 30; i++)
            {
                int lvNum = i + 1;
                Assert.AreEqual(
                    expectedNewLevels.Contains(lvNum),
                    newFlags[i],
                    $"Màn {lvNum} ({allLevels[i].id}) có nhãn NEW không khớp lịch mở 9 cơ chế.");
            }
        }
    }
}
