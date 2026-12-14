using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>1 ô Album: tranh pixel của màn, số màn; chưa qua thì tranh mờ + ổ khóa.</summary>
    public class AlbumCell : MonoBehaviour
    {
        [SerializeField] private RawImage picture;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private GameObject lockIcon;
        [SerializeField, Range(0f, 1f)] private float lockedAlpha = 0.25f;

        public void Set(int levelNumber, Texture2D tex, bool unlocked)
        {
            if (levelText != null) levelText.SetText("{0}", levelNumber);
            if (lockIcon != null) lockIcon.SetActive(!unlocked);
            if (picture == null) return;
            picture.texture = tex;
            picture.enabled = tex != null;
            picture.color = new Color(1f, 1f, 1f, unlocked ? 1f : lockedAlpha);
            if (tex != null)
            {
                // ô vuông: cắt giữa theo cạnh ngắn
                float u = Mathf.Min(1f, (float)tex.height / tex.width);
                float v = Mathf.Min(1f, (float)tex.width / tex.height);
                picture.uvRect = new Rect((1f - u) * 0.5f, (1f - v) * 0.5f, u, v);
            }
        }
    }
}
