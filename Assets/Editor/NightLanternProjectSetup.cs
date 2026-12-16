#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class NightLanternProjectSetup
{
    private const string ScenePath = "Assets/Scenes/Main.unity";
    private const string SetupKey = "NightLantern.ProjectSetup.v1";

    static NightLanternProjectSetup()
    {
        EditorApplication.delayCall += EnsureProjectIsReady;
    }

    [MenuItem("Tools/Night Lantern/Open ready-to-play scene")]
    private static void OpenReadyToPlayScene()
    {
        EnsureProjectIsReady();
        if (File.Exists(ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }

    private static void EnsureProjectIsReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += EnsureProjectIsReady;
            return;
        }

        ConfigureArtImporters();
        EnsureMainScene();
        ConfigurePlayerDefaults();
    }

    private static void ConfigureArtImporters()
    {
        string[] paths =
        {
            "Assets/Resources/Art/night-garden-background.jpg",
            "Assets/Resources/Art/lantern-character.png",
            "Assets/Resources/Art/firefly.png",
            "Assets/Resources/Art/raindrop-hazard.png",
            "Assets/Resources/Art/ui-button.png"
        };

        bool changed = false;
        foreach (string path in paths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                continue;
            }

            bool hasAlpha = path.EndsWith(".png");
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (importer.alphaIsTransparency != hasAlpha)
            {
                importer.alphaIsTransparency = hasAlpha;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                changed = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }
            if (importer.spritePixelsPerUnit != 100f)
            {
                importer.spritePixelsPerUnit = 100f;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
                changed = false;
            }
        }
    }

    private static void EnsureMainScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        if (!File.Exists(ScenePath))
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("Night Lantern Game");
            root.AddComponent<NightLanternGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("Night Lantern: created the ready-to-play Main scene.");
        }

        EditorBuildSettingsScene[] currentScenes = EditorBuildSettings.scenes;
        bool found = false;
        bool sceneEnabledChanged = false;
        foreach (EditorBuildSettingsScene scene in currentScenes)
        {
            if (scene.path == ScenePath)
            {
                found = true;
                if (!scene.enabled)
                {
                    scene.enabled = true;
                    sceneEnabledChanged = true;
                }
            }
        }

        if (sceneEnabledChanged)
        {
            EditorBuildSettings.scenes = currentScenes;
        }

        if (!found)
        {
            EditorBuildSettingsScene[] nextScenes = new EditorBuildSettingsScene[currentScenes.Length + 1];
            for (int i = 0; i < currentScenes.Length; i++)
            {
                nextScenes[i] = currentScenes[i];
            }
            nextScenes[nextScenes.Length - 1] = new EditorBuildSettingsScene(ScenePath, true);
            EditorBuildSettings.scenes = nextScenes;
        }
    }

    private static void ConfigurePlayerDefaults()
    {
        if (EditorPrefs.GetBool(SetupKey, false))
        {
            return;
        }

        PlayerSettings.companyName = "Moonlit Games";
        PlayerSettings.productName = "Night Lantern";
        PlayerSettings.defaultScreenWidth = 720;
        PlayerSettings.defaultScreenHeight = 1280;
        PlayerSettings.runInBackground = true;
        EditorPrefs.SetBool(SetupKey, true);
    }
}
#endif
