using Application.Common.Interfaces;
using MediatR;

namespace Application.Common.Behaviours;

/// <summary>
/// Дія, що перевіряє стан і змінює його: видача, повернення, передача, оренда, борг, зміна, оплата.
/// </summary>
public interface ICompanyOperation;

/// <summary>
/// Такі дії однієї компанії йдуть по черзі: читання, перевірка й запис — в одній транзакції під
/// блокуванням. Інакше повернення й прийняття передачі, надіслані водночас, обидва «вдавалися» б, а
/// одне з них зникало. Блокування повторне: команда всередині іншої команди не чекає сама на себе.
/// </summary>
public class CompanyOperationBehaviour<TRequest, TResponse>(IApplicationDbContext context, ICurrentTenant tenant)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ICompanyOperation)
            return await next();

        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        var response = await next();
        transaction.Commit();
        return response;
    }
}

public static class CompanyLock
{
    public static string Name(Guid companyId) => $"company:{companyId}";
}
