using Application.Common.Interfaces.Queries;
using Domain.Models;
using Domain.Models.ToolPhotos;
using Domain.Models.Vehicles;
using LanguageExt;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Queries
{
    public class VehiclePhotoQueries(ApplicationDbContext context) : IVehiclePhotoQueries
    {
        // Метадані файлу потрібні кожному читанню: назва + ключ у сховищі.
        private IQueryable<VehiclePhoto> Photos => context.VehiclePhotos.Include(p => p.File);

        public async Task<IReadOnlyList<VehiclePhoto>> GetAllAsync(CancellationToken cancellationToken)
            => await Photos.ToListAsync(cancellationToken);

        public async Task<Option<VehiclePhoto>> GetByIdAsync(VehiclePhotoId id, CancellationToken cancellationToken)
        {
            var photo = await Photos.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
            return photo is null ? Option<VehiclePhoto>.None : Option<VehiclePhoto>.Some(photo);
        }

        public Task<VehiclePhoto?> GetCoverAsync(VehicleId vehicleId, CancellationToken cancellationToken) =>
            context.VehiclePhotos.AsNoTracking().Include(p => p.File)
                .Where(p => p.VehicleId == vehicleId && p.File != null)
                .OrderByDescending(p => p.PhotoType!.Title == SystemEntries.PhotoTypes[0])
                .ThenByDescending(p => p.UploadDate)
                .FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<VehiclePhoto>> GetByVehicleAsync(VehicleId vehicleId, CancellationToken cancellationToken)
            => await Photos.Where(p => p.VehicleId == vehicleId).ToListAsync(cancellationToken);

        public async Task<Option<VehiclePhoto>> GetByVehicleAndTypeAsync(
            VehicleId vehicleId,
            PhotoTypeId photoTypeId,
            CancellationToken cancellationToken)
        {
            var photo = await Photos.FirstOrDefaultAsync(
                p => p.VehicleId == vehicleId && p.PhotoTypeId == photoTypeId, cancellationToken);

            return photo is null ? Option<VehiclePhoto>.None : Option<VehiclePhoto>.Some(photo);
        }
    }
}
