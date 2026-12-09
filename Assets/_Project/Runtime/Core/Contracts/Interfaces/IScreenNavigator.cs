namespace SnackyGo.Core.Contracts
{
    /// <summary>
    /// Hợp đồng điều hướng giữa Main Menu và màn chơi. App cài đặt (<c>ScreenFlow</c>);
    /// feature hỏi đang ở Menu hay yêu cầu quay về Main Menu mà không tham chiếu thẳng App.
    /// </summary>
    public interface IScreenNavigator
    {
        /// <summary>Đúng nếu đang hiển thị Main Menu.</summary>
        bool IsMenu { get; }

        /// <summary>Quay về Main Menu (tab Home).</summary>
        void ShowMenu();
    }
}
