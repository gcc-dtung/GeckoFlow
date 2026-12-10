using System;

namespace SnackyGo.Core.Foundation
{
    /// <summary>Section "settings" của save v2: nhạc, âm thanh, rung (AudioManager), theme màn chơi.</summary>
    [Serializable]
    public class SettingsSave
    {
        public const string Key = "settings";

        public bool music = true;
        public bool sound = true;
        public bool vibrate = true;
        /// <summary>Theme màn chơi: true = sáng (cam), false = tối (tím).</summary>
        public bool lightTheme;
        /// <summary>Màu rắn / tranh đậm kiểu HoleOut (true) hay màu cũ (false); áp từ lần nạp màn tới.</summary>
        public bool vividColors = true;
    }
}
