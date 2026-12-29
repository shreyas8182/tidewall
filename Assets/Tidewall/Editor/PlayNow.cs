using UnityEditor;
using UnityEditor.SceneManagement;

namespace Tidewall.Editor
{
    /// <summary>Opens the game's scene and presses Play, from the menu or the command line.</summary>
    public static class PlayNow
    {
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
