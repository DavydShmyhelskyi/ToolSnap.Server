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
    /// <summary>Працівника створює власник компанії або адміністратор; пароль генерує сервер.</summary>
    public record CreateUserCommand : IRequest<Either<UserException, CreatedUser>>
    {
        public required string FullName { get; init; }
        public required string Username { get; init; }
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public required Guid RoleId { get; init; }
        public required bool IsActive { get; init; } = true;
    }

    /// <param name="TemporaryPassword">Показується один раз: у базі лише його геш.</param>
    public record CreatedUser(User User, string TemporaryPassword);

    public class CreateUserCommandHandler(
        IUsersRepository repository,
        IUsersQueries queries,
        IRolesQueries rolesQueries,
        ICurrentUser currentUser,
        LoginAttempts attempts)
        : IRequestHandler<CreateUserCommand, Either<UserException, CreatedUser>>
    {
        public async Task<Either<UserException, CreatedUser>> Handle(
            CreateUserCommand request,
            CancellationToken cancellationToken)
        {
            var roleId = new RoleId(request.RoleId);

            // Перевірка існування Role
            var role = await rolesQueries.GetByIdAsync(roleId, cancellationToken);
            if (role.IsNone)
                return new RoleNotFoundForUserException(roleId);

            if (!role.Match(r => RoleNames.CanAssign(currentUser.Role, r.Title), () => false))
                return new UserActionForbiddenException("Ви не можете призначити цю роль.");

            var username = Logins.NormalizeUsername(request.Username);
            var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            var phone = string.IsNullOrWhiteSpace(request.Phone) ? null : Logins.NormalizePhone(request.Phone);

            var askedBy = currentUser.Id?.Value ?? Guid.Empty;
            if (!attempts.TryAskIfTaken(askedBy))
                return new TooManyPasswordAttemptsException(UserId.Empty());
            var taken = await queries.FindTakenLoginAsync(email, phone, username, null, cancellationToken);
            if (taken is not null)
                return new LoginTakenException(taken.Value);
            attempts.WasFree(askedBy);

            try
            {
                var password = Logins.TemporaryPassword();
                var user = User.New(request.FullName, email, roleId, password, request.IsActive);
                user.SetLogins(username, phone);
                user.SetTemporaryPassword(password);

                return new CreatedUser(await repository.AddAsync(user, cancellationToken), password);
            }
            catch (Exception ex)
            {
                return new UnhandledUserException(UserId.Empty(), ex);
            }
        }
    }
}
