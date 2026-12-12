using Application.Entities.VehicleBrands.Exceptions;
using Application.Entities.VehicleCategories.Exceptions;
using Application.Entities.VehicleDocumentTypes.Exceptions;
using Application.Entities.VehicleStatuses.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class VehicleBrandErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleBrandException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleBrandNotFoundException => StatusCodes.Status404NotFound,
                VehicleBrandAlreadyExistsException => StatusCodes.Status409Conflict,
                VehicleBrandInUseException => StatusCodes.Status409Conflict,
                UnhandledVehicleBrandException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("VehicleBrand error handler not implemented")
            }
        };
}

public static class VehicleStatusErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleStatusException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleStatusNotFoundException => StatusCodes.Status404NotFound,
                VehicleStatusAlreadyExistsException => StatusCodes.Status409Conflict,
                VehicleStatusInUseException => StatusCodes.Status409Conflict,
                UnhandledVehicleStatusException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("VehicleStatus error handler not implemented")
            }
        };
}

public static class VehicleCategoryErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleCategoryException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleCategoryNotFoundException => StatusCodes.Status404NotFound,
                VehicleCategoryAlreadyExistsException => StatusCodes.Status409Conflict,
                VehicleCategoryInUseException => StatusCodes.Status409Conflict,
                UnhandledVehicleCategoryException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("VehicleCategory error handler not implemented")
            }
        };
}

public static class VehicleDocumentTypeErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleDocumentTypeException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleDocumentTypeNotFoundException => StatusCodes.Status404NotFound,
                VehicleDocumentTypeAlreadyExistsException => StatusCodes.Status409Conflict,
                VehicleDocumentTypeInUseException => StatusCodes.Status409Conflict,
                UnhandledVehicleDocumentTypeException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("VehicleDocumentType error handler not implemented")
            }
        };
}
