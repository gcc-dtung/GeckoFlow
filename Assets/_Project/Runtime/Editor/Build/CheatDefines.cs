using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Bật / tắt define DISABLE_CHEATS cho Android, iOS và Standalone.
    /// Bản phát hành: tắt cheat ở đây, toàn bộ Runtime/Cheat (Cheat Panel, CheatMenu) bị bỏ khỏi bản build.
    /// </summary>
    public static class CheatDefines
    {
        private const string Define = "DISABLE_CHEATS";
        private const string EnableMenu = "Tools/SnackyGo/Cheats/Enable Cheats";
        private const string DisableMenu = "Tools/SnackyGo/Cheats/Disable Cheats (release)";

        private static readonly NamedBuildTarget[] Targets =
        {
            NamedBuildTarget.Android,
            NamedBuildTarget.iOS,
            NamedBuildTarget.Standalone,
        };

        public static bool CheatsEnabled => !GetDefines(NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup)).Contains(Define);

        [MenuItem(EnableMenu)]
        private static void Enable() => SetDisabled(false);

        [MenuItem(EnableMenu, true)]
        private static bool CanEnable() => !CheatsEnabled;

        [MenuItem(DisableMenu)]
        private static void Disable() => SetDisabled(true);

        [MenuItem(DisableMenu, true)]
        private static bool CanDisable() => CheatsEnabled;

        private static void SetDisabled(bool disabled)
        {
            foreach (var target in Targets)
            {
                var defines = GetDefines(target);
                if (disabled) defines.Add(Define);
                else defines.Remove(Define);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
            }
            Debug.Log($"[Cheats] Đã {(disabled ? "tắt" : "bật")} cheat cho Android, iOS, Standalone. Script sẽ biên dịch lại.");
        }

        private static HashSet<string> GetDefines(NamedBuildTarget target)
        {
            var raw = PlayerSettings.GetScriptingDefineSymbols(target);
            return new HashSet<string>(raw.Split(';').Select(d => d.Trim()).Where(d => d.Length > 0));
        }
    }
}
