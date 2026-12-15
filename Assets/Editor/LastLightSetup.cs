using System.IO;
using System.Linq;
using LastLight.Core;
using LastLight.Game;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>Batch-mode helpers: TMP essentials import, scene setup, Windows build.</summary>
    public static class LastLightSetup
    {
        const string TmpPackage = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
        const string ScenePath = "Assets/Scenes/LastLight.unity";
        const string CampaignPath = "Assets/Resources/Campaign.asset";
        const string ArtDir = "Assets/Resources/Art";
        const string BuildPath = "Build/Windows/LastLight.exe";

        [MenuItem("Last Light/1. Import TMP Essentials")]
        public static void ImportTmp()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                Debug.Log("[LastLight] TMP essentials already present");
                return;
            }
            string full = Path.GetFullPath(TmpPackage);
            Debug.Log("[LastLight] importing " + full + " exists=" + File.Exists(full));
            AssetDatabase.ImportPackage(full, false);
            AssetDatabase.Refresh();
        }

        [MenuItem("Last Light/2. Setup Scene")]
        public static void Setup()
        {
            ConfigureTextures();
            var campaign = WriteCampaign();
            BuildScene(campaign);
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[LastLight] setup done");
        }

        [MenuItem("Last Light/3. Build Windows")]
        public static void Build()
        {
            Setup();
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[LastLight] build {s.result}: {s.totalErrors} errors, {s.totalSize / (1024 * 1024)} MB, {s.totalTime}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        static CampaignAsset WriteCampaign()
        {
            var asset = AssetDatabase.LoadAssetAtPath<CampaignAsset>(CampaignPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<CampaignAsset>();
                AssetDatabase.CreateAsset(asset, CampaignPath);
            }
            asset.data = DefaultCampaign.Create();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static void BuildScene(CampaignAsset campaign)
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.cullingMask = 0;

            var rootGo = new GameObject("GameRoot");
            var root = rootGo.AddComponent<GameRoot>();
            root.campaign = campaign;
            root.titleArt = Tex("title");
            root.seaNightArt = Tex("sea_night");
            root.seaNightBArt = Tex("sea_night_b");
            root.dawnArt = Tex("dawn");
            root.serif = Font("PTSerif-Regular");
            root.serifBold = Font("PTSerif-Bold");
            root.serifItalic = Font("PTSerif-Italic");
            root.mono = Font("PTMono-Regular");
            root.keepShaders = new[]
                {
                    Shader.Find("TextMeshPro/Mobile/Distance Field"),
                    Shader.Find("TextMeshPro/Distance Field"),
                    Shader.Find("UI/Default")
                }
                .Where(x => x != null).ToArray();
            Debug.Log("[LastLight] shaders kept: " + string.Join(", ", root.keepShaders.Select(x => x.name)));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static Texture2D Tex(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtDir}/{name}.png");
            if (t == null) Debug.LogError("[LastLight] missing art " + name);
            return t;
        }

        static Font Font(string name)
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>($"Assets/Resources/Fonts/{name}.ttf");
            if (f == null) Debug.LogError("[LastLight] missing font " + name);
            return f;
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Konstantin Taranenko";
            PlayerSettings.productName = "Last Light";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
        }
    }
}
