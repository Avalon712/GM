using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UniGM
{
    [InitializeOnLoad]
    internal static class GmPlayModeCleanup
    {
        static GmPlayModeCleanup()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode)
                return;

            UIDocument[] documents = Resources.FindObjectsOfTypeAll<UIDocument>();
            for (int i = 0; i < documents.Length; i++)
            {
                UIDocument document = documents[i];
                if (document == null || document.gameObject.name != "[GM]")
                    continue;

                document.panelSettings = null;
                Object.DestroyImmediate(document.gameObject);
            }
        }
    }
}
