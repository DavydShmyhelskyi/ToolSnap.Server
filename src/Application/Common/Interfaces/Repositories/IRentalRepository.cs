using Domain.Models.Rentals;

namespace Application.Common.Interfaces.Repositories;

/// <summary>Оренда для запису: відстежувані об'єкти разом із позиціями й платежами.</summary>
public interface IRentalRepository
{
    Task<Rental?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Rental?> GetByItemAsync(Guid itemId, CancellationToken cancellationToken);
    Task<Renter?> GetRenterAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(Rental rental, CancellationToken cancellationToken);
    Task AddRenterAsync(Renter renter, CancellationToken cancellationToken);
    Task AddPaymentAsync(RentalPayment payment, CancellationToken cancellationToken);
    Task AddItemAsync(RentalItem item, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
