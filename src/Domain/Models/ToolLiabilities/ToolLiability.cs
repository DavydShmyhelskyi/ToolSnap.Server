using Domain.Models.ToolAssignments;
using Domain.Models.Users;

namespace Domain.Models.ToolLiabilities
{
    public class ToolLiability
    {
        public ToolLiabilityId Id { get; }
        // company_id прибрано: компанія виводиться через ToolAssignment.Tool.CompanyId (3НФ).

        // Інструмент і час видачі НЕ дублюються: і те, і те виводиться через
        // призначення (tool_id / assigned_at прибрано — транзитивні залежності).
        public ToolAssignmentId ToolAssignmentId { get; }

        // Знімок носія відповідальності: assignment.UserId змінюється при
        // передачі, а борг лишається за тим, хто його взяв.
        public UserId UserId { get; }

        // Знімок ціни на момент видачі: tools.Price змінюється при переоцінці.
        public decimal PriceAtAssignment { get; }

        public ToolLiabilityStatus Status { get; private set; }

        // Сума до відшкодування при пошкодженні/втраті (може бути меншою за ціну).
        public decimal? CompensationAmount { get; private set; }
        public string? Note { get; private set; }

        // Момент створення запису: для першого зобовʼязання збігається з
        // призначенням, але після передачі — ні, тому це власний факт.
        public DateTime CreatedAt { get; }
        public DateTime? ClosedAt { get; private set; }

        // computed — not persisted
        public bool IsOpen => ClosedAt == null;

        /// <summary>Відкритий борг після повернення/втрати — те, що треба стягнути.</summary>
        public bool IsDebt => ClosedAt == null
            && Status is ToolLiabilityStatus.Damaged or ToolLiabilityStatus.Lost;

        // navigation properties
        public ToolAssignment? ToolAssignment { get; private set; }
        public User? User { get; private set; }
        public ICollection<ToolLiabilityClaim> Claims { get; private set; } = [];

        // computed — not persisted
        public ToolLiabilityClaim? LatestClaim => Claims.OrderByDescending(c => c.SubmittedAt).FirstOrDefault();
        public ToolLiabilityClaim? PendingClaim => Claims.FirstOrDefault(c => c.IsPending);

        private ToolLiability(
            ToolLiabilityId id,
            ToolAssignmentId toolAssignmentId,
            UserId userId,
            decimal priceAtAssignment,
            ToolLiabilityStatus status,
            decimal? compensationAmount,
            string? note,
            DateTime createdAt,
            DateTime? closedAt)
        {
            Id = id;
            ToolAssignmentId = toolAssignmentId;
            UserId = userId;
            PriceAtAssignment = priceAtAssignment;
            Status = status;
            CompensationAmount = compensationAmount;
            Note = note;
            CreatedAt = createdAt;
            ClosedAt = closedAt;
        }

        public static ToolLiability New(
            ToolAssignmentId toolAssignmentId,
            UserId userId,
            decimal priceAtAssignment)
        {
            return new ToolLiability(
                ToolLiabilityId.New(),
                toolAssignmentId,
                userId,
                priceAtAssignment,
                ToolLiabilityStatus.Open,
                compensationAmount: null,
                note: null,
                createdAt: DateTime.UtcNow,
                closedAt: null);
        }

        /// <summary>Борг, доданий адміністратором вручну (пошкоджено або втрачено).</summary>
        public static ToolLiability NewDebt(
            ToolAssignmentId toolAssignmentId,
            UserId userId,
            decimal priceAtAssignment,
            ToolLiabilityStatus status,
            decimal? compensationAmount,
            string? note)
        {
            var liability = New(toolAssignmentId, userId, priceAtAssignment);
            if (status == ToolLiabilityStatus.Lost)
                liability.MarkLost(compensationAmount, note);
            else
                liability.MarkDamaged(compensationAmount, note);
            return liability;
        }

        /// <summary>Повідомлення про пошкодження: чекає на рішення адміністратора.</summary>
        public void ReportDamage(string? note)
        {
            Status = ToolLiabilityStatus.DamageReported;
            CompensationAmount = null;
            Note = note?.Trim();
            ClosedAt = null;
        }

        /// <summary>Адміністратор не підтвердив пошкодження: боргу немає.</summary>
        public void RejectDamage(string? note)
        {
            Status = ToolLiabilityStatus.Returned;
            Note = note ?? Note;
            ClosedAt = DateTime.UtcNow;
        }

        /// <summary>Виправлення суми чи примітки вже оформленого запису.</summary>
        public void Edit(decimal compensationAmount, string? note)
        {
            CompensationAmount = compensationAmount;
            Note = note;
        }

        /// <summary>Запис про борг скасовано, а інструмент ще на руках.</summary>
        public void RevertToOpen()
        {
            Status = ToolLiabilityStatus.Open;
            CompensationAmount = null;
            Note = null;
            ClosedAt = null;
        }

        /// <summary>Інструмент повернуто справним.</summary>
        public void CloseAsReturned()
        {
            Status = ToolLiabilityStatus.Returned;
            ClosedAt = DateTime.UtcNow;
        }

        /// <summary>Видачу скасовано як помилкову: відповідальності немає, суми теж.</summary>
        public void CloseAsCancelled()
        {
            Status = ToolLiabilityStatus.Cancelled;
            CompensationAmount = null;
            ClosedAt = DateTime.UtcNow;
        }

        /// <summary>Інструмент передано іншому працівнику: борг переходить на нове зобовʼязання.</summary>
        public void CloseAsTransferred()
        {
            Status = ToolLiabilityStatus.Transferred;
            ClosedAt = DateTime.UtcNow;
        }

        /// <summary>Повернуто пошкодженим — запис лишається відкритим як борг.</summary>
        public void MarkDamaged(decimal? compensationAmount, string? note)
        {
            Status = ToolLiabilityStatus.Damaged;
            CompensationAmount = compensationAmount ?? PriceAtAssignment;
            Note = note;
            ClosedAt = null;
        }

        /// <summary>Не повернуто / загублено — запис лишається відкритим як борг.</summary>
        public void MarkLost(decimal? compensationAmount, string? note)
        {
            Status = ToolLiabilityStatus.Lost;
            CompensationAmount = compensationAmount ?? PriceAtAssignment;
            Note = note;
            ClosedAt = null;
        }

        /// <summary>Працівник відшкодував збиток.</summary>
        public void Compensate(decimal? amount, string? note)
        {
            Status = ToolLiabilityStatus.Compensated;
            CompensationAmount = amount ?? CompensationAmount ?? PriceAtAssignment;
            Note = note ?? Note;
            ClosedAt = DateTime.UtcNow;
            PendingClaim?.Accept();
        }

        /// <summary>Компанія списала збиток.</summary>
        public void WriteOff(string? note)
        {
            Status = ToolLiabilityStatus.WrittenOff;
            Note = note ?? Note;
            ClosedAt = DateTime.UtcNow;
            PendingClaim?.Accept();
        }
    }
}
