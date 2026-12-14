using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>1 dòng bảng xếp hạng (nhân từ dòng mẫu): hạng, avatar, tên, điểm; dòng của người chơi bật nền nổi bật.</summary>
    public class LeaderboardRow : MonoBehaviour
    {
        [SerializeField] private TMP_Text rankText;
        [SerializeField] private Image avatar;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private GameObject highlight;

        public void Set(int rank, string playerName, int score, Sprite avatarSprite, bool isLocal)
        {
            if (rankText != null) rankText.SetText("{0}", rank);
            if (nameText != null) nameText.SetText(playerName);
            if (scoreText != null) scoreText.SetText("{0}", score);
            if (avatar != null && avatarSprite != null) avatar.sprite = avatarSprite;
            if (highlight != null) highlight.SetActive(isLocal);
        }
    }
}
