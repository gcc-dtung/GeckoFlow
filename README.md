# Gecko Flow (SnackyGo)

Game puzzle mobile màn hình dọc: kéo tắc kè vào lỗ cùng màu để lên khay, tắc kè trên khay bò lên bức tranh pixel và ăn các pixel cùng màu. Ăn sạch tranh thì thắng.

Dự án cá nhân để luyện Unity, không phát hành.

- Unity 2022.3.62f3, URP 3D (Universal Renderer), hướng 2.5D.
- Code ở `Assets/_Project/Runtime` (asmdef `SnackyGo.Runtime`, `SnackyGo.Editor`, `SnackyGo.Tests`).
- Luật chơi: `Assets/_Project/Runtime/Gameplay/Model` (C# thuần, có EditMode test trong `Runtime/Tests/Gameplay`).
- Chạy test: Window → General → Test Runner → EditMode, lọc assembly `SnackyGo.Tests`.
