using System;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Một bước intro chạy tuần tự sau khi nạp màn (popup giới thiệu cơ chế, tutorial màn 1–2…).
    /// <see cref="LevelIntroSequencer"/> sắp xếp các intro theo <see cref="Order"/> tăng dần, khóa input bằng <c>InputGate</c>
    /// và chạy lần lượt từng cái một.
    /// </summary>
    public interface ILevelIntro
    {
        /// <summary>Thứ tự ưu tiên: số nhỏ chạy trước (ví dụ: MechanicIntro = 10, LevelTutorial = 20).</summary>
        int Order { get; }

        /// <summary>Độ trễ chờ (giây) trước khi chạy <see cref="Play"/>.</summary>
        float StartDelay { get; }

        /// <summary>Kiểm tra màn vừa nạp có cần chạy intro này không (hỏi lúc nạp màn và kiểm tra lại ngay trước khi chạy).</summary>
        bool ShouldPlay(LevelIntroContext context);

        /// <summary>Bắt đầu chạy intro; khi xong phải gọi <paramref name="onDone"/> đúng 1 lần.</summary>
        void Play(LevelIntroContext context, Action onDone);

        /// <summary>Hủy giữa chừng khi nạp màn khác hoặc về Home: dọn giao diện / trạng thái và không gọi <c>onDone</c>.</summary>
        void Cancel();
    }

    /// <summary>
    /// Giao diện đánh dấu intro tự quản lý khóa <c>InputGate</c> trong lúc <see cref="ILevelIntro.Play"/> đang chạy
    /// (ví dụ <see cref="LevelTutorial"/> cần mở <c>InputGate</c> ở bước kéo và khóa lại ở bước đọc / chờ ăn).
    /// Sequencer vẫn khóa input trong lúc chờ <see cref="ILevelIntro.StartDelay"/> và giữa các intro.
    /// </summary>
    public interface ISelfManagedInputIntro
    {
    }
}
