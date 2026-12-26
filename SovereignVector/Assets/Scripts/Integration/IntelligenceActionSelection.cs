using System;
using SovereignVector.Intelligence;

namespace SovereignVector.Integration
{
    /// <summary>
    /// Параметры команды Intelligence, которые нельзя надёжно восстановить из AvailableIntelligenceAction.
    /// Adapter заполняет month/expectedRevision/commandId при первом Execute. Повтор того же selection
    /// с уже заполненным commandId является идемпотентным повтором команды.
    /// </summary>
    [Serializable]
    public sealed class IntelligenceActionSelection
    {
        public AvailableIntelligenceAction action;

        // Необязательный caller-provided ID: 1..80 безопасных символов. Если пусто, adapter создаёт SHA-256 ID.
        public string commandId;
        public int month;                 // 0 = взять текущий месяц при первом Execute.
        public int expectedRevision = -1; // <0 = взять текущую revision при первом Execute.

        public string targetId;           // actor:<ISO3> для dossier-операций.
        public string domain;             // ECONOMY/MILITARY/AI/SPACE/DIPLOMACY.
        public string operationId;        // CANCEL_OPERATION.
        public string incidentId;         // incident/verify/disclosure/correction.
        public string visitId;
        public string publicPosition;     // Метка без gameplay-эффекта.
        public bool explicitDecision;     // Обязательно true для DISCLOSE_INCIDENT.
    }
}
