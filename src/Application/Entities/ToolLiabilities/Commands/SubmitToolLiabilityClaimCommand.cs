using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Common.Persistence;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.Files;
using Domain.Models.ToolLiabilities;
using LanguageExt;
using MediatR;

namespace Application.Entities.ToolLiabilities.Commands
{
    /// <summary>Працівник надсилає квитанцію про відшкодування боргу.</summary>
    public record SubmitToolLiabilityClaimCommand : ICompanyOperation, IRequest<Either<ToolLiabilityException, ToolLiability>>
    {
        public required Guid ToolLiabilityId { get; init; }
        public required string Description { get; init; }
        public required string OriginalName { get; init; }
        public string? ContentType { get; init; }
        public required Stream FileStream { get; init; }
    }

    public class SubmitToolLiabilityClaimCommandHandler(
        IToolLiabilityQueries queries,
        IToolLiabilityRepository repository,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage)
        : IRequestHandler<SubmitToolLiabilityClaimCommand, Either<ToolLiabilityException, ToolLiability>>
    {
        public async Task<Either<ToolLiabilityException, ToolLiability>> Handle(
            SubmitToolLiabilityClaimCommand request,
            CancellationToken cancellationToken)
        {
            var id = new ToolLiabilityId(request.ToolLiabilityId);

            var found = await queries.GetByIdAsync(id, cancellationToken);
            if (found.IsNone)
                return new ToolLiabilityNotFoundException(id);
            var entity = found.Match(l => l, () => throw new InvalidOperationException());

            if (!entity.IsDebt)
                return new ToolLiabilityNotDebtException(id);
            if (entity.PendingClaim is not null)
                return new ToolLiabilityClaimAlreadyPendingException(id);

            try
            {
                var file = StoredFile.New(
                    $"liability-receipts/{id.Value}",
                    request.OriginalName,
                    request.ContentType,
                    request.FileStream.CanSeek ? request.FileStream.Length : 0);

                await fileRepository.AddAsync(file, cancellationToken);
                await fileStorage.UploadAsync(request.FileStream, file.StorageKey, cancellationToken);

                await repository.AddClaimAsync(
                    ToolLiabilityClaim.New(id, file.Id, request.Description),
                    cancellationToken);

                // Перечитуємо, щоб відповідь містила заявку разом із квитанцією.
                var saved = await queries.GetByIdAsync(id, cancellationToken);
                return saved.Match(l => l, () => entity);
            }
            catch (Exception ex) when (UniqueViolation.Is(ex))
            {
                return new ToolLiabilityClaimAlreadyPendingException(id);
            }
            catch (Exception ex)
            {
                return new UnhandledToolLiabilityException(id, ex);
            }
        }
    }
}
