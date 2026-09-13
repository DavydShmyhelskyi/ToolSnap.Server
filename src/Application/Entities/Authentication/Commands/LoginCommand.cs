using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Entities.Authentication.Exceptions;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Authentication.Commands
{
    public record LoginCommand : IRequest<Either<AuthenticationException, AuthenticationResult>>
    {
        public required string Email { get; init; }
        public required string Password { get; init; }
    }

    public record AuthenticationResult(
        User User,
        string AccessToken,
        string RefreshToken);

    public class LoginCommandHandler(
        IUsersQueries usersQueries,
        IUsersRepository usersRepository,
        IRolesQueries rolesQueries,
        IJwtTokenGenerator jwtTokenGenerator,
        JwtSettings jwtSettings)
        : IRequestHandler<LoginCommand, Either<AuthenticationException, AuthenticationResult>>
    {
        public async Task<Either<AuthenticationException, AuthenticationResult>> Handle(
            LoginCommand request,
            CancellationToken cancellationToken)
        {
            var userOption = await usersQueries.GetByEmailAsync(request.Email, cancellationToken);

            if (userOption.IsNone)
                return new InvalidCredentialsException();

            var user = userOption.Match(u => u, () => throw new InvalidOperationException());

            if (!user.VerifyPassword(request.Password))
                return new InvalidCredentialsException();

            if (!user.IsActive)
                return new UserNotActiveException(user.Id);

            var roleOption = await rolesQueries.GetByIdAsync(user.RoleId, cancellationToken);

            if (roleOption.IsNone)
                return new RoleNotFoundForAuthenticationException(user.RoleId);

            var roleName = roleOption.Match(r => r.Title, () => "User");

            var accessToken = jwtTokenGenerator.GenerateAccessToken(user, roleName);
            var refreshToken = jwtTokenGenerator.GenerateRefreshToken();

            user.SetRefreshToken(
                refreshToken,
                DateTime.UtcNow.AddDays(jwtSettings.RefreshTokenExpirationDays));

            // GetByEmailAsync повертає відстежувану сутність, тому звичайного
            // SaveChanges досить, щоб refresh-токен потрапив у БД.
            await usersRepository.SaveChangesAsync(cancellationToken);

            return new AuthenticationResult(user, accessToken, refreshToken);
        }
    }
}