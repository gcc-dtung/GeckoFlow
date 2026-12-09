namespace SnackyGo.Features.Gameplay
{
    /// <summary>Đầu mút của tắc kè đang được kéo hoặc chui vào lỗ.</summary>
    public enum GeckoEnd
    {
        /// <summary>Đầu tắc kè (ô chỉ số 0 trong <see cref="Gecko.Cells"/>).</summary>
        Head,

        /// <summary>Đuôi tắc kè (ô cuối cùng trong <see cref="Gecko.Cells"/>).</summary>
        Tail,
    }
}
