using Application.Common.Interfaces.Repositories;
using Domain.Models.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class UserDevicesRepository(ApplicationDbContext context) : IUserDevicesRepository
    {
        public async Task RegisterAsync(
            UserId userId, UserSessionId? sessionId, string fcmToken, CancellationToken cancellationToken)
        {
            // Той самий ідентифікатор мають не більше ніж в одного пристрою.
            var sameToken = await context.DevicesByToken(fcmToken).ToListAsync(cancellationToken);
            var own = sessionId is null
                ? null
                : await context.UserDevices.FirstOrDefaultAsync(d => d.SessionId == sessionId, cancellationToken);

            var target = own ?? sameToken.FirstOrDefault(d => d.UserId == userId && d.SessionId == null);
            foreach (var other in sameToken.Where(d => d != target))
                context.UserDevices.Remove(other);
            // Спершу видалення, щоб не зіткнутись з унікальними індексами.
            await context.SaveChangesAsync(cancellationToken);

            if (target is null)
                await context.UserDevices.AddAsync(UserDevice.New(userId, sessionId, fcmToken), cancellationToken);
            else
                target.Update(userId, sessionId, fcmToken);

            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task RemoveForSessionAsync(UserSessionId sessionId, CancellationToken cancellationToken) =>
            await context.UserDevices.Where(d => d.SessionId == sessionId).ExecuteDeleteAsync(cancellationToken);

        public async Task<IReadOnlyList<UserDevice>> ActiveAsync(
            UserId userId, DateTime now, CancellationToken cancellationToken) =>
            await context.UserDevices
                .AsNoTracking()
                .Where(d => d.UserId == userId
                            && (d.SessionId == null
                                || context.UserSessions.Any(s => s.Id == d.SessionId
                                                                 && s.RevokedAt == null
                                                                 && s.ExpiresAt > now
                                                                 && !s.Disabled)))
                .OrderBy(d => d.UpdatedAt)
                .ToListAsync(cancellationToken);

        public async Task RemoveAsync(Guid deviceId, CancellationToken cancellationToken) =>
            await context.UserDevices.Where(d => d.Id == deviceId).ExecuteDeleteAsync(cancellationToken);
    }
}
