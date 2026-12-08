using Application.Common.Interfaces;
using Application.Common.Interfaces.Authentication;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Entities.Authentication.Exceptions;
using Domain.Models.Companies;
using Domain.Models.Roles;
using Domain.Models.Users;
using LanguageExt;
using MediatR;

namespace Application.Entities.Authentication.Commands
{
    public record RegisterCommand : IRequest<Either<AuthenticationException, AuthenticationResult>>
    {
        public required string FullName { get; init; }
        public required string Email { get; init; }
        public required string Password { get; init; }

        // Реєстрація створює НОВУ компанію, а той, хто реєструється, стає її власником.
        // Якщо назву не задано, вона виводиться з email (лишається унікальною, бо
        // сам email унікальний глобально).
        public string? CompanyName { get; init; }
    }

    public class RegisterCommandHandler(
        IUsersRepository usersRepository,
        IUsersQueries usersQueries,
        IRolesQueries rolesQueries,
        ICompaniesRepository companiesRepository,
        IApplicationDbContext dbContext,
        IJwtTokenGenerator jwtTokenGenerator,
        JwtSettings jwtSettings)
        : IRequestHandler<RegisterCommand, Either<AuthenticationException, AuthenticationResult>>
    {
        public async Task<Either<AuthenticationException, AuthenticationResult>> Handle(
            RegisterCommand request,
            CancellationToken cancellationToken)
        {
            // Check if email already exists
            var existingUser = await usersQueries.GetByEmailAsync(request.Email, cancellationToken);
            
            if (existingUser.IsSome)
                return new EmailAlreadyExistsException(request.Email);

            // Роль не приймається від клієнта: той, хто реєструється, — замовник
            // (власник) нової компанії.
            var ownerRole = await rolesQueries.GetByTitleAsync(RoleNames.Owner, cancellationToken);
            if (ownerRole.IsNone)
                return new DefaultRoleNotFoundException();

            var roleId = ownerRole.Match(r => r.Id, () => throw new InvalidOperationException());

            using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
            try
            {
                var companyName = string.IsNullOrWhiteSpace(request.CompanyName)
                    ? $"{request.Email.Trim().ToLower()} company"
                    : request.CompanyName;

                var company = await companiesRepository.AddAsync(
                    Company.New(companyName), cancellationToken);

                // Create new user in the new company
                var newUser = User.New(
                    request.FullName,
                    request.Email,
                    roleId,
                    request.Password,
                    isActive: true);
                newUser.CompanyId = company.Id;

                var createdUser = await usersRepository.AddAsync(newUser, cancellationToken);

                // Generate tokens (access token carries the company_id claim)
                var accessToken = jwtTokenGenerator.GenerateAccessToken(createdUser, RoleNames.Owner);
                var refreshToken = jwtTokenGenerator.GenerateRefreshToken();

                // Save refresh token to DB
                createdUser.SetRefreshToken(
                    refreshToken,
                    DateTime.UtcNow.AddDays(jwtSettings.RefreshTokenExpirationDays));

                await usersRepository.UpdateAsync(createdUser, cancellationToken);

                transaction.Commit();
                return new AuthenticationResult(createdUser, accessToken, refreshToken);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledAuthenticationException(ex);
            }
        }
    }
}