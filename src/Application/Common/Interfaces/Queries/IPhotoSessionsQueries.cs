using Domain.Models.PhotoSessions;
using Domain.Models.Users;
using LanguageExt;

namespace Application.Common.Interfaces.Queries
{
    /// <summary>Хто фотографував і що саме: для зрозумілих підписів сесії в панелі.</summary>
    public record PhotoSessionSubject(Guid? UserId, Guid? ToolId, Guid? VehicleId);

    public interface IPhotoSessionsQueries
    {
        Task<IReadOnlyList<PhotoSession>> GetAllAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<PhotoSession>> GetByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);

        /// <summary>Порція списку, відсортованого в базі, і скільки записів усього.</summary>
        /// <param name="sort">"id", "createdAt", "latitude" або "longitude".</param>
        Task<(IReadOnlyList<PhotoSession> Rows, int Total)> GetChunkAsync(
            int from, int take, string sort, bool descending, CancellationToken cancellationToken);

        Task<Option<PhotoSession>> GetByIdAsync(PhotoSessionId photoSessionId, CancellationToken cancellationToken);
        Task<IReadOnlyDictionary<Guid, PhotoSessionSubject>> GetSubjectsAsync(
            IReadOnlyList<PhotoSession> sessions, CancellationToken cancellationToken);
        Task<IReadOnlyList<PhotoSession>> GetByUserIdAsync(UserId userId, CancellationToken cancellationToken);
    }
}