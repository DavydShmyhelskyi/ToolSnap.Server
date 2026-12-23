using Domain.Models.Files;
using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.Tools;
using Domain.Models.Users;

namespace Domain.Models.ToolAssignments
{
    public class ToolAssignment
    {
        public ToolAssignmentId Id { get; }
        // company_id прибрано: компанія виводиться через Tool.CompanyId (3НФ).
        public DetectedToolId TakenDetectedToolId { get; set; }
        public DetectedToolId? ReturnedDetectedToolId { get; set; }
        public ToolId ToolId { get; private set; }
        public UserId UserId { get; private set; }
        public LocationId TakenLocationId { get; private set; }
        public LocationId? ReturnedLocationId { get; private set; }
        public DateTime TakenAt { get; }
        public DateTime? ReturnedAt { get; private set; }
        public DateTime? DueAt { get; private set; }
        public DateTime? ReminderSentAt { get; private set; }

        // Повернення з пошкодженням: сама ознака, опис і (необов'язково) фото.
        // Грошовий бік справи лишається в ToolLiability.
        public bool IsDamaged { get; private set; }
        public string? DamageNote { get; private set; }
        public StoredFileId? DamagePhotoFileId { get; private set; }

        // Помилкова видача: її не видаляють, а скасовують — хто, коли й чому.
        public DateTime? CancelledAt { get; private set; }
        public UserId? CancelledByUserId { get; private set; }
        public string? CancelReason { get; private set; }

        // computed — not persisted
        public bool IsOverdue => DueAt.HasValue && ReturnedAt == null && DueAt.Value < DateTime.UtcNow;

        // navigation properties
        public Tool? Tool { get; private set; }
        public User? User { get; private set; }
        public DetectedTool? TakenDetectedTool { get; private set; }
        public DetectedTool? ReturnedDetectedTool { get; private set; }
        public Location? TakenLocation { get; private set; }
        public Location? ReturnedLocation { get; private set; }
        public StoredFile? DamagePhoto { get; private set; }

        private ToolAssignment(
            ToolAssignmentId id,
            DetectedToolId takenDetectedToolId,
            DetectedToolId? returnedDetectedToolId,
            ToolId toolId,
            UserId userId,
            LocationId takenLocationId,
            LocationId? returnedLocationId,
            DateTime takenAt,
            DateTime? returnedAt,
            DateTime? dueAt,
            DateTime? reminderSentAt)
        {
            Id = id;
            TakenDetectedToolId = takenDetectedToolId;
            ReturnedDetectedToolId = returnedDetectedToolId;
            ToolId = toolId;
            UserId = userId;
            TakenLocationId = takenLocationId;
            ReturnedLocationId = returnedLocationId;
            TakenAt = takenAt;
            ReturnedAt = returnedAt;
            DueAt = dueAt;
            ReminderSentAt = reminderSentAt;
        }

        public static ToolAssignment New(
            DetectedToolId takenDetectedToolId,
            ToolId toolId,
            UserId userId,
            LocationId takenLocationId,
            DateTime takenAt,
            DateTime? dueAt = null)
        {
            return new ToolAssignment(
                ToolAssignmentId.New(),
                takenDetectedToolId, null,
                toolId, userId,
                takenLocationId, null,
                takenAt, null,
                dueAt, null);
        }

        public void Return(LocationId returnedLocationId, DetectedToolId returnedDetectedToolId, DateTime? at = null)
        {
            ReturnedLocationId = returnedLocationId;
            ReturnedDetectedToolId = returnedDetectedToolId;
            // Годинник телефона може відставати: раніше за видачу повернути не можна.
            ReturnedAt = at is null ? DateTime.UtcNow : at < TakenAt ? TakenAt : at;
        }

        /// <summary>
        /// Видача закривається, інструмент «повертається» туди, звідки його взяли.
        /// Ні поверненням, ні використанням у статистиці це не вважається.
        /// </summary>
        public void Cancel(UserId by, string reason)
        {
            var now = DateTime.UtcNow;
            ReturnedAt = now;
            ReturnedLocationId = TakenLocationId;
            CancelledAt = now;
            CancelledByUserId = by;
            CancelReason = reason.Trim();
        }

        /// <summary>Позначає повернення як пошкоджене (після <see cref="Return"/>).</summary>
        public void MarkDamaged(string? note)
        {
            IsDamaged = true;
            DamageNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        }

        public void AttachDamagePhoto(StoredFileId fileId) => DamagePhotoFileId = fileId;

        /// <summary>Тека у сховищі для фото пошкодження цього призначення.</summary>
        public static string DamageStoragePrefix(ToolAssignmentId id) => $"damages/{id.Value}";

        public void Transfer(UserId newUserId)
        {
            UserId = newUserId;
            // Новому власникові про термін ще не нагадували.
            ReminderSentAt = null;
        }

        public void SetDue(DateTime dueAt)
        {
            if (DueAt != dueAt) ReminderSentAt = null;
            DueAt = dueAt;
        }

        /// <summary>Ключ нагадування: інший термін чи інша людина — інше нагадування.</summary>
        public string ReminderKey => $"deadline:{Id.Value:N}:{DueAt:yyyyMMddHHmm}:{UserId.Value:N}";

        public void ClearDue()
        {
            DueAt = null;
            ReminderSentAt = null;
        }

        public void MarkReminderSent() => ReminderSentAt = DateTime.UtcNow;
    }
}