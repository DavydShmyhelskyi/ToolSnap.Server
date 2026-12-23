using Application.Common.Behaviours;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.WorkTime;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.WorkShifts.Commands;

/// <summary>Працівник починає зміну на об'єкті (час — з телефона).</summary>
public record StartWorkShiftCommand : ICompanyOperation, IRequest<Either<RuleViolationException, WorkShift>>
{
    public required Guid UserId { get; init; }
    public required Guid LocationId { get; init; }
    public required DateTime At { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public string? Note { get; init; }
}

public class StartWorkShiftCommandValidator : AbstractValidator<StartWorkShiftCommand>
{
    public StartWorkShiftCommandValidator()
    {
        RuleFor(x => x.LocationId).NotEmpty().WithMessage("Оберіть об'єкт.");
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public class StartWorkShiftCommandHandler(IWorkShiftRepository shifts, ILocationsQueries locations)
    : IRequestHandler<StartWorkShiftCommand, Either<RuleViolationException, WorkShift>>
{
    public async Task<Either<RuleViolationException, WorkShift>> Handle(
        StartWorkShiftCommand request, CancellationToken cancellationToken)
    {
        var userId = new UserId(request.UserId);
        if (await shifts.GetOpenAsync(userId, cancellationToken) is not null)
            return new RuleViolationException("Зміна вже відкрита.");
        if (request.At > DateTime.UtcNow.AddMinutes(5))
            return new RuleViolationException("Час у майбутньому вказати не можна.");
        if (await shifts.OverlapsAsync(userId, request.At, request.At.AddSeconds(1), null, cancellationToken))
            return new RuleViolationException("Зміни не можуть перетинатися.");

        var location = (await locations.GetByIdAsync(new LocationId(request.LocationId), cancellationToken))
            .MatchUnsafe(l => l, () => null);
        if (location is null)
            return new RecordNotFoundException("Об'єкт не знайдено.");

        var shift = WorkShift.Start(userId, location.Id, request.At, request.Latitude, request.Longitude,
            WorkShiftSources.Phone, request.Note?.Trim());
        await shifts.AddAsync(shift, cancellationToken);
        await shifts.SaveAsync(cancellationToken);
        return shift;
    }
}

/// <summary>Працівник закінчує свою відкриту зміну.</summary>
public record EndWorkShiftCommand : ICompanyOperation, IRequest<Either<RuleViolationException, WorkShift>>
{
    public required Guid UserId { get; init; }
    public required DateTime At { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
}

public class EndWorkShiftCommandHandler(IWorkShiftRepository shifts)
    : IRequestHandler<EndWorkShiftCommand, Either<RuleViolationException, WorkShift>>
{
    public async Task<Either<RuleViolationException, WorkShift>> Handle(
        EndWorkShiftCommand request, CancellationToken cancellationToken)
    {
        var shift = await shifts.GetOpenAsync(new UserId(request.UserId), cancellationToken);
        if (shift is null)
            return new RuleViolationException("Відкритої зміни немає.");
        if (request.At <= shift.StartedAt)
            return new RuleViolationException("Кінець зміни раніший за її початок.");

        // Кінець, що дійшов пізно, не може накрити вже записану зміну чи свою ж перерву: час обрізаємо,
        // а не відмовляємо, щоб справжня позначка не загубилась.
        var end = request.At;
        if (await shifts.NextStartAsync(shift.UserId, shift.StartedAt, shift.Id, cancellationToken) is { } next
            && next < end)
            end = next;
        foreach (var pause in shift.Breaks)
            if ((pause.EndedAt ?? pause.StartedAt) > end)
                end = pause.EndedAt ?? pause.StartedAt;

        shift.End(end, request.Latitude, request.Longitude);
        await shifts.SaveAsync(cancellationToken);
        return shift;
    }
}

/// <summary>Почати (<see cref="Start"/> = true) або закінчити перерву у відкритій зміні.</summary>
public record ToggleWorkBreakCommand : ICompanyOperation, IRequest<Either<RuleViolationException, WorkShift>>
{
    public required Guid UserId { get; init; }
    public required DateTime At { get; init; }
    public required bool Start { get; init; }
}

public class ToggleWorkBreakCommandHandler(IWorkShiftRepository shifts)
    : IRequestHandler<ToggleWorkBreakCommand, Either<RuleViolationException, WorkShift>>
{
    public async Task<Either<RuleViolationException, WorkShift>> Handle(
        ToggleWorkBreakCommand request, CancellationToken cancellationToken)
    {
        var shift = await shifts.GetOpenAsync(new UserId(request.UserId), cancellationToken);
        if (shift is null)
            return new RuleViolationException("Відкритої зміни немає.");

        if (request.Start)
        {
            if (shift.OpenBreak is not null)
                return new RuleViolationException("Перерва вже триває.");
            if (request.At < shift.StartedAt)
                return new RuleViolationException("Перерва раніша за початок зміни.");
            shift.StartBreak(request.At);
        }
        else
        {
            if (shift.OpenBreak is not { } open)
                return new RuleViolationException("Перерви, яку можна закінчити, немає.");
            open.End(request.At);
        }

        await shifts.SaveAsync(cancellationToken);
        return shift;
    }
}

/// <summary>
/// Адміністратор виправляє час зміни (зокрема закриває забуту) з обов'язковою причиною.
/// Попередні значення лишаються в журналі виправлень.
/// </summary>
public record CorrectWorkShiftCommand : ICompanyOperation, IRequest<Either<RuleViolationException, WorkShift>>
{
    public required Guid ShiftId { get; init; }
    public required Guid EditedBy { get; init; }
    public required DateTime StartedAt { get; init; }
    public DateTime? EndedAt { get; init; }
    public required string Reason { get; init; }
}

public class CorrectWorkShiftCommandValidator : AbstractValidator<CorrectWorkShiftCommand>
{
    public CorrectWorkShiftCommandValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Вкажіть причину виправлення.").MaximumLength(500);
        RuleFor(x => x.EndedAt)
            .Must((command, end) => end is null || end > command.StartedAt)
            .WithMessage("Кінець зміни має бути пізнішим за початок.");
        RuleFor(x => x.EndedAt)
            .Must(end => end is null || end <= DateTime.UtcNow.AddMinutes(5))
            .WithMessage("Кінець зміни не може бути в майбутньому.");
    }
}

public class CorrectWorkShiftCommandHandler(IWorkShiftRepository shifts)
    : IRequestHandler<CorrectWorkShiftCommand, Either<RuleViolationException, WorkShift>>
{
    public async Task<Either<RuleViolationException, WorkShift>> Handle(
        CorrectWorkShiftCommand request, CancellationToken cancellationToken)
    {
        var shift = await shifts.GetAsync(request.ShiftId, cancellationToken);
        if (shift is null)
            return new RecordNotFoundException("Зміну не знайдено.");
        if (request.EndedAt is null && !shift.IsOpen)
            return new RuleViolationException("Закриту зміну не можна знову відкрити.");
        if (request.StartedAt.ToUniversalTime() > DateTime.UtcNow.AddMinutes(5))
            return new RuleViolationException("Час у майбутньому вказати не можна.");
        if (await shifts.OverlapsAsync(shift.UserId, request.StartedAt.ToUniversalTime(),
                request.EndedAt?.ToUniversalTime(), shift.Id, cancellationToken))
            return new RuleViolationException("Зміни не можуть перетинатися.");

        var edit = shift.Correct(request.StartedAt.ToUniversalTime(), request.EndedAt?.ToUniversalTime(),
            new UserId(request.EditedBy), request.Reason.Trim());
        await shifts.AddEditAsync(edit, cancellationToken);
        await shifts.SaveAsync(cancellationToken);
        return shift;
    }
}
