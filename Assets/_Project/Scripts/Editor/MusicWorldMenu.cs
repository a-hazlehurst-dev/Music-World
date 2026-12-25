using System.Collections.Generic;
using System.IO;
using MusicWorld.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MusicWorld.EditorTools
{
    /// <summary>Adds "Music World > Create Busking Scene" to the editor's menu bar.</summary>
    public static class MusicWorldMenu
    {
        const string ScenePath = "Assets/_Project/Scenes/Busking.unity";

        [MenuItem("Music World/Create Busking Scene")]
        static void CreateBuskingScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (File.Exists(ScenePath))
            {
                if (!EditorUtility.DisplayDialog("Busking scene exists",
                        $"{ScenePath} already exists. Open it, or replace it with a fresh one?", "Open it", "Replace it"))
                {
                    BuildScene();
                }
                else
                {
                    EditorSceneManager.OpenScene(ScenePath);
                }
            }
            else
            {
                BuildScene();
            }
            AddToBuildSettings();
        }

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameBootstrap.EnsureCamera();
            GameBootstrap.EnsureGlobalLight();
            new GameObject("Game").AddComponent<GameBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Music World: created {ScenePath}. Press Play to busk.");
        }

        static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
