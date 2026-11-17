using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ModelRailway.Editor
{
    /// <summary>Represents Railway Project Setup data and behavior.</summary>
    public static class RailwayProjectSetup
    {
        /// <summary>Start Menu Scene for this railway Project Setup.</summary>
        const string StartMenuScene = WorkshopLaunch.StartMenuScene;

        /// <summary>Creates start Menu Scene.</summary>
        [MenuItem("Railway/Create start menu scene")]
        public static void CreateStartMenuScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Stop Play mode before creating a scene.");
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(StartMenuScene))
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset"
                );
                if (!font)
                    throw new System.InvalidOperationException("Import TMP essentials before creating the scene.");
                var previous = SceneManager.GetActiveScene();
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                var menu = new GameObject("Railway start menu").AddComponent<RailwayStartMenu>();
                menu.uiFont = font;
                var camera = new GameObject("Menu camera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Palette.Ink;
                camera.cullingMask = 0;
                camera.gameObject.AddComponent<AudioListener>();
                EditorSceneManager.SaveScene(scene, StartMenuScene);
                if (previous.IsValid())
                    SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            ConfigureBuildScenes();
        }

        /// <summary>Updates configure Build Scenes for railway Project Setup.</summary>
        static void ConfigureBuildScenes()
        {
            var scenes = new[]
            {
                new EditorBuildSettingsScene(StartMenuScene, true),
                new EditorBuildSettingsScene(WorkshopLaunch.WorkshopScene, true),
            };
            EditorBuildSettings.scenes = scenes
                .Concat(
                    EditorBuildSettings.scenes.Where(scene =>
                        scene.path != StartMenuScene && scene.path != WorkshopLaunch.WorkshopScene
                    )
                )
                .ToArray();
        }

        /// <summary>Creates scene.</summary>
        [MenuItem("Railway/Create workshop scene")]
        public static void CreateScene()
        {
            if (EditorApplication.isPlaying)
                throw new System.InvalidOperationException("Stop Play mode before creating a scene.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Model Railway Simulator");
            var sim = root.AddComponent<RailwaySimulator>();
            sim.uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset"
            );
            if (!sim.uiFont)
                throw new System.InvalidOperationException("Import TMP essentials before creating the scene.");
            var preview = new GameObject("Workshop preview (Edit mode)");
            preview.tag = "EditorOnly";
            sim.workshopPreview = preview;
            RailVisual.Room(preview.transform);
            var board = new GameObject("Baseboard preview");
            board.transform.SetParent(preview.transform, false);
            RailVisual.Board(board.transform, new LayoutModel());
            var cameraObject = new GameObject("Workshop camera");
            cameraObject.tag = "MainCamera";
            sim.sceneCamera = cameraObject.AddComponent<Camera>();
            sim.sceneCamera.clearFlags = CameraClearFlags.SolidColor;
            sim.sceneCamera.backgroundColor = Palette.Floor;
            sim.sceneCamera.nearClipPlane = 0.01f;
            sim.sceneCamera.farClipPlane = 40;
            sim.sceneCamera.fieldOfView = 43;
            cameraObject.transform.rotation = Quaternion.Euler(57, 0, 0);
            cameraObject.transform.position =
                new Vector3(0, 0.95f, 0) + cameraObject.transform.rotation * new Vector3(0, 0, -2.8f);
            cameraObject.AddComponent<AudioListener>();
            var sunObject = new GameObject("Preview daylight");
            sunObject.transform.SetParent(preview.transform, false);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.Paper;
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sunObject.transform.rotation = Quaternion.Euler(48, -38, 0);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Palette.Wall * 0.8f;
            Directory.CreateDirectory("Assets/Railway/Materials");
            foreach (
                var material in preview
                    .GetComponentsInChildren<Renderer>()
                    .SelectMany(r => r.sharedMaterials)
                    .Distinct()
            )
                if (!AssetDatabase.Contains(material))
                    AssetDatabase.CreateAsset(
                        material,
                        "Assets/Railway/Materials/Palette-" + ColorUtility.ToHtmlStringRGBA(material.color) + ".mat"
                    );
            Directory.CreateDirectory("Assets/Railway/Scenes");
            EditorSceneManager.SaveScene(scene, WorkshopLaunch.WorkshopScene);
            CreateStartMenuScene();
            PlayerSettings.productName = "Model Railway Workshop";
            PlayerSettings.companyName = "ModelRailwaySimulator";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            Debug.Log("Garage scene created. Press Play to start the workshop.");
        }
    }
}
