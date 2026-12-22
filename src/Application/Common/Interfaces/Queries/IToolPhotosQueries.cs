using Domain.Models.Locations;
using Domain.Models.ToolPhotos;
using Domain.Models.Tools;
using LanguageExt;
using System;
using System.Collections.Generic;
using System.Text;

namespace Application.Common.Interfaces.Queries
{
    public interface IToolPhotosQueries
    {
        Task<IReadOnlyList<ToolPhoto>> GetAllAsync(CancellationToken cancellationToken);

        /// <summary>Фото для мініатюри в списку: спереду, а якщо такого немає — найновіше.</summary>
        Task<ToolPhoto?> GetCoverAsync(ToolId toolId, CancellationToken cancellationToken);
        Task<Option<ToolPhoto>> GetByIdAsync(ToolPhotoId toolPhotoId, CancellationToken cancellationToken);
        Task<IReadOnlyList<ToolPhoto>> GetAllByToolAsync(ToolId toolId, CancellationToken cancellationToken);
        Task<Option<ToolPhoto>> GetByToolIdAndPhotoTypeIdAsync(ToolId toolId, PhotoTypeId photoTypeId, CancellationToken cancellationToken);
    }
}
