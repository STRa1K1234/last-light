using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>Batch-mode helpers: TMP essentials import, scene setup, Windows build.</summary>
    public static class LastLightSetup
    {
        const string TmpPackage = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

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
    }
}
