using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Hiện tranh của màn (<see cref="PictureData.ToTexture"/>) trong huy chương popup Thắng / Thua, hủy texture cũ.</summary>
    public static class PopupPicture
    {
        /// <summary><paramref name="data"/> null: chỉ hủy texture cũ và ẩn ảnh.</summary>
        public static void Set(RawImage image, ref Texture2D tex, PictureData data, float saturation)
        {
            if (tex != null)
            {
                Object.Destroy(tex);
                tex = null;
            }

            if (image == null)
            {
                return;
            }

            if (data != null && data.width > 0 && data.height > 0)
            {
                tex = data.ToTexture(saturation);
            }

            image.texture = tex;
            image.enabled = tex != null;
            if (tex != null)
            {
                // khung tròn vuông: cắt giữa theo cạnh ngắn, không kéo méo tranh chữ nhật
                float u = Mathf.Min(1f, (float)tex.height / tex.width);
                float v = Mathf.Min(1f, (float)tex.width / tex.height);
                image.uvRect = new Rect((1f - u) * 0.5f, (1f - v) * 0.5f, u, v);
            }
        }
    }
}
