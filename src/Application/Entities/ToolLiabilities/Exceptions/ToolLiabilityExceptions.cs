using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;

namespace Application.Entities.ToolLiabilities.Exceptions
{
    public abstract class ToolLiabilityException(ToolLiabilityId id, string message, Exception? innerException = null)
        : Exception(message, innerException)
    {
        public ToolLiabilityId ToolLiabilityId { get; } = id;
    }

    public class ToolLiabilityNotFoundException(ToolLiabilityId id)
        : ToolLiabilityException(id, $"Tool liability with id '{id}' was not found.");

    public class ToolLiabilityNotFoundForAssignmentException(ToolAssignmentId assignmentId)
        : ToolLiabilityException(ToolLiabilityId.Empty(), $"No open tool liability for assignment '{assignmentId}'.");

    // Закрите зобов'язання (повернуто/передано/відшкодовано/списано) вже не
    // можна ні пошкодити, ні погасити - інакше історія перестає бути історією.
    public class ToolLiabilityAlreadyClosedException(ToolLiabilityId id)
        : ToolLiabilityException(id, $"Tool liability '{id}' is already closed.");

    public class UnhandledToolLiabilityException(ToolLiabilityId id, Exception? innerException = null)
        : ToolLiabilityException(id, "Unexpected error occured", innerException);
}
