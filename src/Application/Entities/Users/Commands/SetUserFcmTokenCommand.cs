using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Users.Exceptions;
using Domain.Models.Users;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    public record SetUserFcmTokenCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
        public string? FcmToken { get; init; }

        /// <summary>Сесія, з якої прийшов запит: пристрій прив'язується до неї.</summary>
        public Guid? SessionId { get; init; }
    }

    public class SetUserFcmTokenCommandHandler(
        IUsersQueries queries,
        IUserDevicesRepository devices)
        : IRequestHandler<SetUserFcmTokenCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            SetUserFcmTokenCommand request,
            CancellationToken cancellationToken)
        {
            var userId = new UserId(request.UserId);
            var userOpt = await queries.GetByIdAsync(userId, cancellationToken);

            if (userOpt.IsNone)
                return new UserNotFoundException();

            return await userOpt.MatchAsync(
                async user =>
                {
                    var session = request.SessionId is { } id ? new UserSessionId(id) : null;
                    if (string.IsNullOrWhiteSpace(request.FcmToken))
                    {
                        // Порожнє значення: цей пристрій більше не отримує push.
                        if (session is not null)
                            await devices.RemoveForSessionAsync(session, cancellationToken);
                    }
                    else
                        await devices.RegisterAsync(user.Id, session, request.FcmToken, cancellationToken);

                    return (Either<UserException, User>)user;
                },
                () => new UserNotFoundException());
        }
    }

    public class SetUserFcmTokenCommandValidator : AbstractValidator<SetUserFcmTokenCommand>
    {
        public SetUserFcmTokenCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
        }
    }
}
