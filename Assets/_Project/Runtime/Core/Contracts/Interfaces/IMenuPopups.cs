namespace GeckoGo.Core.Contracts
{
    /// <summary>
    /// Mở popup dùng chung từ feature bất kỳ (App cài đặt, vd GameFlowUI). Thêm hàm khi game có popup chung mới.
    /// </summary>
    public interface IMenuPopups
    {
        /// <summary>Mở popup cài đặt (nhạc / âm thanh / rung).</summary>
        void OpenSettings();
    }
}
