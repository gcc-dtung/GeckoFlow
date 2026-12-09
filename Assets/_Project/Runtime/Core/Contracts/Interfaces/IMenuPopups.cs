namespace SnackyGo.Core.Contracts
{
    /// <summary>
    /// Mở popup dùng chung từ feature bất kỳ (App cài đặt, vd ScreenFlow). Thêm hàm khi game có popup chung mới.
    /// </summary>
    public interface IMenuPopups
    {
        /// <summary>Mở popup cài đặt (nhạc / âm thanh / rung).</summary>
        void OpenSettings();

        /// <summary>Trong ván: mở popup hỏi thoát màn. Trả về <c>true</c> nếu đã mở popup.</summary>
        bool OpenQuitLevel();
    }
}
