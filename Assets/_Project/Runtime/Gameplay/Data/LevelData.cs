using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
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

        /// <summary>Số ô khay mở sẵn khi bắt đầu màn (mặc định 4, tối đa <see cref="TrayModel.MaxSlots"/>).</summary>
        public int traySlots = 4;

        /// <summary>Danh sách bước hướng dẫn (tutorial) chạy trong màn; rỗng = không chạy tutorial.</summary>
        public List<TutorialStepData> tutorial = new List<TutorialStepData>();

        /// <summary>Dữ liệu bố cục bảng tắc kè.</summary>
        public BoardData board;

        /// <summary>Các phase sau của màn (phase 2, 3), cùng rows x cols với <see cref="board"/>; rỗng = màn 1 phase.</summary>
        public List<BoardData> phases = new List<BoardData>();

        /// <summary>Tổng số phase của màn (phase 1 = <see cref="board"/>).</summary>
        public int PhaseCount => 1 + (phases?.Count ?? 0);

        /// <summary>Lấy bảng của phase <paramref name="index"/> (0 = <see cref="board"/>, k = <c>phases[k-1]</c>).</summary>
        public BoardData GetPhaseBoard(int index)
        {
            return index <= 0 ? board : phases[index - 1];
        }

        /// <summary>
        /// Bản sao nông của màn với <see cref="board"/> là bảng phase <paramref name="index"/> và không còn phase phụ,
        /// để code đọc <c>level.board</c> chạy được cho từng phase.
        /// </summary>
        public LevelData ForPhase(int index)
        {
            LevelData copy = (LevelData)MemberwiseClone();
            copy.board = GetPhaseBoard(index);
            copy.phases = new List<BoardData>();
            return copy;
        }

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

    /// <summary>
    /// Hằng số tên loại vật thể và màu khóa/chìa dùng chung cho dữ liệu màn chơi, validator và cơ chế.
    /// </summary>
    public static class MechanicKeys
    {
        /// <summary>Loại vật thể: đá có số (1×1, vỡ khi đếm lượt về 0).</summary>
        public const string Rock = "rock";

        /// <summary>Loại vật thể: lỗ nhả tắc kè (1×1, nhả tắc kè mới khi đếm lượt về 0 và đủ chỗ trống).</summary>
        public const string Spawner = "spawner";

        /// <summary>Mã cơ chế giới thiệu: tắc kè giấu màu (thân trắng + số lượt N).</summary>
        public const string HiddenColor = "hidden_color";

        /// <summary>Mã cơ chế giới thiệu: tắc kè lồng nhau (lớp ngoài vào lỗ thì lộ lớp bên trong tại chỗ).</summary>
        public const string Nested = "nested";

        /// <summary>Mã cơ chế giới thiệu: sàn màu (ô sàn chỉ cho đoạn đầu mút cùng màu đi vào).</summary>
        public const string ColorFloor = "color_floor";

        /// <summary>Mã cơ chế giới thiệu: tắc kè dính nối đuôi (nhiều đoạn khác màu).</summary>
        public const string Linked = "linked";

        /// <summary>Màu khóa/chìa: vàng.</summary>
        public const string LockGold = "gold";

        /// <summary>Màu khóa/chìa: bạc.</summary>
        public const string LockSilver = "silver";

        /// <summary>Màu khóa/chìa: đồng.</summary>
        public const string LockBronze = "bronze";

        /// <summary>Danh sách các màu khóa/chìa hợp lệ.</summary>
        public static readonly string[] LockColors =
        {
            LockGold,
            LockSilver,
            LockBronze,
        };

        /// <summary>Kiểm tra <paramref name="color"/> có thuộc danh sách màu khóa/chìa hợp lệ hay không.</summary>
        public static bool IsValidLockColor(string color)
        {
            if (string.IsNullOrEmpty(color))
            {
                return false;
            }

            for (int i = 0; i < LockColors.Length; i++)
            {
                if (LockColors[i] == color)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Kiểm tra <paramref name="type"/> có phải là loại vật thể bảng hợp lệ hay không.</summary>
        public static bool IsValidObjectType(string type)
        {
            return type == Rock || type == Spawner;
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

        /// <summary>Danh sách các vật thể cơ chế trên bảng (đá có số, lỗ nhả tắc kè…).</summary>
        public List<ObjectData> objects = new List<ObjectData>();

        /// <summary>Danh sách các ô sàn màu trên bảng (GDD mục 5.2).</summary>
        public List<FloorData> floors = new List<FloorData>();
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

        /// <summary>Số lượt băng phủ lỗ (0 = không đóng băng).</summary>
        public int frozen;
    }

    /// <summary>Dữ liệu một tắc kè trên bảng.</summary>
    [Serializable]
    public class GeckoData
    {
        /// <summary>Chuỗi các ô thân kề 4 hướng, bắt đầu từ đầu (phần tử 0) tới đuôi.</summary>
        public List<CellData> cells = new List<CellData>();

        /// <summary>Danh sách các đoạn màu của tắc kè theo thứ tự từ đầu tới đuôi.</summary>
        public List<SegmentData> segs = new List<SegmentData>();

        /// <summary>Số lượt đóng băng của tắc kè (0 = không đóng băng).</summary>
        public int frozen;

        /// <summary>Màu khóa xích trên tắc kè ("gold" | "silver" | "bronze", rỗng = không khóa).</summary>
        public string lockColor = "";

        /// <summary>Màu chìa mà tắc kè mang theo ("gold" | "silver" | "bronze", rỗng = không mang chìa).</summary>
        public string keyColor = "";

        /// <summary>Số lượt giấu màu của tắc kè (0 = không giấu màu; kéo được nhưng chưa vào lỗ được).</summary>
        public int hidden;

        /// <summary>Danh sách các lớp màu bên trong của tắc kè lồng nhau, sắp xếp từ ngoài vào trong.</summary>
        public List<InnerLayerData> inner = new List<InnerLayerData>();
    }

    /// <summary>Dữ liệu một lớp màu bên trong của tắc kè lồng nhau (GDD mục 5.2).</summary>
    [Serializable]
    public class InnerLayerData
    {
        /// <summary>Khóa màu trong bảng màu của tranh.</summary>
        public string color;

        /// <summary>Số pixel lớp bên trong này sẽ ăn trên tranh.</summary>
        public int value;
    }

    /// <summary>Dữ liệu một ô sàn màu trên bảng tắc kè (GDD mục 5.2).</summary>
    [Serializable]
    public class FloorData
    {
        /// <summary>Chỉ số hàng đặt ô sàn màu.</summary>
        public int r;

        /// <summary>Chỉ số cột đặt ô sàn màu.</summary>
        public int c;

        /// <summary>Khóa màu trong bảng màu của tranh mà ô sàn cho phép đầu mút đi vào.</summary>
        public string color;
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

    /// <summary>Dữ liệu một vật thể cơ chế đặt trên bảng tắc kè (đá có số, lỗ nhả tắc kè…).</summary>
    [Serializable]
    public class ObjectData
    {
        /// <summary>Loại vật thể (<see cref="MechanicKeys.Rock"/> hoặc <see cref="MechanicKeys.Spawner"/>).</summary>
        public string type;

        /// <summary>Danh sách các ô mà vật thể chiếm trên bảng (hiện đá và lỗ nhả đều chiếm 1 ô).</summary>
        public List<CellData> cells = new List<CellData>();

        /// <summary>Số lượt đếm ngược của vật thể.</summary>
        public int n;

        /// <summary>Thông số tắc kè sẽ được nhả ra (chỉ dùng cho <see cref="MechanicKeys.Spawner"/>).</summary>
        public SpawnSpec spec;
    }

    /// <summary>Thông số tắc kè sẽ sinh ra từ một lỗ nhả tắc kè (<see cref="MechanicKeys.Spawner"/>).</summary>
    [Serializable]
    public class SpawnSpec
    {
        /// <summary>Khóa màu trong bảng màu của tranh.</summary>
        public string color;

        /// <summary>Số pixel tắc kè mới sẽ ăn trên tranh.</summary>
        public int value;

        /// <summary>Số ô thân của tắc kè mới khi bò ra bảng.</summary>
        public int len;
    }

    /// <summary>Hằng số tên loại bước tutorial hợp lệ trong <see cref="TutorialStepData.kind"/>.</summary>
    public static class TutorialStepKinds
    {
        /// <summary>Hướng dẫn kéo một tắc kè cụ thể vào lỗ cùng màu.</summary>
        public const string Drag = "drag";

        /// <summary>Chờ tắc kè trên khay bò lên tranh ăn xong và quay về khay (hoặc ô khay trống).</summary>
        public const string WaitEat = "wait_eat";

        /// <summary>Hiển thị câu hướng dẫn (+ highlight màu nếu có), chờ chạm màn hình hoặc hết thời lượng.</summary>
        public const string Info = "info";

        /// <summary>Kiểm tra <paramref name="kind"/> có thuộc 3 loại bước tutorial hợp lệ hay không.</summary>
        public static bool IsValid(string kind)
        {
            return kind == Drag || kind == WaitEat || kind == Info;
        }
    }

    /// <summary>Dữ liệu tuần tự hóa JSON của một bước tutorial trong <see cref="LevelData.tutorial"/>.</summary>
    [Serializable]
    public class TutorialStepData
    {
        /// <summary>Loại bước: "drag" | "wait_eat" | "info".</summary>
        public string kind;

        /// <summary>Chỉ số tắc kè trong <see cref="BoardData.geckos"/> (chỉ dùng cho bước "drag").</summary>
        public int gecko;

        /// <summary>Câu hướng dẫn hiển thị trên bảng <c>TutorialView</c>.</summary>
        public string message;

        /// <summary>Khóa màu trong bảng màu tranh để làm sáng các pixel đang lộ; rỗng = không làm sáng.</summary>
        public string highlightColor;

        /// <summary>Thời lượng tự chuyển bước cho "info" (giây); 0 = chờ người chơi chạm màn hình.</summary>
        public float duration;
    }
}
