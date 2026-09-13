using Application.Common.Interfaces.Services;
using Application.Entities.Vehicles.Exceptions;
using Domain.Models.Vehicles;

namespace Application.Entities.Vehicles.Commands
{
    public static class VehicleModelResolutionMapping
    {
        public static VehicleException ToVehicleException(this VehicleModelResolutionError error)
            => error.Kind switch
            {
                VehicleModelResolutionErrorKind.CategoryNotFound
                    => new VehicleCategoryNotFoundException(new VehicleCategoryId(error.Id)),
                VehicleModelResolutionErrorKind.BrandNotFound
                    => new VehicleBrandNotFoundException(new VehicleBrandId(error.Id)),
                VehicleModelResolutionErrorKind.ModelNotFound
                    => new VehicleModelNotFoundForVehicleException(new VehicleModelId(error.Id)),
                _ => new VehicleModelMismatchException(new VehicleModelId(error.Id))
            };
    }
}
