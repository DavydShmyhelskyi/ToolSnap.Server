using Domain.Models.Companies;

namespace Application.Common.Interfaces.Repositories
{
    public interface ICompaniesRepository
    {
        Task<Company> AddAsync(Company company, CancellationToken cancellationToken);
    }
}
