using System;
using System.Collections.Generic;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Intro thứ tự <c>Order = 10</c>: kiểm tra <see cref="LevelData.introMechanics"/> có cơ chế nào người chơi chưa xem
    /// trong <see cref="TutorialSave.seenMechanics"/> hay không; mở <see cref="MechanicIntroPopup"/> tối đa 2 trang / màn
    /// (GDD 8.3). Khi bấm "Chơi" đánh dấu đã xem. Ở chế độ Play-test vẫn hiện để kiểm thử nhưng không ghi save.
    /// </summary>
    public class MechanicIntro : MonoBehaviour, ILevelIntro
    {
        public const int IntroOrder = 10;

        [SerializeField] private MechanicIntroPopup popup;
        [Tooltip("Độ trễ (giây) sau khi nạp màn trước khi mở popup giới thiệu cơ chế.")]
        [SerializeField] private float startDelay = 0.15f;

        private readonly List<MechanicInfo> _pagesScratch = new List<MechanicInfo>();
        private readonly List<string> _shownIdsScratch = new List<string>();

        private TutorialProgress _progress;
        private MechanicInfoDatabase _database;
        private Action _onDone;
        private bool _currentIsPlayTest;

        /// <summary>Thứ tự ưu tiên: chạy trước <see cref="LevelTutorial"/> (Order 20).</summary>
        public int Order => IntroOrder;

        /// <summary>Độ trễ chờ trước khi mở popup.</summary>
        public float StartDelay => startDelay;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ISaveService save, MechanicInfoDatabase database)
        {
            _progress = new TutorialProgress(save);
            _database = database;
        }

        public bool ShouldPlay(LevelIntroContext context)
        {
            if (popup == null || context.Level == null || _progress == null)
            {
                return false;
            }

            List<string> ids = _progress.GetUnseenMechanics(
                context.Level.introMechanics,
                context.IsPlayTest,
                TutorialProgress.MaxMechanicPagesPerLevel);
            return ids.Count > 0;
        }

        public void Play(LevelIntroContext context, Action onDone)
        {
            if (popup == null || context.Level == null || _progress == null)
            {
                onDone?.Invoke();
                return;
            }

            List<string> ids = _progress.GetUnseenMechanics(
                context.Level.introMechanics,
                context.IsPlayTest,
                TutorialProgress.MaxMechanicPagesPerLevel);

            _pagesScratch.Clear();
            _shownIdsScratch.Clear();

            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                MechanicInfo info = ResolveInfo(id);
                if (info == null)
                {
                    continue;
                }

                _pagesScratch.Add(info);
                _shownIdsScratch.Add(id);
            }

            if (_pagesScratch.Count == 0)
            {
                onDone?.Invoke();
                return;
            }

            _onDone = onDone;
            _currentIsPlayTest = context.IsPlayTest;
            popup.Show(_pagesScratch, HandlePopupDone);
        }

        public void Cancel()
        {
            _onDone = null;
            _pagesScratch.Clear();
            _shownIdsScratch.Clear();
            if (popup != null && popup.IsOpen)
            {
                popup.CloseImmediate();
            }
        }

        private void HandlePopupDone()
        {
            _progress?.MarkMechanicsSeen(_shownIdsScratch, _currentIsPlayTest);
            _pagesScratch.Clear();
            _shownIdsScratch.Clear();

            Action callback = _onDone;
            _onDone = null;
            callback?.Invoke();
        }

        private MechanicInfo ResolveInfo(string id)
        {
            if (_database != null)
            {
                MechanicInfo found = _database.Get(id);
                if (found != null)
                {
                    return found;
                }
            }

            return MechanicInfoDatabase.GetFallback(id);
        }
    }
}
