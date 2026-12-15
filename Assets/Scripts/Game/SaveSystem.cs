using System;
using System.IO;
using LastLight.Core;
using UnityEngine;

namespace LastLight.Game
{
    /// <summary>Контрольная точка в начале каждой ночи: JSON в persistentDataPath.</summary>
    public static class SaveSystem
    {
        public static string PathOnDisk => Path.Combine(Application.persistentDataPath, "save.json");

        public static bool Exists => File.Exists(PathOnDisk);

        public static void Save(SaveData data)
        {
            if (data == null) return;
            try
            {
                string tmp = PathOnDisk + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(PathOnDisk)) File.Delete(PathOnDisk);
                File.Move(tmp, PathOnDisk);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LastLight] save failed: " + e.Message);
            }
        }

        /// <summary>null, если файла нет или он повреждён.</summary>
        public static SaveData Load()
        {
            try
            {
                if (!Exists) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOnDisk));
                return d != null && d.IsValid ? d : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LastLight] load failed: " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            try { if (Exists) File.Delete(PathOnDisk); }
            catch (Exception e) { Debug.LogWarning("[LastLight] delete failed: " + e.Message); }
        }
    }
}
