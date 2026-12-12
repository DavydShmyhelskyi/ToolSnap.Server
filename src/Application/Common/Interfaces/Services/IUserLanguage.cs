using Domain.Models.Users;

namespace Application.Common.Interfaces.Services;

public interface IUserLanguage
{
    /// <summary>Мова користувача, інакше мова його компанії.</summary>
    Task<string> OfAsync(UserId userId, CancellationToken cancellationToken);
}
