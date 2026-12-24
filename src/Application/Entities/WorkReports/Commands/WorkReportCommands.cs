using Application.Common.Behaviours;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Domain.Models.Files;
using Domain.Models.Locations;
using Domain.Models.Tools;
using Domain.Models.Users;
using Domain.Models.WorkReports;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.WorkReports.Commands;

public record WorkReportPhotoUpload(string Name, string ContentType, byte[] Content);

/// <summary>Працівник надсилає звіт: об'єкт, опис, 1–10 фото, за бажанням — інструменти.</summary>
public record CreateWorkReportCommand : IRequest<Either<RuleViolationException, WorkReport>>
{
    /// <summary>Загальний розмір фото одного звіту.</summary>
    public const long MaxTotalBytes = 15 * 1024 * 1024;

    public required Guid UserId { get; init; }
    public required Guid LocationId { get; init; }
    public required DateTime At { get; init; }
    public required string Note { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public IReadOnlyList<Guid> ToolIds { get; init; } = [];
    public required IReadOnlyList<WorkReportPhotoUpload> Photos { get; init; }
}

public class CreateWorkReportCommandValidator : AbstractValidator<CreateWorkReportCommand>
{
    public CreateWorkReportCommandValidator()
    {
        RuleFor(x => x.LocationId).NotEmpty().WithMessage("Оберіть об'єкт.");
        RuleFor(x => x.Note).NotEmpty().WithMessage("Опишіть виконану роботу.").MaximumLength(1000);
        RuleFor(x => x.Photos)
            .Must(p => p.Count is >= 1 and <= WorkReport.MaxPhotos)
            .WithMessage($"Додайте від 1 до {WorkReport.MaxPhotos} фото.");
        RuleFor(x => x.Photos)
            .Must(p => p.Sum(f => (long)f.Content.Length) <= CreateWorkReportCommand.MaxTotalBytes)
            .WithMessage("Фото звіту разом більші за 15 МБ.");
        RuleFor(x => x.ToolIds).Must(t => t.Count <= 20).WithMessage("Забагато інструментів.");
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
    }
}

public class CreateWorkReportCommandHandler(
    IWorkReportRepository reports,
    IWorkShiftQueries shifts,
    ILocationsQueries locations,
    IToolsQueries tools,
    IStoredFileRepository fileRepository,
    IFileStorage fileStorage)
    : IRequestHandler<CreateWorkReportCommand, Either<RuleViolationException, WorkReport>>
{
    public async Task<Either<RuleViolationException, WorkReport>> Handle(
        CreateWorkReportCommand request, CancellationToken cancellationToken)
    {
        var location = (await locations.GetByIdAsync(new LocationId(request.LocationId), cancellationToken))
            .MatchUnsafe(l => l, () => null);
        if (location is null)
            return new RecordNotFoundException("Об'єкт не знайдено.");

        var userId = new UserId(request.UserId);
        var shift = await shifts.CoveringAsync(userId, request.At, cancellationToken);
        var report = WorkReport.New(userId, location.Id, shift?.Id, request.At, request.Note.Trim(),
            request.Latitude, request.Longitude);

        foreach (var toolId in request.ToolIds.Distinct())
        {
            var tool = (await tools.GetByIdAsync(new ToolId(toolId), cancellationToken)).MatchUnsafe(t => t, () => null);
            if (tool is null)
                return new RecordNotFoundException("Інструмент зі звіту не знайдено.");
            report.AddTool(tool.Id);
        }

        foreach (var photo in request.Photos)
        {
            var file = StoredFile.New(WorkReport.StoragePrefix(report.Id), photo.Name, photo.ContentType,
                photo.Content.Length);
            await fileRepository.AddAsync(file, cancellationToken);
            using var stream = new MemoryStream(photo.Content);
            await fileStorage.UploadAsync(stream, file.StorageKey, cancellationToken);
            report.AddPhoto(file.Id);
        }

        await reports.AddAsync(report, cancellationToken);
        await reports.SaveAsync(cancellationToken);
        return report;
    }
}

/// <summary>Коментар до звіту: від автора або від адміністрації.</summary>
public record CommentWorkReportCommand : IRequest<Either<RuleViolationException, WorkReport>>
{
    public required Guid ReportId { get; init; }
    public required Guid AuthorId { get; init; }

    /// <summary>Власник чи адміністратор: може коментувати будь-який звіт компанії.</summary>
    public required bool Privileged { get; init; }

    public required string Text { get; init; }
}

public class CommentWorkReportCommandValidator : AbstractValidator<CommentWorkReportCommand>
{
    public CommentWorkReportCommandValidator()
    {
        RuleFor(x => x.Text).NotEmpty().WithMessage("Коментар порожній.").MaximumLength(WorkReportComment.MaxLength);
    }
}

public class CommentWorkReportCommandHandler(IWorkReportRepository reports)
    : IRequestHandler<CommentWorkReportCommand, Either<RuleViolationException, WorkReport>>
{
    public async Task<Either<RuleViolationException, WorkReport>> Handle(
        CommentWorkReportCommand request, CancellationToken cancellationToken)
    {
        var report = await reports.GetAsync(request.ReportId, cancellationToken);
        // Чужий звіт для працівника — ніби його немає.
        if (report is null || (!request.Privileged && report.UserId.Value != request.AuthorId))
            return new RecordNotFoundException("Звіт не знайдено.");

        await reports.AddCommentAsync(
            WorkReportComment.New(report.Id, new UserId(request.AuthorId), request.Text.Trim()), cancellationToken);
        await reports.SaveAsync(cancellationToken);
        return report;
    }
}

/// <summary>Рішення адміністрації: «прийнято» або «потрібні уточнення» (з поясненням).</summary>
public record ReviewWorkReportCommand : ICompanyOperation, IRequest<Either<RuleViolationException, WorkReport>>
{
    public required Guid ReportId { get; init; }
    public required Guid ReviewerId { get; init; }
    public required string Status { get; init; }
    public string? Comment { get; init; }
}

public class ReviewWorkReportCommandValidator : AbstractValidator<ReviewWorkReportCommand>
{
    public ReviewWorkReportCommandValidator()
    {
        RuleFor(x => x.Status)
            .Must(WorkReportStatuses.IsReview)
            .WithMessage("Статус: accepted або needs_info.");
        RuleFor(x => x.Comment)
            .NotEmpty()
            .When(x => x.Status == WorkReportStatuses.NeedsInfo)
            .WithMessage("Напишіть, що саме уточнити.");
        RuleFor(x => x.Comment).MaximumLength(WorkReportComment.MaxLength);
    }
}

public class ReviewWorkReportCommandHandler(IWorkReportRepository reports)
    : IRequestHandler<ReviewWorkReportCommand, Either<RuleViolationException, WorkReport>>
{
    public async Task<Either<RuleViolationException, WorkReport>> Handle(
        ReviewWorkReportCommand request, CancellationToken cancellationToken)
    {
        var report = await reports.GetAsync(request.ReportId, cancellationToken);
        if (report is null)
            return new RecordNotFoundException("Звіт не знайдено.");

        var reviewer = new UserId(request.ReviewerId);
        report.Review(request.Status, reviewer, DateTime.UtcNow);
        if (!string.IsNullOrWhiteSpace(request.Comment))
            await reports.AddCommentAsync(
                WorkReportComment.New(report.Id, reviewer, request.Comment.Trim()), cancellationToken);
        await reports.SaveAsync(cancellationToken);
        return report;
    }
}
