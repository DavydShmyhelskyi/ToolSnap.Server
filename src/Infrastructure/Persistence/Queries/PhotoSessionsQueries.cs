using Application.Common.Interfaces.Queries;
using Domain.Models.DetectedTools;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolTransfers;
using Domain.Models.Vehicles;
using Domain.Models.PhotoSessions;
using Domain.Models.Users;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class PhotoSessionsQueries(ApplicationDbContext context) : IPhotoSessionsQueries
    {
        public async Task<IReadOnlyList<PhotoSession>> GetAllAsync(CancellationToken cancellationToken)
        {
            return await context.PhotoSessions.AsNoTracking().ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<PhotoSession>> GetByIdsAsync(
            IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
        {
            var wanted = ids.Select(x => new PhotoSessionId(x)).ToList();
            return await context.PhotoSessions.Where(s => wanted.Contains(s.Id)).ToListAsync(cancellationToken);
        }

        public async Task<(IReadOnlyList<PhotoSession> Rows, int Total)> GetChunkAsync(
            int from, int take, string sort, bool descending, CancellationToken cancellationToken)
        {
            IQueryable<PhotoSession> query = context.PhotoSessions;
            var ordered = sort switch
            {
                "createdAt" => descending ? query.OrderByDescending(s => s.CreatedAt) : query.OrderBy(s => s.CreatedAt),
                "latitude" => descending ? query.OrderByDescending(s => s.Latitude) : query.OrderBy(s => s.Latitude),
                "longitude" => descending ? query.OrderByDescending(s => s.Longitude) : query.OrderBy(s => s.Longitude),
                _ => descending ? query.OrderByDescending(s => s.Id) : query.OrderBy(s => s.Id)
            };
            // Однакові значення не мають перестрибувати між порціями.
            var rows = await ordered.ThenBy(s => s.Id).Skip(from).Take(take).ToListAsync(cancellationToken);
            return (rows, await query.CountAsync(cancellationToken));
        }

        public async Task<Option<PhotoSession>> GetByIdAsync(PhotoSessionId photoSessionId, CancellationToken cancellationToken)
        {
            var photoSession = await context.PhotoSessions.FirstOrDefaultAsync(ps => ps.Id == photoSessionId, cancellationToken);
            return photoSession != null ? Option<PhotoSession>.Some(photoSession) : Option<PhotoSession>.None;
        }

        // Інструмент чи техніку беремо з доказу дії; для старих сесій без доказу — з видачі,
        // що посилається на розпізнане в сесії.
        public async Task<IReadOnlyDictionary<Guid, PhotoSessionSubject>> GetSubjectsAsync(
            IReadOnlyList<PhotoSession> sessions, CancellationToken cancellationToken)
        {
            var ids = sessions.Select(s => s.Id.Value).ToList();
            var sessionIds = sessions.Select(s => s.Id).ToList();

            var evidence = await context.ActionEvidence.AsNoTracking()
                .Where(e => e.PhotoSessionId != null && ids.Contains(e.PhotoSessionId.Value))
                .ToListAsync(cancellationToken);

            var detected = await context.DetectedTools.AsNoTracking()
                .Where(d => sessionIds.Contains(d.PhotoSessionId))
                .Select(d => new { d.Id, d.PhotoSessionId })
                .ToListAsync(cancellationToken);
            var detectedIds = detected.Select(d => d.Id).ToList();

            // Читаємо лише видачі, закріплення й передачі, на які посилаються саме ці сесії.
            var subjects = evidence.Select(e => e.SubjectId).Distinct().ToList();
            var toolAssignmentIds = subjects.Select(x => new ToolAssignmentId(x)).ToList();
            var toolTransferIds = subjects.Select(x => new ToolTransferId(x)).ToList();
            var vehicleAssignmentIds = subjects.Select(x => new VehicleAssignmentId(x)).ToList();
            var vehicleTransferIds = subjects.Select(x => new VehicleTransferId(x)).ToList();

            var toolOfSubject = new Dictionary<Guid, Guid>();
            foreach (var row in await context.ToolAssignments.AsNoTracking()
                         .Where(a => toolAssignmentIds.Contains(a.Id))
                         .Select(a => new { a.Id, a.ToolId }).ToListAsync(cancellationToken))
                toolOfSubject[row.Id.Value] = row.ToolId.Value;
            foreach (var row in await context.ToolTransfers.AsNoTracking()
                         .Where(t => toolTransferIds.Contains(t.Id))
                         .Select(t => new { t.Id, t.ToolAssignment!.ToolId }).ToListAsync(cancellationToken))
                toolOfSubject[row.Id.Value] = row.ToolId.Value;

            var vehicleOfSubject = new Dictionary<Guid, Guid>();
            foreach (var row in await context.VehicleAssignments.AsNoTracking()
                         .Where(a => vehicleAssignmentIds.Contains(a.Id))
                         .Select(a => new { a.Id, a.VehicleId }).ToListAsync(cancellationToken))
                vehicleOfSubject[row.Id.Value] = row.VehicleId.Value;
            foreach (var row in await context.VehicleTransfers.AsNoTracking()
                         .Where(t => vehicleTransferIds.Contains(t.Id))
                         .Select(t => new { t.Id, t.Assignment!.VehicleId }).ToListAsync(cancellationToken))
                vehicleOfSubject[row.Id.Value] = row.VehicleId.Value;

            var ofSessions = detectedIds.ToHashSet();
            var returnedIds = detectedIds.Select(x => (DetectedToolId?)x).ToList();
            var ofDetected = new Dictionary<Guid, (Guid Tool, Guid User)>();
            foreach (var a in await context.ToolAssignments.AsNoTracking()
                         .Where(a => detectedIds.Contains(a.TakenDetectedToolId)
                                     || returnedIds.Contains(a.ReturnedDetectedToolId))
                         .Select(a => new { a.TakenDetectedToolId, a.ReturnedDetectedToolId, a.ToolId, a.UserId })
                         .ToListAsync(cancellationToken))
            {
                if (ofSessions.Contains(a.TakenDetectedToolId))
                    ofDetected[a.TakenDetectedToolId.Value] = (a.ToolId.Value, a.UserId.Value);
                if (a.ReturnedDetectedToolId is { } returned)
                    ofDetected[returned.Value] = (a.ToolId.Value, a.UserId.Value);
            }

            var evidenceOf = evidence.ToLookup(e => e.PhotoSessionId!.Value);
            var detectedOf = detected.ToLookup(d => d.PhotoSessionId);
            return sessions.ToDictionary(s => s.Id.Value, s =>
            {
                var own = evidenceOf[s.Id.Value].ToList();
                var issued = detectedOf[s.Id].Where(d => ofDetected.ContainsKey(d.Id.Value))
                    .Select(d => ((Guid Tool, Guid User)?)ofDetected[d.Id.Value])
                    .FirstOrDefault();
                var tool = own.Select(e => toolOfSubject.TryGetValue(e.SubjectId, out var id) ? id : (Guid?)null)
                    .FirstOrDefault(id => id is not null) ?? issued?.Tool;
                var vehicle = own.Select(e => vehicleOfSubject.TryGetValue(e.SubjectId, out var id) ? id : (Guid?)null)
                    .FirstOrDefault(id => id is not null);
                return new PhotoSessionSubject(s.UserId ?? own.FirstOrDefault()?.UserId ?? issued?.User, tool, vehicle);
            });
        }

        public async Task<IReadOnlyList<PhotoSession>> GetByUserIdAsync(UserId userId, CancellationToken cancellationToken)
        {
            // Assignments reference detections (taken/returned), not the other way
            // around - the old dt.ToolAssignment navigation went over a dead shadow
            // FK that was never written and matched nothing.
            return await context.PhotoSessions
                .Where(ps => context.ToolAssignments.Any(ta =>
                    ta.UserId == userId &&
                    ps.DetectedTools.Any(dt =>
                        dt.Id == ta.TakenDetectedToolId ||
                        dt.Id == ta.ReturnedDetectedToolId)))
                .ToListAsync(cancellationToken);
        }

    }
}