using Application.Common.Interfaces.Repositories;
using Domain.Models.Rentals;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories
{
    public class RentalRepository(ApplicationDbContext context) : IRentalRepository
    {
        private IQueryable<Rental> Rentals => context.Rentals.Include(r => r.Items).Include(r => r.Payments);

        public Task<Rental?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Rentals.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        public Task<Rental?> GetByItemAsync(Guid itemId, CancellationToken cancellationToken) =>
            Rentals.FirstOrDefaultAsync(r => r.Items.Any(i => i.Id == itemId), cancellationToken);

        public Task<Renter?> GetRenterAsync(Guid id, CancellationToken cancellationToken) =>
            context.Renters.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        public async Task AddAsync(Rental rental, CancellationToken cancellationToken) =>
            await context.Rentals.AddAsync(rental, cancellationToken);

        public async Task AddRenterAsync(Renter renter, CancellationToken cancellationToken) =>
            await context.Renters.AddAsync(renter, cancellationToken);

        public async Task AddPaymentAsync(RentalPayment payment, CancellationToken cancellationToken) =>
            await context.RentalPayments.AddAsync(payment, cancellationToken);

        public async Task AddItemAsync(RentalItem item, CancellationToken cancellationToken) =>
            await context.RentalItems.AddAsync(item, cancellationToken);

        public Task SaveAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
    }
}
