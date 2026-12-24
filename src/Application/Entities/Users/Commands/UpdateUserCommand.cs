using Application.Common.Security;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Users.Exceptions;
using Domain.Models.Roles;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    public record UpdateUserCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
        public required string FullName { get; init; }
        /// <summary>Для email, телефону й імені: <c>null</c> — не змінювати, порожнє — прибрати.</summary>
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public string? Username { get; init; }
        /// <summary><c>null</c> — залишити поточну роль.</summary>
        public Guid? RoleId { get; init; }
    }

    public class UpdateUserCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IRolesQueries rolesQueries,
        ICurrentUser currentUser,
        LoginAttempts attempts)
        : IRequestHandler<UpdateUserCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            UpdateUserCommand request,
            CancellationToken cancellationToken)
        {
            var id = new UserId(request.UserId);
            var entity = await queries.GetByIdAsync(id, cancellationToken);

            return await entity.MatchAsync(
                u => UpdateEntity(u, request, cancellationToken),
                () => new UserNotFoundException());
        }

        private async Task<Either<UserException, User>> UpdateEntity(
            User entity,
            UpdateUserCommand request,
            CancellationToken cancellationToken)
        {
            var roleId = request.RoleId.HasValue ? new RoleId(request.RoleId.Value) : entity.RoleId;

            if (!currentUser.IsSelf(entity)
                && !await currentUser.CanManageAsync(entity, rolesQueries, cancellationToken))
                return new UserActionForbiddenException("Ви не можете змінювати цього користувача.");

            if (roleId != entity.RoleId)
            {
                if (currentUser.IsSelf(entity))
                    return new UserActionForbiddenException("Власну роль змінити не можна.");

                var role = await rolesQueries.GetByIdAsync(roleId, cancellationToken);
                if (role.IsNone)
                    return new RoleNotFoundForUserException(roleId);

                if (!role.Match(r => RoleNames.CanAssign(currentUser.Role, r.Title), () => false))
                    return new UserActionForbiddenException("Ви не можете призначити цю роль.");
            }

            var email = Changed(request.Email, entity.Email, value => value.Trim());
            var phone = Changed(request.Phone, entity.Phone, Logins.NormalizePhone);
            var username = Changed(request.Username, entity.Username, Logins.NormalizeUsername);

            // Інакше підтвердження листом можна було б обійти.
            if (currentUser.IsSelf(entity) && !string.Equals(email, entity.Email, StringComparison.OrdinalIgnoreCase))
                return new UserActionForbiddenException(
                    "Власну пошту змінюють у профілі: з паролем і листом підтвердження.");

            if (email is null && phone is null && username is null)
                return new LoginRequiredException();

            // Логінів не міняли — питати нічого, і межа не має заважати виправити ім'я.
            if ((email, phone, username) != (entity.Email, entity.Phone, entity.Username))
            {
                var askedBy = currentUser.Id?.Value ?? Guid.Empty;
                if (!attempts.TryAskIfTaken(askedBy))
                    return new TooManyPasswordAttemptsException(entity.Id);
                var taken = await queries.FindTakenLoginAsync(email, phone, username, entity.Id, cancellationToken);
                if (taken is not null)
                    return new LoginTakenException(taken.Value);
                attempts.WasFree(askedBy);
            }

            try
            {
                entity.Update(request.FullName, email, roleId);
                entity.SetLogins(username, phone);
                return await repository.UpdateAsync(entity, cancellationToken);
            }
            catch (Exception ex)
            {
                return new UnhandledUserException(entity.Id, ex);
            }
        }

        private static string? Changed(string? requested, string? current, Func<string, string?> normalize) =>
            requested is null ? current
            : string.IsNullOrWhiteSpace(requested) ? null
            : normalize(requested);
    }
}