using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bộ xử lý ăn pixel tức thời trên khay cho chế độ solver (GDD mục 6.3, tham khảo <c>resolveTray</c> trong <c>30-gen.js</c>).
    /// </summary>
    public static class TrayResolver
    {
        /// <summary>
        /// Cho tất cả tắc kè trên <paramref name="tray"/> ăn tức thời các pixel đang lộ trên <paramref name="picture"/>
        /// theo thứ tự <see cref="PictureModel.TryPickPixel"/>, dọn các ô đã ăn hết và lặp lại cho tới khi không còn thay đổi.
        /// Trả về tổng số pixel đã ăn.
        /// </summary>
        public static int ResolveInstant(PictureModel picture, TrayModel tray)
        {
            if (picture == null)
            {
                throw new ArgumentNullException(nameof(picture));
            }

            if (tray == null)
            {
                throw new ArgumentNullException(nameof(tray));
            }

            int totalEaten = 0;
            IReadOnlyList<TraySlot> slots = tray.Slots;
            int slotCount = slots.Count;

            bool changed = true;
            while (changed)
            {
                changed = false;

                for (int i = 0; i < slotCount; i++)
                {
                    TraySlot slot = slots[i];
                    if (!slot.IsOccupied)
                    {
                        continue;
                    }

                    while (slot.Remaining > 0 && picture.TryPickPixel(slot.Color, out Cell target))
                    {
                        if (!picture.EatPixel(target.R, target.C))
                        {
                            break;
                        }

                        tray.ConsumeRemaining(i, 1);
                        tray.ReturnShown(i, 1);
                        totalEaten++;
                        changed = true;
                    }
                }

                for (int i = 0; i < slotCount; i++)
                {
                    TraySlot slot = slots[i];
                    if (slot.IsOccupied && slot.Remaining <= 0)
                    {
                        tray.Clear(i);
                    }
                }
            }

            return totalEaten;
        }
    }
}
