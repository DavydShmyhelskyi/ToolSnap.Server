using Application.Common.Interfaces;
using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Application.Entities.Users.Exceptions;
using Domain.Models.Files;
using Domain.Models.Users;
using FluentValidation;
using LanguageExt;
using MediatR;

namespace Application.Entities.Users.Commands
{
    /// <summary>
    /// Фото профілю: завантажує файл, реєструє його у files і прив'язує до
    /// користувача. Попереднє фото прибирається зі сховища, щоб файли не
    /// накопичувались після кожної заміни.
    /// </summary>
    public record SetUserPhotoCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
        public required string OriginalName { get; init; }
        public string? ContentType { get; init; }
        public required Stream FileStream { get; init; }
    }

    public class SetUserPhotoCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage)
        : IRequestHandler<SetUserPhotoCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            SetUserPhotoCommand request,
            CancellationToken cancellationToken)
        {
            var userId = new UserId(request.UserId);
            var userOption = await queries.GetByIdAsync(userId, cancellationToken);

            if (userOption.IsNone)
                return new UserNotFoundException();

            var user = userOption.Match(u => u, () => throw new InvalidOperationException());

            // Старе фото запам'ятовуємо до SetPhoto: далі навігація обнулиться.
            var previous = user.Photo;

            try
            {
                var file = StoredFile.New(
                    User.PhotoStoragePrefix(userId),
                    request.OriginalName,
                    request.ContentType,
                    request.FileStream.CanSeek ? request.FileStream.Length : 0);

                await fileRepository.AddAsync(file, cancellationToken);
                await fileStorage.UploadAsync(request.FileStream, file.StorageKey, cancellationToken);

                user.SetPhoto(file.Id);
                await repository.UpdateAsync(user, cancellationToken);

                // Прибираємо попереднє фото лише після успішної заміни.
                if (previous is not null)
                {
                    await fileStorage.DeleteAsync(previous.StorageKey, cancellationToken);
                    await fileRepository.DeleteAsync(previous, cancellationToken);
                }

                return user;
            }
            catch (Exception exception)
            {
                return new UnhandledUserException(userId, exception);
            }
        }
    }

    public class SetUserPhotoCommandValidator : AbstractValidator<SetUserPhotoCommand>
    {
        public SetUserPhotoCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
            RuleFor(x => x.OriginalName).NotEmpty().MaximumLength(255);
        }
    }

    /// <summary>Прибирає фото профілю разом із файлом у сховищі.</summary>
    public record RemoveUserPhotoCommand : IRequest<Either<UserException, User>>
    {
        public required Guid UserId { get; init; }
    }

    public class RemoveUserPhotoCommandHandler(
        IUsersQueries queries,
        IUsersRepository repository,
        IStoredFileRepository fileRepository,
        IFileStorage fileStorage)
        : IRequestHandler<RemoveUserPhotoCommand, Either<UserException, User>>
    {
        public async Task<Either<UserException, User>> Handle(
            RemoveUserPhotoCommand request,
            CancellationToken cancellationToken)
        {
            var userId = new UserId(request.UserId);
            var userOption = await queries.GetByIdAsync(userId, cancellationToken);

            if (userOption.IsNone)
                return new UserNotFoundException();

            var user = userOption.Match(u => u, () => throw new InvalidOperationException());
            var previous = user.Photo;

            if (previous is null)
                return user;

            try
            {
                user.RemovePhoto();
                await repository.UpdateAsync(user, cancellationToken);

                await fileStorage.DeleteAsync(previous.StorageKey, cancellationToken);
                await fileRepository.DeleteAsync(previous, cancellationToken);

                return user;
            }
            catch (Exception exception)
            {
                return new UnhandledUserException(userId, exception);
            }
        }
    }

    public class RemoveUserPhotoCommandValidator : AbstractValidator<RemoveUserPhotoCommand>
    {
        public RemoveUserPhotoCommandValidator()
        {
            RuleFor(x => x.UserId).NotEmpty();
        }
    }
}
