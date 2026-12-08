using Domain.Models.Files;

namespace Domain.Models.ToolLiabilities
{
    /// <summary>
    /// Заявка працівника про відшкодування боргу: квитанція та опис.
    /// Відхилена заявка лишається в історії, працівник може подати нову.
    /// </summary>
    public class ToolLiabilityClaim
    {
        public ToolLiabilityClaimId Id { get; }
        public ToolLiabilityId ToolLiabilityId { get; }
        public StoredFileId ReceiptFileId { get; }
        public string Description { get; }
        public ToolLiabilityClaimStatus Status { get; private set; }
        public DateTime SubmittedAt { get; }
        public DateTime? ResolvedAt { get; private set; }
        public string? ResolutionNote { get; private set; }

        // computed — not persisted
        public bool IsPending => Status == ToolLiabilityClaimStatus.Pending;

        // navigation properties
        public StoredFile? Receipt { get; private set; }

        private ToolLiabilityClaim(
            ToolLiabilityClaimId id,
            ToolLiabilityId toolLiabilityId,
            StoredFileId receiptFileId,
            string description,
            ToolLiabilityClaimStatus status,
            DateTime submittedAt,
            DateTime? resolvedAt,
            string? resolutionNote)
        {
            Id = id;
            ToolLiabilityId = toolLiabilityId;
            ReceiptFileId = receiptFileId;
            Description = description;
            Status = status;
            SubmittedAt = submittedAt;
            ResolvedAt = resolvedAt;
            ResolutionNote = resolutionNote;
        }

        public static ToolLiabilityClaim New(
            ToolLiabilityId toolLiabilityId,
            StoredFileId receiptFileId,
            string description) =>
            new(
                ToolLiabilityClaimId.New(),
                toolLiabilityId,
                receiptFileId,
                description.Trim(),
                ToolLiabilityClaimStatus.Pending,
                DateTime.UtcNow,
                resolvedAt: null,
                resolutionNote: null);

        public void Accept() => Resolve(ToolLiabilityClaimStatus.Accepted, null);

        public void Reject(string? note) => Resolve(ToolLiabilityClaimStatus.Rejected, note);

        private void Resolve(ToolLiabilityClaimStatus status, string? note)
        {
            Status = status;
            ResolutionNote = note;
            ResolvedAt = DateTime.UtcNow;
        }
    }

    public enum ToolLiabilityClaimStatus
    {
        Pending = 0,
        Accepted = 1,
        Rejected = 2
    }

    public sealed record ToolLiabilityClaimId(Guid Value)
    {
        public static ToolLiabilityClaimId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
