using Application.Common.Interfaces.Queries;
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
            return await context.PhotoSessions.ToListAsync(cancellationToken);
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

            var toolAssignments = await context.ToolAssignments.AsNoTracking().ToListAsync(cancellationToken);
            var toolTransfers = await context.ToolTransfers.AsNoTracking().ToListAsync(cancellationToken);
            var vehicleAssignments = await context.VehicleAssignments.AsNoTracking().ToListAsync(cancellationToken);
            var vehicleTransfers = await context.VehicleTransfers.AsNoTracking().ToListAsync(cancellationToken);

            var toolOfAssignment = toolAssignments.ToDictionary(a => a.Id.Value, a => a.ToolId.Value);
            var toolOfSubject = new Dictionary<Guid, Guid>(toolOfAssignment);
            foreach (var t in toolTransfers)
                if (toolOfAssignment.TryGetValue(t.ToolAssignmentId.Value, out var tool))
                    toolOfSubject[t.Id.Value] = tool;

            var vehicleOfAssignment = vehicleAssignments.ToDictionary(a => a.Id.Value, a => a.VehicleId.Value);
            var vehicleOfSubject = new Dictionary<Guid, Guid>(vehicleOfAssignment);
            foreach (var t in vehicleTransfers)
                if (vehicleOfAssignment.TryGetValue(t.VehicleAssignmentId.Value, out var vehicle))
                    vehicleOfSubject[t.Id.Value] = vehicle;

            var ofDetected = new Dictionary<Guid, (Guid Tool, Guid User)>();
            foreach (var a in toolAssignments)
            {
                if (detectedIds.Contains(a.TakenDetectedToolId))
                    ofDetected[a.TakenDetectedToolId.Value] = (a.ToolId.Value, a.UserId.Value);
                if (a.ReturnedDetectedToolId is { } returned)
                    ofDetected[returned.Value] = (a.ToolId.Value, a.UserId.Value);
            }

            return sessions.ToDictionary(s => s.Id.Value, s =>
            {
                var own = evidence.Where(e => e.PhotoSessionId == s.Id.Value).ToList();
                var issued = detected.Where(d => d.PhotoSessionId == s.Id && ofDetected.ContainsKey(d.Id.Value))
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