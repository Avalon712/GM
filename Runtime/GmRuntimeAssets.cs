using UnityEngine;
using UnityEngine.UIElements;

namespace UniGM
{
    /// <summary>
    /// GM 运行时资源入口。不放在 Resources 里，避免无条件打进包体；
    /// 编辑器下走 AssetDatabase，真机构建由 Preloaded Assets 拉进依赖。
    /// </summary>
    public sealed class GmRuntimeAssets : ScriptableObject
    {
        public const string AssetPath = "Packages/org.avalon712.gm/Runtime/Content/GmRuntimeAssets.asset";

        [SerializeField]
        private PanelSettings panelSettings;

        public PanelSettings PanelSettings
        {
            get { return panelSettings; }
        }

        public static PanelSettings LoadPanelSettings()
        {
            GmRuntimeAssets[] loaded = Resources.FindObjectsOfTypeAll<GmRuntimeAssets>();
            for (int i = 0; i < loaded.Length; i++)
            {
                GmRuntimeAssets entry = loaded[i];
                if (entry != null && entry.panelSettings != null)
                    return entry.panelSettings;
            }

#if UNITY_EDITOR
            GmRuntimeAssets asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GmRuntimeAssets>(AssetPath);
            if (asset != null && asset.panelSettings != null)
                return asset.panelSettings;
#endif
            return null;
        }
    }
}
