using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using CatchDoll.Data;
using CatchDoll.UI;
using CatchDoll.World;

namespace CatchDoll.Editor
{
    /// <summary>
    /// 编辑器菜单：删除当前本机进度存档（只清进度相关键，保留语言/分辨率/音量等设置）。
    /// 菜单路径：Tools/删除存档。不会打进 Player 包体。
    /// </summary>
    public static class DeleteSaveMenu
    {
        public const string MenuPath = "Tools/删除存档";
        private const string Title = "删除存档";

        /// <summary>所有需要删除的存档键；语言、分辨率、音量等偏好不在此列表。</summary>
        public static readonly string[] SaveKeys =
        {
            GameStore.PrefKey,
            GiantDollRoom.WorldSaveKey,
            GiantDollRoom.GeneratedCountSaveKey,
            OpeningSequenceUI.OpeningSeenPrefKey
        };

        private static readonly string[] Labels =
        {
            "游戏主存档（资金、仓库、强化、图鉴、保底计数）",
            "世界账本（已经移除娃娃的 ID）",
            "补货累计生成计数",
            "开场动画已看标记（删除后下次开始会重新播开场）"
        };

        [MenuItem(MenuPath, false, 1)]
        public static void DeleteSaveWithConfirmation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(Title,
                    "请先退出 Play 模式，再执行「Tools/删除存档」。\n\n" +
                    "运行中的游戏仍把进度放在内存里，并且会定时/在事件发生时自动存档；" +
                    "这时直接删键会被立刻重新写回。",
                    "知道了");
                return;
            }

            var existing = new List<string>();
            for (int i = 0; i < SaveKeys.Length; i++)
                if (PlayerPrefs.HasKey(SaveKeys[i])) existing.Add(Labels[i]);

            var text = new StringBuilder();
            text.AppendLine("将永久删除当前工程的游戏进度存档：\n");
            if (existing.Count == 0)
            {
                text.AppendLine("（当前没有检测到已存在的存档键）");
            }
            else
            {
                foreach (var line in existing) text.AppendLine("· " + line);
            }
            text.AppendLine("\n保留：语言、分辨率、音量等设置。");
            text.AppendLine("Unity Editor 与同一台电脑上、使用同一产品名的独立版共用本机 PlayerPrefs 存档；" +
                            "其它测试产品名（QA）的存档不受影响。");
            text.AppendLine("\n删除后，下次 Play / 重新打开游戏会从新存档开始。确定要删除吗？");

            if (!EditorUtility.DisplayDialog(Title, text.ToString(), "删除存档", "取消")) return;

            int removed = DeleteSaveData();
            EditorUtility.DisplayDialog(Title,
                removed > 0
                    ? "已删除 " + removed + " 项存档数据。\n\n下次 Play / 重新打开游戏会从新存档开始，并重新播放开场动画。"
                    : "没有可删除的存档数据（可能已经被清空）。",
                "好");
            Debug.Log("[CatchDoll] " + Title + "：已删除 " + removed + " 项存档数据。");
        }

        /// <summary>执行实际删除并落盘；不弹窗，菜单确认后与自动化验收共用。</summary>
        public static int DeleteSaveData()
        {
            int removed = 0;
            for (int i = 0; i < SaveKeys.Length; i++)
            {
                if (!PlayerPrefs.HasKey(SaveKeys[i])) continue;
                PlayerPrefs.DeleteKey(SaveKeys[i]);
                removed++;
            }
            PlayerPrefs.Save();
            return removed;
        }

        /// <summary>当前是否因 Play 模式而阻止删除（菜单点击时提示）。</summary>
        public static bool BlockedByPlayMode => EditorApplication.isPlayingOrWillChangePlaymode;
    }
}
