using System;
using System.IO;
using UnityEngine;

namespace RUSH.Saving
{
    public static class SaveSystem
    {
        private const string FileName = "save.json";

        public static SaveData Pending { get; private set; }

        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => Pending = null;

        public static bool TryRead(out SaveData data)
        {
            data = null;
            try
            {
                if (!File.Exists(FilePath))
                    return false;

                SaveData loaded = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (loaded == null || loaded.version != SaveData.CurrentVersion || string.IsNullOrEmpty(loaded.scene))
                {
                    Debug.LogWarning($"[SaveSystem] Unsupported save file: {FilePath}");
                    return false;
                }

                data = loaded;
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"[SaveSystem] Could not read the save file: {exception.Message}");
                return false;
            }
        }

        public static bool TryWrite(SaveData data)
        {
            string temporary = FilePath + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(data));
                if (File.Exists(FilePath))
                    File.Replace(temporary, FilePath, null);
                else
                    File.Move(temporary, FilePath);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"[SaveSystem] Could not write the save file: {exception.Message}");
                return false;
            }
        }

        public static void RequestLoad(SaveData data) => Pending = data;

        public static void ClearPending() => Pending = null;
    }
}
