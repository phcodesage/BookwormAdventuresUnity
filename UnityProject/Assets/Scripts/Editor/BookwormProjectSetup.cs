#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using BookwormAdventures.Unity;

namespace BookwormAdventures.Editor
{
    [InitializeOnLoad]
    public static class BookwormProjectSetup
    {
        static BookwormProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!System.IO.File.Exists("Assets/Scenes/MainGame.unity"))
                {
                    BuildCompleteGameScene();
                }
                else if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/MainGame.unity")
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");
                }
            };
        }

        [MenuItem("Bookworm Adventures/Play Game Now")]
        public static void EnterPlayMode()
        {
            if (Application.isBatchMode) return;
            if (!System.IO.File.Exists("Assets/Scenes/MainGame.unity"))
                BuildCompleteGameScene();
            else if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/MainGame.unity")
                EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");

            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlaying)
                    EditorApplication.isPlaying = true;
            };
        }

        [MenuItem("Bookworm Adventures/Build Complete Game Scene")]
        public static void BuildCompleteGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Configure Main Camera
            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.backgroundColor = new Color(0.12f, 0.09f, 0.07f);
            }

            // Ensure EventSystem exists for UI clicks
#if UNITY_6000_0_OR_NEWER
            if (Object.FindFirstObjectByType<EventSystem>() == null)
#else
            if (Object.FindObjectOfType<EventSystem>() == null)
#endif
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            // Add BookwormGameController
            var controllerGo = new GameObject("BookwormGameController");
            controllerGo.AddComponent<BookwormGameController>();

            System.IO.Directory.CreateDirectory("Assets/Scenes");
            string scenePath = "Assets/Scenes/MainGame.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[BookwormProjectSetup] Built and saved {scenePath}! Press Play to start Bookworm Adventures.");
        }
    }
}
#endif
