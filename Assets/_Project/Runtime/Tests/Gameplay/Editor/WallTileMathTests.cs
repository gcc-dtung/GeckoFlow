using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SnackyGo.Features.Gameplay.Tests
{
    /// <summary>
    /// EditMode: kiểm thử toán học bộ gạch tường (<see cref="WallTileMath"/>) và tra cứu <see cref="WallTileSet"/>.
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class WallTileMathTests
    {
        // 15 chữ ký hình học mẫu ứng với 15 lớp tương đương theo phép xoay 90° của tập 47 mask canonical.
        // Lưu ý: tên prefab gốc không suy trực tiếp hướng; mỗi chữ ký dưới đây là một đại diện chuẩn hóa theo hình học.
        private static readonly int[] FifteenPrototypeSignatures =
        {
            // 0 cạnh tường (4 cạnh hở, 0 fillet) — TileFace0000Corner____
            WallTileMath.Signature(true, true, true, true, false, false, false, false),
            // 1 cạnh tường (3 cạnh hở, 0 fillet) — TileFace0010Corner____
            WallTileMath.Signature(false, true, true, true, false, false, false, false),
            // 2 cạnh tường đối nhau (2 cạnh hở đối nhau, 0 fillet) — TileFace1010Corner____
            WallTileMath.Signature(false, true, false, true, false, false, false, false),
            // 2 cạnh tường kề nhau, 0 fillet — TileFace0011Corner__1_
            WallTileMath.Signature(false, false, true, true, false, false, false, false),
            // 2 cạnh tường kề nhau, 1 fillet — TileFace0110Corner_0__
            WallTileMath.Signature(false, false, true, true, true, false, false, false),
            // 3 cạnh tường, 0 fillet — TileFace0111Corner_11_
            WallTileMath.Signature(false, false, false, true, false, false, false, false),
            // 3 cạnh tường, 1 fillet góc đầu (NE) — TileFace0111Corner_01_
            WallTileMath.Signature(false, false, false, true, true, false, false, false),
            // 3 cạnh tường, 1 fillet góc sau (SE) — TileFace1011Corner__10
            WallTileMath.Signature(false, false, false, true, false, true, false, false),
            // 3 cạnh tường, 2 fillet (NE, SE) — TileFace1110Corner00__
            WallTileMath.Signature(false, false, false, true, true, true, false, false),
            // 4 cạnh tường, 0 fillet — TileFace1111Corner1111
            WallTileMath.Signature(false, false, false, false, false, false, false, false),
            // 4 cạnh tường, 1 fillet — TileFace1111Corner1110
            WallTileMath.Signature(false, false, false, false, true, false, false, false),
            // 4 cạnh tường, 2 fillet kề nhau — TileFace1111Corner0110
            WallTileMath.Signature(false, false, false, false, true, true, false, false),
            // 4 cạnh tường, 2 fillet đối nhau — TileFace1111Corner1010
            WallTileMath.Signature(false, false, false, false, true, false, true, false),
            // 4 cạnh tường, 3 fillet — TileFace1111Corner0010
            WallTileMath.Signature(false, false, false, false, true, true, true, false),
            // 4 cạnh tường, 4 fillet — TileFace1111Corner0000
            WallTileMath.Signature(false, false, false, false, true, true, true, true),
        };

        [Test]
        public void Canonicalize_XoaBitCheoKhiThieuCanhKe_VaGiuKhiDuHaiCanhKe()
        {
            // Không có cạnh tường nào: mọi bit chéo đều bị xóa.
            int onlyDiags = WallTileMath.BitNE | WallTileMath.BitSE | WallTileMath.BitSW | WallTileMath.BitNW;
            Assert.AreEqual(0, WallTileMath.Canonicalize(onlyDiags));

            // Chỉ có cạnh N: NE và NW đều thiếu cạnh kề thứ hai nên bị xóa.
            int nWithDiags = WallTileMath.BitN | WallTileMath.BitNE | WallTileMath.BitNW;
            Assert.AreEqual(WallTileMath.BitN, WallTileMath.Canonicalize(nWithDiags));

            // Có N và E: chỉ giữ bit NE, xóa SE / SW / NW.
            int neCorner = WallTileMath.BitN | WallTileMath.BitE | onlyDiags;
            Assert.AreEqual(WallTileMath.BitN | WallTileMath.BitE | WallTileMath.BitNE, WallTileMath.Canonicalize(neCorner));

            // Đủ 4 cạnh: giữ nguyên mọi bit chéo.
            int fullWithSomeDiags = WallTileMath.BitN | WallTileMath.BitE | WallTileMath.BitS | WallTileMath.BitW
                | WallTileMath.BitNE | WallTileMath.BitSW;
            Assert.AreEqual(fullWithSomeDiags, WallTileMath.Canonicalize(fullWithSomeDiags));

            // Tính lũy đẳng trên toàn bộ 256 giá trị.
            for (int mask = 0; mask < 256; mask++)
            {
                int canonical = WallTileMath.Canonicalize(mask);
                Assert.AreEqual(canonical, WallTileMath.Canonicalize(canonical));
            }
        }

        [Test]
        public void Canonicalize_ToanBo256Mask_TaoRaDung47GiaTriCanonical()
        {
            HashSet<int> canonicalSet = new HashSet<int>();
            for (int mask = 0; mask < 256; mask++)
            {
                canonicalSet.Add(WallTileMath.Canonicalize(mask));
            }

            Assert.AreEqual(47, canonicalSet.Count);
        }

        [Test]
        public void Expected_CacMaskTieuBieu_TraVeOpenVaFilletDung()
        {
            // Ô tường cô lập: 4 cạnh đều hở, không có miếng lượn.
            Assert.AreEqual(
                WallTileMath.Signature(true, true, true, true, false, false, false, false),
                WallTileMath.Expected(0));

            // Ô tường bị bao kín 8 phía: không cạnh nào hở, không miếng lượn.
            Assert.AreEqual(0, WallTileMath.Expected(WallTileMath.FullMask));

            // N và E là tường, ô chéo NE hở: cạnh S, W hở và góc NE có fillet.
            Assert.AreEqual(
                WallTileMath.Signature(false, false, true, true, true, false, false, false),
                WallTileMath.Expected(WallTileMath.BitN | WallTileMath.BitE));

            // N, E và NE đều là tường: cạnh S, W hở, không có fillet.
            Assert.AreEqual(
                WallTileMath.Signature(false, false, true, true, false, false, false, false),
                WallTileMath.Expected(WallTileMath.BitN | WallTileMath.BitE | WallTileMath.BitNE));

            // 4 cạnh tường, 4 góc chéo hở: không cạnh nào hở, cả 4 góc đều có fillet.
            int fourFacesOnly = WallTileMath.BitN | WallTileMath.BitE | WallTileMath.BitS | WallTileMath.BitW;
            Assert.AreEqual(
                WallTileMath.Signature(false, false, false, false, true, true, true, true),
                WallTileMath.Expected(fourFacesOnly));

            // Expected bất biến qua phép Canonicalize trên mọi mask 0..255.
            for (int mask = 0; mask < 256; mask++)
            {
                Assert.AreEqual(
                    WallTileMath.Expected(WallTileMath.Canonicalize(mask)),
                    WallTileMath.Expected(mask));
            }
        }

        [Test]
        public void RotateCW_XoayDungHuongVaBonLanVeGoc()
        {
            // Cạnh hở xoay theo chiều kim đồng hồ: N → E → S → W → N.
            Assert.AreEqual(WallTileMath.BitE, WallTileMath.RotateCW(WallTileMath.BitN, 1));
            Assert.AreEqual(WallTileMath.BitS, WallTileMath.RotateCW(WallTileMath.BitN, 2));
            Assert.AreEqual(WallTileMath.BitW, WallTileMath.RotateCW(WallTileMath.BitN, 3));
            Assert.AreEqual(WallTileMath.BitN, WallTileMath.RotateCW(WallTileMath.BitN, 4));

            // Góc fillet xoay theo chiều kim đồng hồ: NE → SE → SW → NW → NE.
            Assert.AreEqual(WallTileMath.BitSE, WallTileMath.RotateCW(WallTileMath.BitNE, 1));
            Assert.AreEqual(WallTileMath.BitSW, WallTileMath.RotateCW(WallTileMath.BitNE, 2));
            Assert.AreEqual(WallTileMath.BitNW, WallTileMath.RotateCW(WallTileMath.BitNE, 3));
            Assert.AreEqual(WallTileMath.BitNE, WallTileMath.RotateCW(WallTileMath.BitNE, 4));

            // Số góc âm xoay ngược chiều kim đồng hồ.
            Assert.AreEqual(WallTileMath.BitW, WallTileMath.RotateCW(WallTileMath.BitN, -1));
            Assert.AreEqual(WallTileMath.BitNW, WallTileMath.RotateCW(WallTileMath.BitNE, -1));

            // Mọi chữ ký 8 bit xoay 4 lần đều trở về chính nó.
            for (int sig = 0; sig < 256; sig++)
            {
                Assert.AreEqual(sig, WallTileMath.RotateCW(sig, 4));

                int stepped = sig;
                for (int step = 0; step < 4; step++)
                {
                    stepped = WallTileMath.RotateCW(stepped, 1);
                }

                Assert.AreEqual(sig, stepped);
            }
        }

        [Test]
        public void All47CanonicalMasks_DeuKhopVoiTap15ChuKyMau()
        {
            // Kiểm tra 15 chữ ký mẫu độc lập từng đôi một dưới phép xoay 90°.
            for (int i = 0; i < FifteenPrototypeSignatures.Length; i++)
            {
                for (int j = i + 1; j < FifteenPrototypeSignatures.Length; j++)
                {
                    for (int q = 0; q < 4; q++)
                    {
                        Assert.AreNotEqual(
                            FifteenPrototypeSignatures[i],
                            WallTileMath.RotateCW(FifteenPrototypeSignatures[j], q),
                            $"Hai chữ ký mẫu {i} và {j} bị trùng sau khi xoay {q * 90}°.");
                    }
                }
            }

            // Thu đúng 47 mask canonical và kiểm tra mỗi mask đều khớp được ít nhất 1 trong 15 chữ ký mẫu.
            HashSet<int> canonicalMasks = new HashSet<int>();
            for (int mask = 0; mask < 256; mask++)
            {
                canonicalMasks.Add(WallTileMath.Canonicalize(mask));
            }

            Assert.AreEqual(47, canonicalMasks.Count);

            bool[] prototypeUsed = new bool[FifteenPrototypeSignatures.Length];
            foreach (int canonical in canonicalMasks)
            {
                int expected = WallTileMath.Expected(canonical);
                int matchedPrototype = -1;

                for (int p = 0; p < FifteenPrototypeSignatures.Length; p++)
                {
                    for (int q = 0; q < 4; q++)
                    {
                        if (WallTileMath.RotateCW(FifteenPrototypeSignatures[p], q) == expected)
                        {
                            matchedPrototype = p;
                            break;
                        }
                    }

                    if (matchedPrototype >= 0)
                    {
                        break;
                    }
                }

                Assert.GreaterOrEqual(
                    matchedPrototype,
                    0,
                    $"Mask canonical {canonical} ({WallTileMath.FormatSignature(expected)}) không khớp chữ ký mẫu nào.");
                prototypeUsed[matchedPrototype] = true;
            }

            // Mọi chữ ký mẫu trong 15 mẫu đều được dùng ít nhất 1 lần.
            for (int p = 0; p < prototypeUsed.Length; p++)
            {
                Assert.IsTrue(prototypeUsed[p], $"Chữ ký mẫu số {p} không được dùng bởi bất kỳ mask nào.");
            }
        }

        [Test]
        public void WallTileSet_TryGet_ChuanHoaMaskVaTraVeDungMeshXoay()
        {
            WallTileSet tileSet = ScriptableObject.CreateInstance<WallTileSet>();
            Mesh dummyMesh = new Mesh();
            try
            {
                byte[] indices = new byte[WallTileSet.MaskTableSize];
                byte[] turns = new byte[WallTileSet.MaskTableSize];
                for (int i = 0; i < WallTileSet.MaskTableSize; i++)
                {
                    indices[i] = WallTileSet.MissingMeshIndex;
                }

                // Mask canonical = BitN (không giữ các bit chéo thừa).
                indices[WallTileMath.BitN] = 0;
                turns[WallTileMath.BitN] = 2;

                tileSet.SetBakedData(new[] { dummyMesh }, indices, turns);

                // Truyền mask chưa canonical (BitN | BitNE | BitSW) vẫn tra đúng mục BitN.
                int nonCanonical = WallTileMath.BitN | WallTileMath.BitNE | WallTileMath.BitSW;
                Assert.IsTrue(tileSet.TryGet(nonCanonical, out Mesh resolvedMesh, out Quaternion rotation));
                Assert.AreSame(dummyMesh, resolvedMesh);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, 180f, 0f), rotation), 0.01f);

                // Mục có chỉ mục 255 trả về false.
                Assert.IsFalse(tileSet.TryGet(0, out Mesh missingMesh, out _));
                Assert.IsNull(missingMesh);
            }
            finally
            {
                Object.DestroyImmediate(dummyMesh);
                Object.DestroyImmediate(tileSet);
            }
        }
    }
}
