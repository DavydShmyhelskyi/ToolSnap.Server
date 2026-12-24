using Domain.Models.DetectedTools;
using Domain.Models.Locations;
using Domain.Models.PhotoSessions;
using Domain.Models.ToolAssignments;
using Domain.Models.Tools;
using Domain.Models.Users;
using LanguageExt;
using System;
using System.Collections.Generic;
using System.Text;

namespace Application.Common.Interfaces.Queries
{
    public interface IToolAssignmentQueries
    {
        Task<IReadOnlyList<ToolAssignment>> GetAllAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetPageAsync(int skip, int take, CancellationToken cancellationToken);
        /// <summary>Історія з фільтром на сервері: <c>state</c> — issued, overdue, returned.</summary>
        Task<(IReadOnlyList<ToolAssignment> Page, int Total)> FilterAsync(
            Guid? toolId, Guid? userId, string? state, int skip, int take, CancellationToken cancellationToken);
        Task<int> CountAsync(CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetByIdAsync(ToolAssignmentId toolId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetAllByUserAsync(UserId userId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetNotReturnedByUserAsync(UserId userId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetAllByToolAsync(ToolId toolId, CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetActiveByToolAsync(ToolId toolId, CancellationToken cancellationToken);
        /// <summary>Коли інструмент повернули востаннє; скасовані видачі не рахуються.</summary>
        Task<DateTime?> LastReturnedAtAsync(ToolId toolId, CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetLastByToolAsync(ToolId toolId, CancellationToken cancellationToken);
        /// <summary>Останнє призначення кожного інструмента — з нього видно, де інструмент зараз.</summary>
        Task<IReadOnlyList<ToolAssignment>> GetLatestPerToolAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetAllByPhotoSessionAsync(PhotoSessionId locationId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetByRedFlaggedTakenDetectedToolAsync(DetectedToolId takenDetectedToolId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetByRedFlaggeReturnedDetectedToolAsync(DetectedToolId returnedDetectedToolId, CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetLastByRedFlaggedTakenDetectedToolAsync(DetectedToolId takenDetectedToolId, CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetLastByRedFlaggeReturnedDetectedToolAsync(DetectedToolId returnedDetectedToolId, CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetLastByUserAndToolAsync(UserId userId, ToolId toolId, CancellationToken cancellationToken);
        Task<Option<ToolAssignment>> GetActiveByUserAndToolAsync(UserId userId, ToolId toolId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetAllOverdueAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolAssignment>> GetDueSoonWithoutReminderAsync(DateTime threshold, CancellationToken cancellationToken);
        /// <summary>Видача ще не повернута й не скасована.</summary>
        /// <summary>Видача відкрита, за тією самою людиною, і термін після нагадування не міняли.</summary>
        Task<bool> IsReminderActualAsync(
            ToolAssignmentId id, UserId userId, string key, CancellationToken cancellationToken);
    }
}
