using Application.Common.Interfaces.Repositories;
using Domain.Models.Companies;

namespace Infrastructure.Persistence.Repositories
{
    public class CompaniesRepository(ApplicationDbContext context) : ICompaniesRepository
    {
        public async Task<Company> AddAsync(Company company, CancellationToken cancellationToken)
        {
            await context.Companies.AddAsync(company, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return company;
        }
    }
}
