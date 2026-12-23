using Application.Common.Interfaces;
using LanguageExt;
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

        var outermost = !context.InTransaction;
        using var transaction = await context.BeginTransactionAsync(cancellationToken);
        // Усередині іншої транзакції блокування не беремо: синхронізація вже тримає його сама, а імпорт на
        // тисячі рядків зупинив би роботу всієї компанії до свого кінця.
        if (outermost) await context.LockAsync(CompanyLock.Name(tenant.CompanyId), cancellationToken);
        // Контролер міг прочитати запис ще до черги (перевірка «чи моє»): перевіряти треба свіжий.
        if (outermost) context.ClearTracked();

        var response = await next();
        // Збій посеред роботи не лишає пів дії; відмова за правилами може мати що зберегти.
        if (response is IEither either && either.MatchUntyped(_ => false,
                IsCrash))
        {
            transaction.Rollback();
            context.ClearTracked();
        }
        else
            transaction.Commit();

        return response;
    }

    /// <summary>Відмови за правилами оголошено в Application; решта — збій, який обробник лише загорнув.</summary>
    private static bool IsCrash(object? left) => left is Exception error
        && (error.GetType().Name.StartsWith("Unhandled", StringComparison.Ordinal)
            || error.GetType().Namespace?.StartsWith("Application", StringComparison.Ordinal) != true);
}

public static class CompanyLock
{
    public static string Name(Guid companyId) => $"company:{companyId}";
}
