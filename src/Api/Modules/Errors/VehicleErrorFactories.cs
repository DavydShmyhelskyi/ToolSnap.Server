using Application.Entities.FuelLogs.Exceptions;
using Application.Entities.VehicleAssignments.Exceptions;
using Application.Entities.VehicleCouplings.Exceptions;
using Application.Entities.VehicleDocuments.Exceptions;
using Application.Entities.VehicleMaintenances.Exceptions;
using Application.Entities.VehicleModels.Exceptions;
using Application.Entities.VehiclePhotos.Exceptions;
using Application.Entities.Vehicles.Exceptions;
using Application.Entities.VehicleTransfers.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class VehicleErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleNotFoundException => StatusCodes.Status404NotFound,
                VehicleStatusNotFoundException => StatusCodes.Status404NotFound,
                VehicleCategoryNotFoundException => StatusCodes.Status404NotFound,
                VehicleBrandNotFoundException => StatusCodes.Status404NotFound,
                VehicleModelNotFoundForVehicleException => StatusCodes.Status404NotFound,
                VehicleModelMismatchException => StatusCodes.Status400BadRequest,
                VehicleAlreadyExistsException => StatusCodes.Status409Conflict,
                VehicleInUseException => StatusCodes.Status409Conflict,
                UnhandledVehicleException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle error handler not implemented")
            }
        };
}

public static class VehicleModelErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleModelException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleModelNotFoundException => StatusCodes.Status404NotFound,
                VehicleBrandNotFoundForModelException => StatusCodes.Status404NotFound,
                VehicleCategoryNotFoundForModelException => StatusCodes.Status404NotFound,
                VehicleModelAlreadyExistsException => StatusCodes.Status409Conflict,
                VehicleModelInUseException => StatusCodes.Status409Conflict,
                UnhandledVehicleModelException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle model error handler not implemented")
            }
        };
}

public static class VehicleAssignmentErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleAssignmentException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleAssignmentNotFoundException => StatusCodes.Status404NotFound,
                VehicleNotFoundForAssignmentException => StatusCodes.Status404NotFound,
                UserNotFoundForAssignmentException => StatusCodes.Status404NotFound,
                LocationNotFoundForAssignmentException => StatusCodes.Status404NotFound,
                VehicleAlreadyAssignedException => StatusCodes.Status409Conflict,
                Application.Entities.VehicleAssignments.Exceptions.VehicleWrittenOffException
                    => StatusCodes.Status409Conflict,
                VehicleAssignmentAlreadyReturnedException => StatusCodes.Status409Conflict,
                VehicleAssignmentEvidenceException => StatusCodes.Status400BadRequest,
                UnhandledVehicleAssignmentException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle assignment error handler not implemented")
            }
        };
}

public static class VehicleTransferErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleTransferException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleTransferNotFoundException => StatusCodes.Status404NotFound,
                UserNotFoundForTransferException => StatusCodes.Status404NotFound,
                VehicleNotAssignedToUserException => StatusCodes.Status400BadRequest,
                VehicleTransferNotPendingException => StatusCodes.Status409Conflict,
                VehicleTransferAssignmentClosedException => StatusCodes.Status409Conflict,
                VehicleTransferAlreadyPendingException => StatusCodes.Status409Conflict,
                Application.Entities.VehicleTransfers.Exceptions.VehicleWrittenOffException
                    => StatusCodes.Status409Conflict,
                VehicleTransferUnauthorizedException => StatusCodes.Status403Forbidden,
                VehicleTransferEvidenceException => StatusCodes.Status400BadRequest,
                UnhandledVehicleTransferException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle transfer error handler not implemented")
            }
        };
}

public static class VehicleCouplingErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleCouplingException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleCouplingNotFoundException => StatusCodes.Status404NotFound,
                VehicleNotFoundForCouplingException => StatusCodes.Status404NotFound,
                VehicleAlreadyCoupledException => StatusCodes.Status409Conflict,
                VehicleCouplingAlreadyClosedException => StatusCodes.Status409Conflict,
                SelfCouplingException => StatusCodes.Status400BadRequest,
                UnhandledVehicleCouplingException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle coupling error handler not implemented")
            }
        };
}

public static class VehicleMaintenanceErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleMaintenanceException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleMaintenanceNotFoundException => StatusCodes.Status404NotFound,
                VehicleNotFoundForMaintenanceException => StatusCodes.Status404NotFound,
                UnhandledVehicleMaintenanceException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle maintenance error handler not implemented")
            }
        };
}

public static class VehicleDocumentErrorFactory
{
    public static ObjectResult ToObjectResult(this VehicleDocumentException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehicleDocumentNotFoundException => StatusCodes.Status404NotFound,
                VehicleNotFoundForDocumentException => StatusCodes.Status404NotFound,
                DocumentTypeNotFoundException => StatusCodes.Status404NotFound,
                UnhandledVehicleDocumentException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle document error handler not implemented")
            }
        };
}

public static class VehiclePhotoErrorFactory
{
    public static ObjectResult ToObjectResult(this VehiclePhotoException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                VehiclePhotoNotFoundException => StatusCodes.Status404NotFound,
                VehicleNotFoundForPhotoException => StatusCodes.Status404NotFound,
                PhotoTypeNotFoundForVehiclePhotoException => StatusCodes.Status404NotFound,
                UnhandledVehiclePhotoException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Vehicle photo error handler not implemented")
            }
        };
}

public static class FuelLogErrorFactory
{
    public static ObjectResult ToObjectResult(this FuelLogException error)
        => new(ApiError.From(error))
        {
            StatusCode = error switch
            {
                FuelLogNotFoundException => StatusCodes.Status404NotFound,
                VehicleNotFoundForFuelLogException => StatusCodes.Status404NotFound,
                UserNotFoundForFuelLogException => StatusCodes.Status404NotFound,
                ReceiptRequiredException => StatusCodes.Status400BadRequest,
                FuelLogAlreadyReviewedException => StatusCodes.Status409Conflict,
                UnhandledFuelLogException => StatusCodes.Status500InternalServerError,
                _ => throw new NotImplementedException("Fuel log error handler not implemented")
            }
        };
}
