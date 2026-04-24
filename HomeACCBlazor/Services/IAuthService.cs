using HomeACCBlazor.Models;

namespace HomeACCBlazor.Services;

public interface IAuthService
{
    Task<bool> LoginWithGoogleAsync();
    Task LogoutAsync();
    Task<bool> IsAuthenticatedAsync();
    Task<UserProfile?> GetUserProfileAsync();
    Task<string?> GetAccessTokenAsync();
}