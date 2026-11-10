using Wigo.ViewModels;

namespace Wigo.Services;

public interface IPublicPortalService
{
    Task<TrackingPortalViewModel> GetPortalAsync(string? token);
    Task<TrackingPortalViewModel?> GetPublicProjectDashboardAsync(int projectId);
}