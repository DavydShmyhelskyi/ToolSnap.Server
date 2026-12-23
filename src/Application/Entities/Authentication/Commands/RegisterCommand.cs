using Application.Common.Interfaces;
using Application.Common.Persistence;
using Application.Common.Interfaces.Services;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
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
        // Якщо назву не задано, вона виводиться з імені. Email сюди не потрапляє:
        // назви компаній лежать у базі відкритим текстом.
        public string? CompanyName { get; init; }
    }

    public class RegisterCommandHandler(
        IUsersRepository usersRepository,
        IUsersQueries usersQueries,
        IRolesQueries rolesQueries,
        ICompaniesRepository companiesRepository,
        IApplicationDbContext dbContext,
        SessionIssuer sessionIssuer)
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
                    ? $"Компанія {request.FullName.Trim()} ({Guid.NewGuid().ToString("N")[..6]})"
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

                // Токен доступу несе company_id і номер сесії.
                var result = await sessionIssuer.StartAsync(
                    createdUser, RoleNames.Owner, SessionClients.Mobile, null, cancellationToken);

                transaction.Commit();
                return result;
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                transaction.Rollback();
                // Назва компанії в системі унікальна; інакше ту саму пошту щойно зареєстрував інший запит.
                return ex.ToString().Contains("ix_companies_name", StringComparison.Ordinal)
                    ? new CompanyNameTakenException()
                    : new EmailAlreadyExistsException(request.Email);
            }
            catch (Exception ex)
            {
                transaction.Rollback();
                return new UnhandledAuthenticationException(ex);
            }
        }
    }
}