using Application.Common.Behaviours;
using Application.Common.Availability;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Domain.Models.Files;
using Domain.Models.Rentals;
using Domain.Models.Tools;
using Domain.Models.Users;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.Rentals.Commands;

public record RentalPhoto(string Name, string ContentType, byte[] Content);

// ------------------------------------------------------------------ орендарі

public record CreateRenterCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Renter>>
{
    public required string Name { get; init; }
    public string? Phone { get; init; }
    public string? DocumentNote { get; init; }
}

public class CreateRenterCommandValidator : AbstractValidator<CreateRenterCommand>
{
    public CreateRenterCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Вкажіть ім'я клієнта.").MaximumLength(255);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.DocumentNote).MaximumLength(255);
    }
}

public class CreateRenterCommandHandler(IRentalRepository rentals)
    : IRequestHandler<CreateRenterCommand, Either<RuleViolationException, Renter>>
{
    public async Task<Either<RuleViolationException, Renter>> Handle(
        CreateRenterCommand request, CancellationToken cancellationToken)
    {
        var renter = Renter.New(request.Name.Trim(), Blank(request.Phone), Blank(request.DocumentNote));
        await rentals.AddRenterAsync(renter, cancellationToken);
        await rentals.SaveAsync(cancellationToken);
        return renter;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

// ------------------------------------------------------------------ оренда

public record RentalItemRequest(Guid ToolId, decimal DailyPrice);

/// <summary>
/// Адміністратор оформлює оренду: клієнт, інструменти з ціною за добу, строк, застава,
/// за бажанням — передоплата. Інструмент на руках у працівника чи в іншій оренді не здається.
/// </summary>
public record CreateRentalCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Rental>>
{
    public required Guid RenterId { get; init; }
    public required Guid CreatedBy { get; init; }
    public DateTime? StartsAt { get; init; }
    public required DateTime DueAt { get; init; }
    public decimal Deposit { get; init; }
    public decimal Prepayment { get; init; }
    public string? Note { get; init; }
    public required IReadOnlyList<RentalItemRequest> Items { get; init; }
}

public class CreateRentalCommandValidator : AbstractValidator<CreateRentalCommand>
{
    public CreateRentalCommandValidator()
    {
        RuleFor(x => x.RenterId).NotEmpty().WithMessage("Оберіть клієнта.");
        RuleFor(x => x.Items).NotEmpty().WithMessage("Додайте хоча б один інструмент.");
        RuleFor(x => x.Items).Must(i => i.Select(x => x.ToolId).Distinct().Count() == i.Count)
            .WithMessage("Інструмент повторюється.");
        RuleForEach(x => x.Items).Must(i => i.DailyPrice >= 0).WithMessage("Ціна за добу не може бути від'ємною.");
        RuleFor(x => x.Deposit).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Prepayment).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DueAt)
            .Must((c, due) => due > (c.StartsAt ?? DateTime.UtcNow))
            .WithMessage("Повернення має бути пізніше за початок оренди.");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public class CreateRentalCommandHandler(
    IRentalRepository rentals,
    IRentalQueries rentalQueries,
    IToolsQueries tools,
    IToolAssignmentQueries assignments,
    IToolStatusQueries toolStatuses,
    IApplicationDbContext dbContext,
    ICurrentTenant tenant)
    : IRequestHandler<CreateRentalCommand, Either<RuleViolationException, Rental>>
{
    public async Task<Either<RuleViolationException, Rental>> Handle(
        CreateRentalCommand request, CancellationToken cancellationToken)
    {
        if (await rentals.GetRenterAsync(request.RenterId, cancellationToken) is null)
            return new RecordNotFoundException("Клієнта не знайдено.");

        foreach (var item in request.Items)
        {
            var toolId = new ToolId(item.ToolId);
            var tool = (await tools.GetByIdAsync(toolId, cancellationToken)).MatchUnsafe(t => t, () => null);
            if (tool is null)
                return new RecordNotFoundException("Інструмент не знайдено.");
            if (await toolStatuses.IsBlockedAsync(tool, cancellationToken))
                return new RuleViolationException($"Інструмент {tool.SerialNumber} втрачено, списано або він на обслуговуванні.");
            if ((await assignments.GetActiveByToolAsync(toolId, cancellationToken)).IsSome)
                return new RuleViolationException($"Інструмент {tool.SerialNumber} зараз на руках у працівника.");
            if (await rentalQueries.IsRentedAsync(toolId, cancellationToken))
                return new RuleViolationException($"Інструмент {tool.SerialNumber} уже в іншій оренді.");
        }

        var startsAt = request.StartsAt?.ToUniversalTime() ?? DateTime.UtcNow;
        // Гроші за майбутню оренду отримано вже сьогодні, а не в день її початку.
        var paidAt = startsAt < DateTime.UtcNow ? startsAt : DateTime.UtcNow;
        var createdBy = new UserId(request.CreatedBy);
        var rental = Rental.New(tenant.CompanyId, request.RenterId, createdBy, startsAt,
            request.DueAt.ToUniversalTime(), request.Deposit, request.Note?.Trim());
        foreach (var item in request.Items)
            rental.AddItem(new ToolId(item.ToolId), item.DailyPrice);
        if (request.Deposit > 0)
            rental.AddPayment(request.Deposit, RentalPaymentKinds.DepositIn, paidAt, createdBy, null);
        if (request.Prepayment > 0)
            rental.AddPayment(request.Prepayment, RentalPaymentKinds.Prepayment, paidAt, createdBy, null);

        using var transaction = await dbContext.BeginTransactionAsync(cancellationToken);
        try
        {
            await rentals.AddAsync(rental, cancellationToken);
            await rentals.SaveAsync(cancellationToken);
            transaction.Commit();
            return rental;
        }
        catch (Exception ex) when (UniqueViolation.Is(ex))
        {
            // Хтось щойно здав цей самий інструмент.
            transaction.Rollback();
            return new RuleViolationException("Інструмент уже в іншій оренді.");
        }
    }
}

// ------------------------------------------------------------- видача / повернення

/// <summary>Видача позиції клієнту з фото стану (телефон або панель без фото).</summary>
public record HandOverRentalItemCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Rental>>
{
    public required Guid ItemId { get; init; }
    public required DateTime At { get; init; }
    public RentalPhoto? Photo { get; init; }

    /// <summary>
    /// Дія з черги телефона, який не знав, що інструмент уже видано в панелі. Відмова потягла б за собою і повернення, що
    /// від неї залежить, тож це не помилка.
    /// </summary>
    public bool FromQueue { get; init; }
}

public class HandOverRentalItemCommandHandler(
    IRentalRepository rentals,
    IStoredFileRepository files,
    IFileStorage storage)
    : IRequestHandler<HandOverRentalItemCommand, Either<RuleViolationException, Rental>>
{
    public async Task<Either<RuleViolationException, Rental>> Handle(
        HandOverRentalItemCommand request, CancellationToken cancellationToken)
    {
        var rental = await rentals.GetByItemAsync(request.ItemId, cancellationToken);
        var item = rental?.Items.FirstOrDefault(i => i.Id == request.ItemId);
        if (rental is null || item is null)
            return new RecordNotFoundException("Оренду не знайдено.");
        if (!rental.IsOpen || item.ReturnedAt is not null)
            return new RuleViolationException("Ця позиція оренди вже закрита.");
        // Повторна видача не переписує час і фото, за якими звіряють стан під час повернення.
        if (item.HandedOverAt is not null && !request.FromQueue)
            return new RuleViolationException("Інструмент уже видано клієнтові.");
        if (item is { HandedOverAt: not null, HandedOverPhotoFileId: not null })
            return rental;

        var photo = await RentalFiles.StoreAsync(rental.Id, request.Photo, files, storage, cancellationToken);
        item.HandOver(item.HandedOverAt ?? request.At, photo);
        await rentals.SaveAsync(cancellationToken);
        return rental;
    }
}

/// <summary>Повернення позиції: фото стану, за потреби — позначка пошкодження.</summary>
public record ReturnRentalItemCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Rental>>
{
    public required Guid ItemId { get; init; }
    public required DateTime At { get; init; }
    public bool Damaged { get; init; }
    public string? DamageNote { get; init; }
    public RentalPhoto? Photo { get; init; }
}

public class ReturnRentalItemCommandValidator : AbstractValidator<ReturnRentalItemCommand>
{
    public ReturnRentalItemCommandValidator()
    {
        RuleFor(x => x.DamageNote)
            .NotEmpty().When(x => x.Damaged).WithMessage("Опишіть пошкодження.")
            .MaximumLength(1000);
    }
}

public class ReturnRentalItemCommandHandler(
    IRentalRepository rentals,
    IStoredFileRepository files,
    IFileStorage storage)
    : IRequestHandler<ReturnRentalItemCommand, Either<RuleViolationException, Rental>>
{
    public async Task<Either<RuleViolationException, Rental>> Handle(
        ReturnRentalItemCommand request, CancellationToken cancellationToken)
    {
        var rental = await rentals.GetByItemAsync(request.ItemId, cancellationToken);
        var item = rental?.Items.FirstOrDefault(i => i.Id == request.ItemId);
        if (rental is null || item is null)
            return new RecordNotFoundException("Оренду не знайдено.");
        if (!rental.IsOpen || item.ReturnedAt is not null)
            return new RuleViolationException("Цей інструмент уже повернуто.");
        if (request.At < rental.StartsAt)
            return new RuleViolationException("Повернення раніше за початок оренди.");

        var photo = await RentalFiles.StoreAsync(rental.Id, request.Photo, files, storage, cancellationToken);
        item.Return(request.At, request.Damaged, request.DamageNote?.Trim(), photo);
        await rentals.SaveAsync(cancellationToken);
        return rental;
    }
}

internal static class RentalFiles
{
    public static async Task<StoredFileId?> StoreAsync(Guid rentalId, RentalPhoto? photo,
        IStoredFileRepository files, IFileStorage storage, CancellationToken cancellationToken)
    {
        if (photo is null) return null;
        var file = StoredFile.New(Rental.StoragePrefix(rentalId), photo.Name, photo.ContentType, photo.Content.Length);
        await files.AddAsync(file, cancellationToken);
        using var stream = new MemoryStream(photo.Content);
        await storage.UploadAsync(stream, file.StorageKey, cancellationToken);
        return file.Id;
    }
}

// ------------------------------------------------------------------ розрахунок

/// <summary>
/// Закриття: усі позиції повернуто; сервер рахує суму за фактичні доби. Фіксуються
/// остаточна оплата й повернення застави (менше за заставу — частину утримано).
/// </summary>
public record CloseRentalCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Rental>>
{
    public required Guid RentalId { get; init; }
    public required Guid ClosedBy { get; init; }
    public decimal FinalPayment { get; init; }
    public decimal DepositReturned { get; init; }
    public string? Note { get; init; }
}

public class CloseRentalCommandValidator : AbstractValidator<CloseRentalCommand>
{
    public CloseRentalCommandValidator()
    {
        RuleFor(x => x.FinalPayment).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DepositReturned).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public class CloseRentalCommandHandler(IRentalRepository rentals)
    : IRequestHandler<CloseRentalCommand, Either<RuleViolationException, Rental>>
{
    public async Task<Either<RuleViolationException, Rental>> Handle(
        CloseRentalCommand request, CancellationToken cancellationToken)
    {
        var rental = await rentals.GetAsync(request.RentalId, cancellationToken);
        if (rental is null)
            return new RecordNotFoundException("Оренду не знайдено.");
        if (!rental.IsOpen)
            return new RuleViolationException("Оренду вже закрито.");
        if (rental.Items.Any(i => i.ReturnedAt is null))
            return new RuleViolationException("Спершу прийміть увесь інструмент.");
        if (request.DepositReturned > rental.Paid(RentalPaymentKinds.DepositIn) - rental.Paid(RentalPaymentKinds.DepositOut))
            return new RuleViolationException("Повернути можна не більше за внесену заставу.");

        var now = DateTime.UtcNow;
        var by = new UserId(request.ClosedBy);
        if (request.FinalPayment > 0)
            await rentals.AddPaymentAsync(
                rental.AddPayment(request.FinalPayment, RentalPaymentKinds.Final, now, by, request.Note?.Trim()),
                cancellationToken);
        if (request.DepositReturned > 0)
            await rentals.AddPaymentAsync(
                rental.AddPayment(request.DepositReturned, RentalPaymentKinds.DepositOut, now, by, null),
                cancellationToken);
        rental.Close(now);
        await rentals.SaveAsync(cancellationToken);
        return rental;
    }
}

/// <summary>Скасування помилково створеної оренди: лише поки нічого не повернуто й не сплачено остаточно.</summary>
public record CancelRentalCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Rental>>
{
    public required Guid RentalId { get; init; }
}

public class CancelRentalCommandHandler(IRentalRepository rentals)
    : IRequestHandler<CancelRentalCommand, Either<RuleViolationException, Rental>>
{
    public async Task<Either<RuleViolationException, Rental>> Handle(
        CancelRentalCommand request, CancellationToken cancellationToken)
    {
        var rental = await rentals.GetAsync(request.RentalId, cancellationToken);
        if (rental is null)
            return new RecordNotFoundException("Оренду не знайдено.");
        if (!rental.IsOpen)
            return new RuleViolationException("Оренду вже закрито.");
        if (rental.Items.Any(i => i.HandedOverAt is not null && i.ReturnedAt is null))
            return new RuleViolationException("Інструмент уже в клієнта: прийміть його й закрийте оренду з розрахунком.");
        if (rental.Items.Any(i => i.ReturnedAt is not null))
            return new RuleViolationException("Частину інструменту вже повернуто — закрийте оренду з розрахунком.");

        rental.Cancel(DateTime.UtcNow);
        await rentals.SaveAsync(cancellationToken);
        return rental;
    }
}

/// <summary>Окремий платіж: доплата, внесена згодом застава тощо.</summary>
public record AddRentalPaymentCommand : ICompanyOperation, IRequest<Either<RuleViolationException, Rental>>
{
    public required Guid RentalId { get; init; }
    public required Guid RecordedBy { get; init; }
    public required decimal Amount { get; init; }
    public required string Kind { get; init; }
    public string? Note { get; init; }
}

public class AddRentalPaymentCommandValidator : AbstractValidator<AddRentalPaymentCommand>
{
    public AddRentalPaymentCommandValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Сума має бути більшою за нуль.");
        RuleFor(x => x.Kind).Must(k => RentalPaymentKinds.All.Contains(k)).WithMessage("Невідомий вид платежу.");
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public class AddRentalPaymentCommandHandler(IRentalRepository rentals)
    : IRequestHandler<AddRentalPaymentCommand, Either<RuleViolationException, Rental>>
{
    public async Task<Either<RuleViolationException, Rental>> Handle(
        AddRentalPaymentCommand request, CancellationToken cancellationToken)
    {
        var rental = await rentals.GetAsync(request.RentalId, cancellationToken);
        if (rental is null)
            return new RecordNotFoundException("Оренду не знайдено.");
        if (request.Kind == RentalPaymentKinds.DepositOut
            && request.Amount > rental.Paid(RentalPaymentKinds.DepositIn) - rental.Paid(RentalPaymentKinds.DepositOut))
            return new RuleViolationException("Повернути можна не більше за внесену заставу.");

        await rentals.AddPaymentAsync(rental.AddPayment(request.Amount, request.Kind, DateTime.UtcNow,
            new UserId(request.RecordedBy), request.Note?.Trim()), cancellationToken);
        await rentals.SaveAsync(cancellationToken);
        return rental;
    }
}
