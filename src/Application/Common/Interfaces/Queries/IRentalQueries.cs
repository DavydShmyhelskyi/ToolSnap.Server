using Domain.Models.Rentals;
using Domain.Models.Tools;

namespace Application.Common.Interfaces.Queries;

public interface IRentalQueries
{
    /// <summary>Оренди (з орендарем, позиціями, інструментом і платежами); новіші вгорі.</summary>
    Task<IReadOnlyList<Rental>> ListAsync(string? status, CancellationToken cancellationToken);

    Task<Rental?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Renter>> RentersAsync(CancellationToken cancellationToken);

    /// <summary>Інструмент зараз в оренді (позиція ще не повернута).</summary>
    Task<bool> IsRentedAsync(ToolId toolId, CancellationToken cancellationToken);

    /// <summary>Оренди, що перетинаються з періодом — для статистики.</summary>
    Task<IReadOnlyList<Rental>> OverlappingAsync(DateTime from, DateTime to, CancellationToken cancellationToken);

    /// <summary>Для синхронізації: відкриті оренди компанії (усі або названі).</summary>
    Task<IReadOnlyList<Rental>> OpenAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken);

    /// <summary>Фото видачі чи повернення позиції разом із метаданими файлу.</summary>
    Task<Domain.Models.Files.StoredFile?> FileAsync(Domain.Models.Files.StoredFileId id, CancellationToken cancellationToken);

    /// <summary>Отримано за період (без застав), до якої б оренди платіж не належав.</summary>
    Task<decimal> ReceivedAsync(DateTime from, DateTime to, CancellationToken cancellationToken);
}
