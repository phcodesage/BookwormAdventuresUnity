#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

namespace BookwormAdventures.Editor
{
    public static class SmokeRunner
    {
        // Unity -batchmode -projectPath ... -executeMethod BookwormAdventures.Editor.SmokeRunner.Run  (no -quit)
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");
            EditorApplication.EnterPlaymode();
        }
    }
}
#endif
