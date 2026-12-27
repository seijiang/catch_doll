using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatchDoll.Editor
{
    /// <summary>
    /// 项目级资源自动刷新：轮询 Assets 下所有非 .meta 文件（三份配表 JSON 仍交给 ConfigAutoRefresh，以便 Play 中热重载），
    /// 外部工具/AI 修改脚本、场景、材质、图片等后自动触发 AssetDatabase.Refresh + 重编译，
    /// 不依赖 Unity 全局 Auto Refresh 偏好，也不需要窗口重新获得焦点或按 Ctrl+R。
    /// 仅在 EditMode 刷新；Play 中只积累待刷新状态，退出 Play 回 EditMode 后自动补一次。
    /// </summary>
    [InitializeOnLoad]
    public static class AssetsAutoRefresh
    {
        private const string Root = "Assets";
        private const double PollInterval = 0.5;
        private const double Debounce = 0.35;

        private static readonly HashSet<string> Ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Assets/Resources/Catalog/catalog.json",
            "Assets/Resources/Config/game-config.json",
            "Assets/Resources/Config/localization.json",
        };

        private static long _signature;
        private static int _assetCount;
        private static long _pendingSignature;
        private static double _pendingSince = -1;
        private static double _nextCheckAt;
        private static bool _applying;

        public static int RefreshCount { get; private set; }
        public static string LastStatus { get; private set; } = "尚未触发";

        static AssetsAutoRefresh()
        {
            Compute(out _signature, out _assetCount);
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            _pendingSignature = 0;
            _pendingSince = -1;
            if (state == PlayModeStateChange.EnteredEditMode) _nextCheckAt = 0;
        }

        /// <summary>把 Assets 下所有非 .meta 资源（排除由 ConfigAutoRefresh 负责的 3 份 JSON）折叠成一个签名。</summary>
        private static void Compute(out long signature, out int count)
        {
            unchecked
            {
                long hash = 1469598103934665603L;
                int n = 0;
                try
                {
                    if (Directory.Exists(Root))
                    {
                        foreach (string full in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
                        {
                            if (full.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                            string rel = full.Replace('\\', '/');
                            if (Ignored.Contains(rel)) continue;
                            FileInfo fi;
                            try { fi = new FileInfo(full); } catch { continue; }
                            if (!fi.Exists) continue;
                            hash ^= StringComparer.Ordinal.GetHashCode(rel);
                            hash *= 1099511628211L;
                            hash ^= fi.LastWriteTimeUtc.Ticks;
                            hash *= 1099511628211L;
                            hash ^= fi.Length;
                            hash *= 1099511628211L;
                            n++;
                        }
                    }
                }
                catch (Exception)
                {
                    // 扫描过程中恰逢文件被替换/删除：忽略本轮，下一轮再比较。
                }
                signature = hash;
                count = n;
            }
        }

        private static void Tick()
        {
            if (_applying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            // Play 中不 Refresh（脚本/场景刷新会打断 Play）；ConfigAutoRefresh 继续负责配表 Play 热重载。
            // 这里不更新基线，退出 Play 后若 Assets 有变化会在 EditMode 自动补刷新。
            if (EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextCheckAt) return;
            _nextCheckAt = now + PollInterval;

            Compute(out long signature, out int count);
            if (signature == _signature)
            {
                _pendingSignature = 0;
                _pendingSince = -1;
                return;
            }
            if (signature != _pendingSignature)
            {
                _pendingSignature = signature;
                _pendingSince = now;
                return;
            }
            if (now - _pendingSince < Debounce) return;

            _signature = signature;
            _pendingSignature = 0;
            _pendingSince = -1;
            Apply(count);
        }

        private static void Apply(int count)
        {
            _applying = true;
            try
            {
                AssetDatabase.Refresh();
                RefreshCount++;
                LastStatus = "已自动刷新（" + count + " 个资源文件）" + DateTime.Now.ToString("HH:mm:ss");
                Debug.Log("[AssetsAutoRefresh] 检测到外部文件改动，已自动 Refresh / 重编译（无需 Ctrl+R）：" + LastStatus);
            }
            catch (Exception e)
            {
                LastStatus = "自动刷新失败：" + e.Message;
                Debug.LogError("[AssetsAutoRefresh] " + LastStatus);
            }
            finally
            {
                _applying = false;
                _nextCheckAt = EditorApplication.timeSinceStartup + 0.6;
                Compute(out _signature, out _assetCount);
            }
        }

        /// <summary>验收/诊断用：立即检查并刷新一次（会走正常自动刷新路径）。</summary>
        public static string ForceCheckNow()
        {
            Compute(out long signature, out _assetCount);
            _pendingSignature = 0;
            _pendingSince = -1;
            if (signature == _signature)
            {
                LastStatus = "没有检测到变化" + DateTime.Now.ToString("HH:mm:ss");
                return LastStatus;
            }
            _signature = signature;
            Apply(_assetCount);
            return LastStatus;
        }
    }
}
