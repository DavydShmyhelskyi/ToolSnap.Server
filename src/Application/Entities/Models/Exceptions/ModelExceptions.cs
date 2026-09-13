using Domain.Models.ToolInfo;

namespace Application.Entities.Models.Exceptions
{
    public abstract class ModelException(ModelId id, string message, Exception? innerException = null)
        : Exception(message, innerException)
    {
        public ModelId ModelId { get; } = id;
    }

    public class ModelNotFoundException(ModelId id)
        : ModelException(id, $"Model with id '{id}' was not found.");

    public class ModelAlreadyExistsException(ModelId id)
        : ModelException(id, $"Model with id '{id}' already exists.");

    public class BrandNotFoundForModelException(BrandId brandId)
        : ModelException(ModelId.Empty(), $"Brand with id '{brandId}' was not found for the model.");

    public class ToolTypeNotFoundForModelException(ToolTypeId toolTypeId)
        : ModelException(ModelId.Empty(), $"Tool type with id '{toolTypeId}' was not found for the model.");

    public class UnhandledModelException(ModelId id, Exception? innerException = null)
        : ModelException(id, "Unexpected error occured", innerException);
}