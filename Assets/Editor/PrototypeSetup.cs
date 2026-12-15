using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PrototypeSetup
{
    [MenuItem("Last Light/Create prototype scene")]
    public static void CreateScene()
    {
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Last Light").AddComponent<LastLight.HarborGame>();
        EditorSceneManager.SaveScene(scene,"Assets/Scenes/Harbor.unity");
        EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene("Assets/Scenes/Harbor.unity",true)};
        Debug.Log("LAST_LIGHT_SCENE_READY");
    }
}
