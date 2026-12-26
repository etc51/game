using System;
using System.IO;
using UnityEngine;

namespace SovereignVector.Core
{
    // JSON-сохранения без внешних пакетов. Путь по умолчанию:
    // Application.persistentDataPath/Saves/<слот>.json.
    public sealed class SaveService
    {
        public SaveService()
        {
            SaveDirectory = Path.Combine(Application.persistentDataPath, "Saves");
        }

        // Явный каталог предназначен для тестов и переносимых инструментов.
        public SaveService(string saveDirectory)
        {
            if (string.IsNullOrEmpty(saveDirectory))
                throw new ArgumentException("Каталог сохранений не задан.", "saveDirectory");
            SaveDirectory = saveDirectory;
        }

        public string SaveDirectory { get; private set; }

        public bool Save(CampaignState state, string slot, out string reason)
        {
            reason = string.Empty;
            if (state == null)
            {
                reason = "Нельзя сохранить пустое состояние кампании.";
                return false;
            }
            if (!IsValidSlot(slot))
            {
                reason = "Имя слота должно содержать только буквы, цифры, дефис и подчёркивание.";
                return false;
            }

            try
            {
                state.SaveVersion = CampaignState.CurrentSaveVersion;
                state.ClampIndices();
                Directory.CreateDirectory(SaveDirectory);
                string json = JsonUtility.ToJson(state, true);
                File.WriteAllText(GetPath(slot), json);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                reason = "Не удалось сохранить кампанию: " + exception.Message;
                return false;
            }
        }

        public bool TryLoad(string slot, out CampaignState state, out string reason)
        {
            state = null;
            reason = string.Empty;
            if (!IsValidSlot(slot))
            {
                reason = "Имя слота должно содержать только буквы, цифры, дефис и подчёркивание.";
                return false;
            }

            try
            {
                string path = GetPath(slot);
                if (!File.Exists(path))
                {
                    reason = "Файл сохранения не найден.";
                    return false;
                }
                string json = File.ReadAllText(path);
                state = JsonUtility.FromJson<CampaignState>(json);
                if (state == null)
                {
                    reason = "Файл не содержит состояние кампании.";
                    return false;
                }
                if (state.SaveVersion != CampaignState.CurrentSaveVersion)
                {
                    reason = "Версия сохранения не поддерживается этим ядром.";
                    state = null;
                    return false;
                }
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            {
                reason = "Не удалось загрузить кампанию: " + exception.Message;
                state = null;
                return false;
            }
        }

        public string GetPath(string slot)
        {
            if (!IsValidSlot(slot))
                throw new ArgumentException("Недопустимое имя слота сохранения.", "slot");
            return Path.Combine(SaveDirectory, slot + ".json");
        }

        private static bool IsValidSlot(string slot)
        {
            if (string.IsNullOrEmpty(slot) || slot.Length > 48)
                return false;
            for (int i = 0; i < slot.Length; i++)
            {
                char value = slot[i];
                if (!char.IsLetterOrDigit(value) && value != '-' && value != '_')
                    return false;
            }
            return true;
        }
    }
}
