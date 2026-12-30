using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Tidewall.Editor
{
    /// <summary>Opens the game's scene and presses Play, from the menu or the command line.</summary>
    public static class PlayNow
    {
        [InitializeOnLoadMethod]
        private static void Watch() => EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Sharpen(); };

        /// <summary>
        /// The Game view starts out drawing at half size on a Retina screen, and out of step with the screen.
        /// Both switches are in its toolbar ("Low Resolution Aspect Ratios" and "VSync") but have no public API.
        /// </summary>
        private static void Sharpen()
        {
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (type == null) return;
            foreach (var view in UnityEngine.Resources.FindObjectsOfTypeAll(type))
            {
                Set(type, view, "lowResolutionForAspectRatios", false);
                Set(type, view, "vSyncEnabled", true);
                var size = FullHd();
                if (size >= 0) Set(type, view, "selectedSizeIndex", size);
            }
        }

        /// <summary>
        /// Where 1920 x 1080 is in the Game view's list of sizes, or -1. The window's own size is either half sharp or,
        /// on a large Retina screen, more pixels than the editor can draw smoothly.
        /// </summary>
        private static int FullHd()
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            var sizes = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
            var all = sizes?.BaseType?.GetProperty("instance", any)?.GetValue(null);
            var group = all == null ? null : sizes.GetProperty("currentGroup", any)?.GetValue(all);
            if (group == null) return -1;
            var count = (int)group.GetType().GetMethod("GetTotalCount", any).Invoke(group, null);
            var get = group.GetType().GetMethod("GetGameViewSize", any);
            for (var i = 0; i < count; i++)
            {
                var one = get.Invoke(group, new object[] { i });
                int Of(string side) => (int)one.GetType().GetProperty(side, any).GetValue(one);
                if (Of("width") == 1920 && Of("height") == 1080) return i;
            }
            return -1;
        }

        private static void Set(System.Type type, object view, string name, object to)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (p == null || !p.CanWrite) continue;
                p.SetValue(view, to);
                return;
            }
        }

        [MenuItem("Tidewall/Play Game")]
        public static void Go()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Tidewall/Tidewall.unity");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }
    }
}
