namespace SnackyGo.Core.Contracts
{
    /// <summary>Cổng vào màn theo số tim (Lives cài đặt). Feature khác gọi trước khi bắt đầu / chơi lại màn.</summary>
    public interface ILivesGate
    {
        /// <summary>Còn tim thì trả <c>true</c>; hết tim thì mở popup nạp tim và trả <c>false</c>.</summary>
        bool TryPlay();
    }
}
