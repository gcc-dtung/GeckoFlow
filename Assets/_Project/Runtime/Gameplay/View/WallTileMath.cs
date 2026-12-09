using System;
using System.Text;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Toán học thuần cho bộ gạch tường TileFace (không phụ thuộc UnityEngine).
    /// Quy ước hướng trên mặt phẳng XZ: N = +Z (r - 1), E = +X (c + 1), S = -Z (r + 1), W = -X (c - 1).
    /// Mask 8 bit: bit 0..3 lần lượt là N, E, S, W; bit 4..7 lần lượt là NE, SE, SW, NW.
    /// </summary>
    public static class WallTileMath
    {
        /// <summary>Bit ô kề phía Bắc (r - 1, c) hướng +Z.</summary>
        public const int BitN = 1 << 0;

        /// <summary>Bit ô kề phía Đông (r, c + 1) hướng +X.</summary>
        public const int BitE = 1 << 1;

        /// <summary>Bit ô kề phía Nam (r + 1, c) hướng -Z.</summary>
        public const int BitS = 1 << 2;

        /// <summary>Bit ô kề phía Tây (r, c - 1) hướng -X.</summary>
        public const int BitW = 1 << 3;

        /// <summary>Bit ô chéo Đông-Bắc (r - 1, c + 1).</summary>
        public const int BitNE = 1 << 4;

        /// <summary>Bit ô chéo Đông-Nam (r + 1, c + 1).</summary>
        public const int BitSE = 1 << 5;

        /// <summary>Bit ô chéo Tây-Nam (r + 1, c - 1).</summary>
        public const int BitSW = 1 << 6;

        /// <summary>Bit ô chéo Tây-Bắc (r - 1, c - 1).</summary>
        public const int BitNW = 1 << 7;

        /// <summary>Mask đủ cả 8 ô xung quanh đều là tường (0xFF = 255).</summary>
        public const int FullMask = 0xFF;

        private const int NibbleMask = 0x0F;

        /// <summary>
        /// Ghép 8 cờ hàng xóm (tường / ngoài bảng) thành mask 8 bit.
        /// </summary>
        public static int BuildMask(
            bool n,
            bool e,
            bool s,
            bool w,
            bool ne,
            bool se,
            bool sw,
            bool nw)
        {
            int mask = 0;
            if (n)
            {
                mask |= BitN;
            }

            if (e)
            {
                mask |= BitE;
            }

            if (s)
            {
                mask |= BitS;
            }

            if (w)
            {
                mask |= BitW;
            }

            if (ne)
            {
                mask |= BitNE;
            }

            if (se)
            {
                mask |= BitSE;
            }

            if (sw)
            {
                mask |= BitSW;
            }

            if (nw)
            {
                mask |= BitNW;
            }

            return mask;
        }

        /// <summary>
        /// Chuẩn hóa mask 8 bit: xóa bit chéo nếu một trong hai cạnh kề góc đó không phải tường
        /// (góc chéo không ảnh hưởng hình dạng gạch tường). Tập kết quả có đúng 47 giá trị.
        /// </summary>
        public static int Canonicalize(int mask)
        {
            int faces = mask & NibbleMask;
            int result = faces;

            if ((faces & (BitN | BitE)) == (BitN | BitE))
            {
                result |= mask & BitNE;
            }

            if ((faces & (BitE | BitS)) == (BitE | BitS))
            {
                result |= mask & BitSE;
            }

            if ((faces & (BitS | BitW)) == (BitS | BitW))
            {
                result |= mask & BitSW;
            }

            if ((faces & (BitW | BitN)) == (BitW | BitN))
            {
                result |= mask & BitNW;
            }

            return result;
        }

        /// <summary>
        /// Mã hóa chữ ký hình học 8 bit từ 4 cờ cạnh hở (N, E, S, W) và 4 cờ miếng lượn góc lõm (NE, SE, SW, NW).
        /// </summary>
        public static int Signature(
            bool openN,
            bool openE,
            bool openS,
            bool openW,
            bool filletNE,
            bool filletSE,
            bool filletSW,
            bool filletNW)
        {
            int sig = 0;
            if (openN)
            {
                sig |= BitN;
            }

            if (openE)
            {
                sig |= BitE;
            }

            if (openS)
            {
                sig |= BitS;
            }

            if (openW)
            {
                sig |= BitW;
            }

            if (filletNE)
            {
                sig |= BitNE;
            }

            if (filletSE)
            {
                sig |= BitSE;
            }

            if (filletSW)
            {
                sig |= BitSW;
            }

            if (filletNW)
            {
                sig |= BitNW;
            }

            return sig;
        }

        /// <summary>
        /// Mã hóa chữ ký hình học 8 bit từ mảng 4 cạnh hở (0:N, 1:E, 2:S, 3:W)
        /// và mảng 4 miếng lượn góc lõm (0:NE, 1:SE, 2:SW, 3:NW).
        /// </summary>
        /// <exception cref="ArgumentException">Ném ra khi mảng rỗng hoặc ít hơn 4 phần tử.</exception>
        public static int Signature(bool[] open4, bool[] fillet4)
        {
            if (open4 == null || open4.Length < 4)
            {
                throw new ArgumentException("Mảng open4 phải có ít nhất 4 phần tử.", nameof(open4));
            }

            if (fillet4 == null || fillet4.Length < 4)
            {
                throw new ArgumentException("Mảng fillet4 phải có ít nhất 4 phần tử.", nameof(fillet4));
            }

            return Signature(
                open4[0],
                open4[1],
                open4[2],
                open4[3],
                fillet4[0],
                fillet4[1],
                fillet4[2],
                fillet4[3]);
        }

        /// <summary>
        /// Tính chữ ký hình học kỳ vọng (cạnh hở và miếng lượn góc lõm) cho một mask hàng xóm 8 bit.
        /// Cạnh d hở khi ô kề d không phải tường; góc k có miếng lượn khi cả 2 cạnh kề là tường nhưng ô chéo không phải tường.
        /// </summary>
        public static int Expected(int mask)
        {
            bool faceN = (mask & BitN) != 0;
            bool faceE = (mask & BitE) != 0;
            bool faceS = (mask & BitS) != 0;
            bool faceW = (mask & BitW) != 0;

            bool diagNE = (mask & BitNE) != 0;
            bool diagSE = (mask & BitSE) != 0;
            bool diagSW = (mask & BitSW) != 0;
            bool diagNW = (mask & BitNW) != 0;

            return Signature(
                !faceN,
                !faceE,
                !faceS,
                !faceW,
                faceN && faceE && !diagNE,
                faceE && faceS && !diagSE,
                faceS && faceW && !diagSW,
                faceW && faceN && !diagNW);
        }

        /// <summary>
        /// Xoay chữ ký hình học theo chiều kim đồng hồ nhìn từ trên xuống (+Y nhìn xuống -Y),
        /// tương ứng <c>Quaternion.Euler(0, 90 * quarterTurns, 0)</c> (biến +Z thành +X):
        /// N → E → S → W và NE → SE → SW → NW.
        /// </summary>
        public static int RotateCW(int signature, int quarterTurns)
        {
            int q = ((quarterTurns % 4) + 4) % 4;
            int open = signature & NibbleMask;
            int fillet = (signature >> 4) & NibbleMask;

            if (q == 0)
            {
                return open | (fillet << 4);
            }

            int rotatedOpen = ((open << q) | (open >> (4 - q))) & NibbleMask;
            int rotatedFillet = ((fillet << q) | (fillet >> (4 - q))) & NibbleMask;
            return rotatedOpen | (rotatedFillet << 4);
        }

        /// <summary>
        /// Định dạng chữ ký hình học thành chuỗi dễ đọc để ghi log khi bake.
        /// </summary>
        public static string FormatSignature(int signature)
        {
            StringBuilder sb = new StringBuilder(32);
            sb.Append("open=[");
            if ((signature & BitN) != 0)
            {
                sb.Append('N');
            }

            if ((signature & BitE) != 0)
            {
                sb.Append('E');
            }

            if ((signature & BitS) != 0)
            {
                sb.Append('S');
            }

            if ((signature & BitW) != 0)
            {
                sb.Append('W');
            }

            sb.Append("] fillet=[");
            bool anyFillet = false;
            AppendCorner(sb, (signature & BitNE) != 0, "NE", ref anyFillet);
            AppendCorner(sb, (signature & BitSE) != 0, "SE", ref anyFillet);
            AppendCorner(sb, (signature & BitSW) != 0, "SW", ref anyFillet);
            AppendCorner(sb, (signature & BitNW) != 0, "NW", ref anyFillet);
            sb.Append(']');
            return sb.ToString();
        }

        private static void AppendCorner(StringBuilder sb, bool present, string label, ref bool any)
        {
            if (!present)
            {
                return;
            }

            if (any)
            {
                sb.Append(',');
            }

            sb.Append(label);
            any = true;
        }
    }
}
