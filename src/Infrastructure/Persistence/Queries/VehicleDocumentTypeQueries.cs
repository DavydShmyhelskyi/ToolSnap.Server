using Application.Common.Interfaces.Queries;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehicleDocumentTypeQueries(ApplicationDbContext context) : IVehicleDocumentTypeQueries
    {
        public async Task<IReadOnlyList<VehicleDocumentType>> GetAllAsync(CancellationToken cancellationToken)
            => await context.VehicleDocumentTypes.OrderBy(x => x.Title).ToListAsync(cancellationToken);

        public async Task<Option<VehicleDocumentType>> GetByIdAsync(VehicleDocumentTypeId id, CancellationToken cancellationToken)
        {
            var entity = await context.VehicleDocumentTypes.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            return entity is null ? Option<VehicleDocumentType>.None : Option<VehicleDocumentType>.Some(entity);
        }

        public async Task<Option<VehicleDocumentType>> GetByTitleAsync(string title, CancellationToken cancellationToken)
        {
            var normalized = title.Trim().ToLower();
            var entity = await context.VehicleDocumentTypes.FirstOrDefaultAsync(x => x.Title == normalized, cancellationToken);
            return entity is null ? Option<VehicleDocumentType>.None : Option<VehicleDocumentType>.Some(entity);
        }
    }
}
