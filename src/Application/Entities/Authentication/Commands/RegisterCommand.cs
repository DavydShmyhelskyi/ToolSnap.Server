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
        public Guid? RoleId { get; init; }

        // Registration creates a NEW company and makes the registrant its admin.
        // When omitted, a name is derived from the email (kept unique because
        // the email itself is globally unique).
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

            // Get default user role if RoleId not provided
            RoleId roleId;
            string roleName;

            if (request.RoleId.HasValue)
            {
                roleId = new RoleId(request.RoleId.Value);
                var roleOption = await rolesQueries.GetByIdAsync(roleId, cancellationToken);
                
                if (roleOption.IsNone)
                    return new RoleNotFoundForAuthenticationException(roleId);
                
                roleName = roleOption.Match(r => r.Title, () => "User");
            }
            else
            {
                // The registrant becomes the admin of the newly created company.
                var defaultRole = await rolesQueries.GetByTitleAsync("admin", cancellationToken);

                if (defaultRole.IsNone)
                    return new DefaultRoleNotFoundException();

                roleId = defaultRole.Match(r => r.Id, () => throw new InvalidOperationException());
                roleName = "admin";
            }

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
                newUser.CompanyId = company.Id.Value;

                var createdUser = await usersRepository.AddAsync(newUser, cancellationToken);

                // Generate tokens (access token carries the company_id claim)
                var accessToken = jwtTokenGenerator.GenerateAccessToken(createdUser, roleName);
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