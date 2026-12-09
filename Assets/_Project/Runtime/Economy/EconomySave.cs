using System;

namespace SnackyGo.Features.Economy
{
    /// <summary>Section "economy" trong save: số coin hiện có và cờ đã cấp coin khởi đầu.</summary>
    [Serializable]
    public class EconomySave
    {
        public const string Key = "economy";

        public int coins;
        public bool initialized;
    }
}
