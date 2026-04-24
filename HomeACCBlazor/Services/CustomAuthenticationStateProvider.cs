using HomeACCBlazor.Models;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using System.Security.Claims;

namespace HomeACCBlazor.Services;

public class CustomAuthenticationStateProvider : AuthenticationStateProvider
{
    private const string UserProfileKey = "user_profile";
    private const string AuthTokenKey = "auth_token";
    
    private readonly ProtectedSessionStorage _sessionStorage;
    private ClaimsPrincipal _anonymous = new ClaimsPrincipal(new ClaimsIdentity());
    private ClaimsPrincipal? _cachedUser;
    private bool _isInitialized = false;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);

    public CustomAuthenticationStateProvider(ProtectedSessionStorage sessionStorage)
    {
        _sessionStorage = sessionStorage;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        await _initializationLock.WaitAsync();
        try
        {
            // Return cached user if available and initialized
            if (_isInitialized && _cachedUser != null)
            {
                Console.WriteLine("Returning cached authenticated user");
                return new AuthenticationState(_cachedUser);
            }

            // Try to load from session storage
            try
            {
                var tokenResult = await _sessionStorage.GetAsync<string>(AuthTokenKey);
                if (!tokenResult.Success || string.IsNullOrEmpty(tokenResult.Value))
                {
                    Console.WriteLine("No token in session storage");
                    _isInitialized = true;
                    return new AuthenticationState(_anonymous);
                }

                var userResult = await _sessionStorage.GetAsync<UserProfile>(UserProfileKey);
                if (!userResult.Success || userResult.Value == null)
                {
                    Console.WriteLine("No user profile in session storage");
                    _isInitialized = true;
                    return new AuthenticationState(_anonymous);
                }

                var user = userResult.Value;
                Console.WriteLine($"Loaded user from session storage: {user.Name}");
                var claimsPrincipal = CreateClaimsPrincipal(user);
                _cachedUser = claimsPrincipal;
                _isInitialized = true;

                return new AuthenticationState(claimsPrincipal);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetAuthenticationStateAsync error: {ex.Message}");
                _isInitialized = true;
                return new AuthenticationState(_anonymous);
            }
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public void MarkUserAsAuthenticated(UserProfile user)
    {
        Console.WriteLine($"Marking user as authenticated: {user.Name}");
        var claimsPrincipal = CreateClaimsPrincipal(user);
        _cachedUser = claimsPrincipal;
        _isInitialized = true;
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(claimsPrincipal)));
    }

    public void MarkUserAsLoggedOut()
    {
        Console.WriteLine("Marking user as logged out");
        _cachedUser = null;
        _isInitialized = true;
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(_anonymous)));
    }

    public async Task<bool> IsAuthenticatedAsync()
    {
        var authState = await GetAuthenticationStateAsync();
        var isAuth = authState.User?.Identity?.IsAuthenticated ?? false;
        Console.WriteLine($"IsAuthenticatedAsync: {isAuth}");
        return isAuth;
    }

    private ClaimsPrincipal CreateClaimsPrincipal(UserProfile user)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Email, user.Email)
        };

        if (!string.IsNullOrEmpty(user.Picture))
        {
            claims.Add(new Claim("picture", user.Picture));
        }

        var identity = new ClaimsIdentity(claims, "Google");
        return new ClaimsPrincipal(identity);
    }
}