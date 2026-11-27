using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Dữ liệu tuần tự hóa JSON của một màn chơi (GDD mục 10.3).
    /// Màu trong màn chơi lưu dưới dạng khóa ký tự của bảng màu tranh để JSON dễ đọc.
    /// </summary>
    [Serializable]
    public class LevelData
    {
        /// <summary>Mã định danh duy nhất của màn chơi.</summary>
        public string id;

        /// <summary>Mã tranh pixel sử dụng trong màn chơi (khớp <see cref="PictureData.id"/>).</summary>
        public string pictureId;

        /// <summary>Đánh dấu màn khó (☠).</summary>
        public bool hard;

        /// <summary>Danh sách mã cơ chế được giới thiệu lần đầu ở màn này.</summary>
        public List<string> introMechanics = new List<string>();

        /// <summary>Số ô khay mở sẵn khi bắt đầu màn (mặc định 5).</summary>
        public int traySlots = 5;

        /// <summary>Dữ liệu bố cục bảng tắc kè.</summary>
        public BoardData board;

        /// <summary>Giải mã <see cref="LevelData"/> từ chuỗi JSON.</summary>
        public static LevelData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Chuỗi JSON màn chơi không được rỗng.", nameof(json));
            }

            LevelData data = JsonUtility.FromJson<LevelData>(json);
            if (data == null)
            {
                throw new InvalidOperationException("Không thể giải mã LevelData từ chuỗi JSON.");
            }

            return data;
        }

        /// <summary>Chuyển <see cref="LevelData"/> sang chuỗi JSON dễ đọc.</summary>
        public string ToJson()
        {
            return JsonUtility.ToJson(this, true);
        }
    }

    /// <summary>Dữ liệu bảng tắc kè trong <see cref="LevelData"/>.</summary>
    [Serializable]
    public class BoardData
    {
        /// <summary>Số hàng của bảng (1..9).</summary>
        public int rows;

        /// <summary>Số cột của bảng (1..9).</summary>
        public int cols;

        /// <summary>Danh sách các ô tường chặn đường.</summary>
        public List<CellData> walls = new List<CellData>();

        /// <summary>Danh sách các lỗ trên bảng.</summary>
        public List<HoleData> holes = new List<HoleData>();

        /// <summary>Danh sách các tắc kè trên bảng.</summary>
        public List<GeckoData> geckos = new List<GeckoData>();
    }

    /// <summary>Tọa độ một ô (hàng r, cột c) dùng cho tuần tự hóa JSON.</summary>
    [Serializable]
    public class CellData
    {
        /// <summary>Chỉ số hàng (0 là hàng trên cùng).</summary>
        public int r;

        /// <summary>Chỉ số cột (0 là cột trái cùng).</summary>
        public int c;
    }

    /// <summary>Dữ liệu một lỗ trên bảng tắc kè.</summary>
    [Serializable]
    public class HoleData
    {
        /// <summary>Chỉ số hàng đặt lỗ.</summary>
        public int r;

        /// <summary>Chỉ số cột đặt lỗ.</summary>
        public int c;

        /// <summary>Hàng đợi khóa màu (theo bảng màu tranh) mà lỗ nhận lần lượt.</summary>
        public List<string> colors = new List<string>();

        /// <summary>Loại lỗ: "normal" (thường) hoặc "perm" (vĩnh viễn).</summary>
        public string kind = "normal";
    }

    /// <summary>Dữ liệu một tắc kè trên bảng.</summary>
    [Serializable]
    public class GeckoData
    {
        /// <summary>Chuỗi các ô thân kề 4 hướng, bắt đầu từ đầu (phần tử 0) tới đuôi.</summary>
        public List<CellData> cells = new List<CellData>();

        /// <summary>Danh sách các đoạn màu của tắc kè theo thứ tự từ đầu tới đuôi.</summary>
        public List<SegmentData> segs = new List<SegmentData>();
    }

    /// <summary>Dữ liệu một đoạn màu của tắc kè.</summary>
    [Serializable]
    public class SegmentData
    {
        /// <summary>Khóa màu trong bảng màu của tranh.</summary>
        public string color;

        /// <summary>Số pixel đoạn tắc kè này sẽ ăn trên tranh.</summary>
        public int value;

        /// <summary>Số ô thân đoạn này chiếm trên bảng.</summary>
        public int len;
    }
}
