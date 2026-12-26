using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace SovereignVector
{
    /// <summary>
    /// Optional systems are stored beside the Core save. Each payload is an independent
    /// JsonUtility snapshot, so adding one module does not change the Core save schema.
    /// </summary>
    [Serializable]
    public sealed class CampaignExtensionSaveData
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public string PlayerIso3 = string.Empty;
        public string DifficultyId = "Normal";
        public int SharedActionPointsRemaining = 3;
        // Canonical complete campaign snapshot. Core is duplicated here so all systems commit atomically.
        public string CoreJson = string.Empty;
        public string InternationalJson = string.Empty;
        public string IntelligenceJson = string.Empty;
        public string HonorsJson = string.Empty;
        public string OrbitalJson = string.Empty;
        public List<string> AppliedModuleActionIds = new List<string>();

        public void Normalize()
        {
            if (SchemaVersion <= 0) SchemaVersion = CurrentSchemaVersion;
            PlayerIso3 = PlayerIso3 ?? string.Empty;
            DifficultyId = string.IsNullOrWhiteSpace(DifficultyId) ? "Normal" : DifficultyId;
            SharedActionPointsRemaining = Mathf.Clamp(SharedActionPointsRemaining, 0, 3);
            CoreJson = CoreJson ?? string.Empty;
            InternationalJson = InternationalJson ?? string.Empty;
            IntelligenceJson = IntelligenceJson ?? string.Empty;
            HonorsJson = HonorsJson ?? string.Empty;
            OrbitalJson = OrbitalJson ?? string.Empty;
            if (AppliedModuleActionIds == null) AppliedModuleActionIds = new List<string>();
        }
    }

    public static class CampaignExtensionSaveService
    {
        private static readonly Regex SlotPattern = new Regex(@"^[\p{L}\p{N}_-]{1,48}$", RegexOptions.CultureInvariant);

        public static bool Save(string slot, CampaignExtensionSaveData data, out string reason)
        {
            reason = string.Empty;
            if (data == null)
            {
                reason = "Нет состояния расширений для сохранения.";
                return false;
            }
            if (!TryGetPath(slot, out string path, out reason)) return false;

            string temporary = path + ".tmp";
            try
            {
                data.Normalize();
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory)) throw new IOException("Save directory is empty.");
                Directory.CreateDirectory(directory);
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(temporary, json, new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
            {
                reason = "Не удалось сохранить дополнительные системы: " + exception.Message;
                TryDeleteTemporary(temporary);
                return false;
            }
        }

        public static bool TryLoad(string slot, string expectedPlayerIso3, out CampaignExtensionSaveData data, out string reason)
        {
            data = null;
            reason = string.Empty;
            if (!TryGetPath(slot, out string path, out reason)) return false;
            if (!File.Exists(path))
            {
                // Absence is not a successful snapshot load: the caller may explicitly use the legacy Core-only route.
                data = null;
                reason = "Файл дополнительных систем не найден.";
                return false;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Extension save is empty.");
                data = JsonUtility.FromJson<CampaignExtensionSaveData>(json);
                if (data == null) throw new InvalidDataException("Extension save could not be decoded.");
                data.Normalize();
                if (!string.IsNullOrEmpty(expectedPlayerIso3) && !string.IsNullOrEmpty(data.PlayerIso3) &&
                    !string.Equals(data.PlayerIso3, expectedPlayerIso3, StringComparison.OrdinalIgnoreCase))
                {
                    data = null;
                    reason = "Дополнительные системы принадлежат другой кампании.";
                    return false;
                }
                if (data.SchemaVersion > CampaignExtensionSaveData.CurrentSchemaVersion)
                {
                    data = null;
                    reason = "Версия дополнительных систем новее версии игры.";
                    return false;
                }
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
            {
                data = null;
                reason = "Не удалось загрузить дополнительные системы: " + exception.Message;
                return false;
            }
        }

        public static CampaignExtensionSaveData NewDefaults(string playerIso3)
        {
            return new CampaignExtensionSaveData { PlayerIso3 = playerIso3 ?? string.Empty };
        }

        public static bool Exists(string slot)
        {
            string path;
            string reason;
            return TryGetPath(slot, out path, out reason) && File.Exists(path);
        }

        private static bool TryGetPath(string slot, out string path, out string reason)
        {
            path = string.Empty;
            reason = string.Empty;
            if (string.IsNullOrWhiteSpace(slot) || !SlotPattern.IsMatch(slot))
            {
                reason = "Недопустимое имя слота дополнительных систем.";
                return false;
            }
            path = Path.Combine(Application.persistentDataPath, "Saves", slot + ".systems.json");
            return true;
        }

        private static void TryDeleteTemporary(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Preserve the original save error; a temporary file is not a campaign failure.
            }
        }
    }
}
