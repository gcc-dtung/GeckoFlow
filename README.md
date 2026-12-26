# SnackyGo 🐍🎨 — Snake & Pixel Art Puzzle

**Thời gian phát triển:** 11/2026 – nay

**Vai trò:** Unity Developer

---

## 🎬 Video demo

<!-- VIDEO: mở README trên GitHub ở chế độ Edit, kéo thả file .mp4 vào đây.
     GitHub tự sinh link https://github.com/user-attachments/assets/...
     Để link đứng riêng một dòng (có dòng trống trên và dưới), rồi xóa dòng "Video sẽ được cập nhật sau". -->

_Video sẽ được cập nhật sau._

## 📸 Ảnh chụp màn hình

<p align="center">
  <img src="Docs/Screenshots/home.jpg" alt="Màn hình Home" width="19%" />
  <img src="Docs/Screenshots/gameplay.jpg" alt="Màn chơi" width="19%" />
  <img src="Docs/Screenshots/win.jpg" alt="Popup thắng" width="19%" />
  <img src="Docs/Screenshots/shop.jpg" alt="Shop" width="19%" />
  <img src="Docs/Screenshots/leaderboard.jpg" alt="Bảng xếp hạng" width="19%" />
</p>

---

## 📋 Mục lục

- [Video demo và ảnh chụp](#-video-demo)
- [Tổng quan](#tổng-quan)
- [Luật chơi](#luật-chơi)
- [Tính năng nổi bật](#tính-năng-nổi-bật)
- [Công nghệ sử dụng](#công-nghệ-sử-dụng)
- [Kiến trúc](#kiến-trúc)
- [Cấu trúc thư mục](#cấu-trúc-thư-mục)
- [Công cụ Editor](#công-cụ-editor)
- [Cài đặt và chạy dự án](#cài-đặt-và-chạy-dự-án)
- [Kiểm thử](#kiểm-thử)
- [Giới hạn đã biết](#giới-hạn-đã-biết)
- [Nguồn tài nguyên và ghi công](#nguồn-tài-nguyên-và-ghi-công)

---

## Tổng quan

**SnackyGo** là game giải đố mobile màn hình dọc, phong cách **2.5D**. Người chơi kéo những chú rắn qua bảng để đưa chúng vào lỗ cùng màu. Rắn vào lỗ sẽ lên khay, bò quanh bức tranh pixel và ăn các pixel cùng màu với mình. Ăn sạch bức tranh là thắng.

Đây là **dự án cá nhân để học tập và làm portfolio**, không phát hành thương mại. Dự án gồm gameplay, meta game (tim, coin, shop, xếp hạng, đội, album), bộ công cụ dựng màn riêng và unit test. **IAP và quảng cáo là bản giả lập** (xem [Giới hạn đã biết](#giới-hạn-đã-biết)).

---

## Luật chơi

Màn hình chia 3 vùng: **tranh pixel** (trên), **khay 4 ô** (giữa) và **bảng rắn** (dưới).

1. Kéo **đầu hoặc đuôi** rắn qua các ô trống tới lỗ cùng màu.
2. Rắn vào lỗ sẽ chiếm một ô khay. Con số trên rắn là số pixel nó cần ăn.
3. Rắn trên khay tự bò ra ăn các pixel cùng màu **đang lộ**, từ mép tranh vào trong. Ăn đủ số thì ô khay trống lại.
4. Ăn hết tranh là thắng. Màn không giới hạn thời gian.

| Tình huống | Kết quả |
| --- | --- |
| Chưa có pixel cùng màu nào lộ ra | Rắn nằm chờ và giữ chỗ trong khay |
| Kéo rắn vào lỗ khi khay đã đầy | Không vào được, khay rung và nháy đỏ |
| Khay đầy và không con nào ăn được | Mở thêm 1 ô khay (quảng cáo hoặc coin); không mở thì thua |
| Bảng hết nước đi và khay không con nào ăn được | Thua |

Thua, bỏ dở hoặc chơi lại giữa chừng đều mất 1 tim.

**Sao:** thắng được 1 sao, không dùng booster thêm 1 sao, chưa từng để khay đầy 4 ô thêm 1 sao.

**Cơ chế đặc biệt.** Mỗi lần có một con rắn vào lỗ, mọi bộ đếm giảm 1:

| Cơ chế | Luật | Giới thiệu ở màn |
| --- | --- | --- |
| Rắn đóng băng | Không di chuyển được tới khi bộ đếm về 0 | 3 |
| Rắn ẩn màu `?` | Di chuyển được nhưng chưa vào lỗ được; về 0 thì lộ màu | 6 |
| Rắn lồng nhau | Con ngoài vào lỗ thì con bên trong chui ra | 8 |
| Đá | Chặn ô, vỡ khi bộ đếm về 0 | 11 |
| Khóa và chìa | Mở khi mọi con rắn giữ chìa cùng loại đã vào lỗ | 13 |
| Lỗ đóng băng | Đóng tới khi băng tan | 16 |
| Sàn màu | Chỉ rắn cùng màu được đi qua | 19 |
| Ổ rắn | Bộ đếm về 0 thì thả ra một con rắn ở ô bên cạnh | 21 |
| Rắn nối đuôi | Di chuyển như một con; phần đầu tách ra khi vào lỗ cùng màu | 26 |

---

## Tính năng nổi bật

- **30 màn chơi** với 9 cơ chế, một số màn có 2–3 bảng nối tiếp dùng chung tranh và khay.
- **Kéo thả theo đường đi:** rắn bám theo ngón tay, tự tìm đường ngắn quanh vật cản, lỗ hợp lệ được làm nổi khi cầm rắn.
- **Mô phỏng rắn ăn tranh:** mỗi con được chia một vùng ăn, tự tìm đường và tránh nhau.
- **3 booster:** Pull (đưa thẳng một con vào lỗ cùng màu), Paint (ăn ngay một màu), +1 Hole (thêm một ô khay). Có tutorial và mua bằng coin hoặc quảng cáo.
- **Game feel:** camera lướt vào màn, tranh nở theo sóng, combo và chữ khen, rung màn hình, haptic, tranh ráp lại khi thắng.
- **Tim** (5 tim, hồi 30 phút / tim theo đồng hồ tin cậy), **coin**, **Shop**.
- **Xếp hạng** (cuộc thi tuần, người chơi, đội), **Đội** (tạo, tìm, tham gia) và **Album** tranh đã hoàn thành.
- **Tutorial** hai màn đầu và popup giới thiệu từng cơ chế mới.
- **Lưu dữ liệu JSON** theo từng section, mỗi tính năng quản lý phần của mình.

---

## Công nghệ sử dụng

| Hạng mục | Chi tiết |
| --- | --- |
| Engine | Unity **2022.3.62f3**, URP 14 (Universal Renderer, 3D) |
| Ngôn ngữ | C# |
| Đồ họa | Shader riêng, mesh sinh bằng code |
| UI | uGUI, TextMeshPro, UI Particle |
| Animation | DOTween |
| Input | Unity Input System |
| Test | Unity Test Framework (EditMode) |
| Công cụ Editor | Level Editor, Level Lab, Palette Tuner, Debug Panel (tự viết) |

---

## Kiến trúc

Dự án chia theo **module**, phụ thuộc một chiều:

```text
Core/Contracts   event (EventBus<T>) · interface · enum dùng chung
      ▲
Core/Foundation  EventBus · Save · Audio · Clock · Ads / IAP · InputGate · Haptics
      ▲
UI/Framework     PopupView · MenuPanel · widget UI dùng chung
      ▲
Features         Gameplay · Economy · Lives · Shop · Profile · Settings · Leaderboard · Teams
      ▲
App              GameBootstrap (composition root) · ScreenFlow · Main Menu
```

Các nguyên tắc chính:

1. **Module tách bạch:** feature không tham chiếu feature khác, chỉ giao tiếp qua event / interface trong `Core/Contracts`.
2. **Composition root thủ công:** `GameBootstrap` là nơi duy nhất tạo service và truyền dependency qua `Init(...)`, không dùng DI container.
3. **Tách Model / View:** luật chơi nằm trong class C# thuần nên test được không cần scene; MonoBehaviour chỉ vẽ và nhận input.
4. **Cơ chế dạng module:** các cơ chế có luật riêng cài đặt `IBoardMechanic`, không thêm cờ vào model của rắn.
5. **Dữ liệu tách khỏi code:** màn chơi và tranh là JSON, cấu hình là ScriptableObject.

---

## Cấu trúc thư mục

```text
Assets/
├── _Project/
│   ├── Data/        Config/ (ScriptableObject) · Levels/ (màn chơi JSON) · Pictures/ (tranh pixel JSON)
│   ├── Prefabs/     InGame/ · UI/ (Menu, Popups…)
│   ├── Runtime/     Core/ · Gameplay/ · Economy/ · Lives/ · Shop/ · Leaderboard/ · Teams/ · UI/ · App/ · Cheat/ · Editor/ · Tests/
│   ├── Scenes/      Main.unity
│   └── Source/      Art/ · Audio/ · Effect/ (shader, material)
├── Plugins/         DOTween
└── ThirdParty/      Asset gốc tham khảo
Docs/Screenshots/    Ảnh dùng trong README
```

3 assembly: `SnackyGo.Runtime`, `SnackyGo.Editor` (chỉ Editor), `SnackyGo.Tests` (EditMode).

---

## Công cụ Editor

Menu **Tools → SnackyGo**:

- **Level Editor:** dựng và sửa màn, gắn cơ chế, kiểm tra dữ liệu, chơi thử ngay.
- **Level Lab:** sinh màn nháp và đo độ khó bằng bot.
- **Gameplay → Palette Tuner:** chỉnh bảng màu của rắn và tranh.
- **Debug Panel** (`Ctrl + Shift + D`): nhảy màn, thắng ngay, thêm coin / tim / booster, đo hiệu năng.
- **Save Data:** xem, mở thư mục hoặc xóa save.

Trong game có **Cheat Panel** với cùng nội dung: bấm nhanh 3 lần góc trên trái, hoặc phím `F1`. Thêm define `DISABLE_CHEATS` để loại khỏi bản phát hành.

---

## Cài đặt và chạy dự án

1. Clone repository:

    ```bash
    git clone https://github.com/gcc-dtung/GeckoFlow.git
    ```

2. Mở thư mục dự án bằng **Unity Hub** với phiên bản **Unity 2022.3.62f3**.
3. Chờ Unity tải package và import toàn bộ asset (lần đầu hơi lâu).
4. Mở scene `Assets/_Project/Scenes/Main.unity`.
5. Nhấn **Play**. Lần đầu vào thẳng màn tutorial, các lần sau vào Main Menu.

**Build Android:** _File → Build Settings → Android_ (IL2CPP, ARMv7 + ARM64).

Dữ liệu người chơi lưu ở `save.json` trong `Application.persistentDataPath`.

---

## Kiểm thử

Mở **Window → General → Test Runner → EditMode**, chạy assembly `SnackyGo.Tests`: hơn 500 test cho luật bảng, khay, cơ chế, mô phỏng rắn, dữ liệu màn, booster, coin, tim, shop, đội và save.

---

## Giới hạn đã biết

- **Quảng cáo có thưởng và IAP đang giả lập** (không có giao dịch thật). Cả hai đi qua interface `IAdsService`, `IIAPService` nên có thể thay bằng SDK thật.
- **Xếp hạng và Đội** là dữ liệu giả lập offline.
- Chưa đo đầy đủ hiệu năng trên máy Android thật.

---

## Nguồn tài nguyên và ghi công

- Gameplay và hình ảnh tham khảo từ **Gecko Out**, **Colony Flow**, **HoleOut** và **Color Blast**. Một phần model, texture, sprite, tranh và âm thanh lấy từ các nguồn trong `Assets/ThirdParty`; quyền sở hữu thuộc về tác giả gốc.
- Một số ảnh (linh vật, nền, icon) tạo bằng công cụ AI.
- Font **Baloo 2**, **Lilita One**; thư viện **DOTween**, **UI Particle** (mob-sakai).

**Tác giả:** [Nguyễn Đức Tùng](https://github.com/gcc-dtung)

> 🎓 Dự án cá nhân phục vụ việc học tập, không thương mại.
