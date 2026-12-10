using Application.Common.Interfaces;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Modules;
using FluentValidation;
using MediatR;

namespace Application.Entities.Modules.Commands;

/// <summary>Власник вмикає або вимикає модуль своєї компанії. Дані модуля не видаляються.</summary>
public record SetCompanyModuleCommand : IRequest<IReadOnlyList<string>>
{
    public required string Module { get; init; }
    public required bool Enabled { get; init; }
}

public class SetCompanyModuleCommandValidator : AbstractValidator<SetCompanyModuleCommand>
{
    public SetCompanyModuleCommandValidator()
    {
        RuleFor(x => x.Module)
            .Must(ModuleNames.IsKnown)
            .WithMessage("Невідомий модуль.");
    }
}

public class SetCompanyModuleCommandHandler(
    ICompanyModuleRepository modules,
    ICurrentTenant tenant,
    ICurrentUser currentUser)
    : IRequestHandler<SetCompanyModuleCommand, IReadOnlyList<string>>
{
    public async Task<IReadOnlyList<string>> Handle(SetCompanyModuleCommand request, CancellationToken cancellationToken)
    {
        if (request.Enabled)
            await modules.EnableAsync(
                CompanyModule.New(tenant.CompanyId, request.Module, currentUser.Id?.Value), cancellationToken);
        else
            await modules.DisableAsync(tenant.CompanyId, request.Module, cancellationToken);

        return (await modules.EnabledAsync(tenant.CompanyId, cancellationToken)).Select(m => m.Module).ToList();
    }
}
