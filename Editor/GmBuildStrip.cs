using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UniGM
{
    /// <summary>
    /// 不改动包内目录。通过临时调整 Preloaded Assets 控制 GM 资源是否作为构建依赖根：
    /// 未定义 <c>GM_UNSUPPORTED</c> 时加入，定义时移出；构建结束后还原工程设置。
    /// </summary>
    internal sealed class GmBuildStrip : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string Define = "GM_UNSUPPORTED";
        private const string CatalogPath = "Packages/org.avalon712.gm/Runtime/Content/GmRuntimeAssets.asset";
        private const string SnapshotKey = "UniGM.PreloadedAssetsSnapshot";
        private const string PendingKey = "UniGM.PreloadedAssetsPendingRestore";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            RestorePreloadedIfNeeded();

            UnityEngine.Object catalog = AssetDatabase.LoadMainAssetAtPath(CatalogPath);
            if (catalog == null)
            {
                Debug.LogWarning("UniGM: 找不到 GmRuntimeAssets，跳过构建资源处理。");
                return;
            }

            UnityEngine.Object[] current = PlayerSettings.GetPreloadedAssets() ?? Array.Empty<UnityEngine.Object>();
            SessionState.SetString(SnapshotKey, Serialize(current));
            SessionState.SetBool(PendingKey, true);

            List<UnityEngine.Object> next = new List<UnityEngine.Object>(current.Length + 1);
            for (int i = 0; i < current.Length; i++)
            {
                if (current[i] != null && current[i] != catalog)
                    next.Add(current[i]);
            }

            bool unsupported = HasDefine(report.summary.platformGroup);
            if (!unsupported)
                next.Add(catalog);

            PlayerSettings.SetPreloadedAssets(next.ToArray());
            Debug.Log(unsupported
                ? "UniGM: 已定义 GM_UNSUPPORTED，已从 Preloaded Assets 移除 GM 资源依赖。"
                : "UniGM: 未定义 GM_UNSUPPORTED，已将 GmRuntimeAssets 加入 Preloaded Assets 以打进包体。");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            RestorePreloadedIfNeeded();
        }

        [InitializeOnLoadMethod]
        private static void RestoreOnLoad()
        {
            RestorePreloadedIfNeeded();
        }

        private static void RestorePreloadedIfNeeded()
        {
            if (!SessionState.GetBool(PendingKey, false))
                return;

            PlayerSettings.SetPreloadedAssets(Deserialize(SessionState.GetString(SnapshotKey, string.Empty)));
            SessionState.EraseString(SnapshotKey);
            SessionState.SetBool(PendingKey, false);
        }

        private static string Serialize(UnityEngine.Object[] assets)
        {
            if (assets == null || assets.Length == 0)
                return string.Empty;

            List<string> guids = new List<string>(assets.Length);
            for (int i = 0; i < assets.Length; i++)
            {
                UnityEngine.Object asset = assets[i];
                if (asset == null)
                    continue;
                string path = AssetDatabase.GetAssetPath(asset);
                if (string.IsNullOrEmpty(path))
                    continue;
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (!string.IsNullOrEmpty(guid))
                    guids.Add(guid);
            }

            return string.Join(";", guids.ToArray());
        }

        private static UnityEngine.Object[] Deserialize(string snapshot)
        {
            if (string.IsNullOrEmpty(snapshot))
                return Array.Empty<UnityEngine.Object>();

            string[] guids = snapshot.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            List<UnityEngine.Object> assets = new List<UnityEngine.Object>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path))
                    continue;
                UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset != null)
                    assets.Add(asset);
            }

            return assets.ToArray();
        }

        private static bool HasDefine(BuildTargetGroup group)
        {
            string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
            if (string.IsNullOrEmpty(defines))
                return false;

            string[] parts = defines.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i].Trim(), Define, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }
}
