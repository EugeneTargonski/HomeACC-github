using HomeACCBlazor.Configuration;
using HomeACCBlazor.Models;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;
using System.IdentityModel.Tokens.Jwt;

namespace HomeACCBlazor.Services;

public class AuthService : IAuthService
{
    private const string AuthTokenKey = "auth_token";
    private const string RefreshTokenKey = "refresh_token";
    private const string TokenExpiryKey = "token_expiry";
    private const string UserProfileKey = "user_profile";
    private const string AuthStateKey = "auth_state";

    private readonly GoogleAuthSettings _googleSettings;
    private readonly IJSRuntime _jsRuntime;
    private readonly ProtectedSessionStorage _sessionStorage;
    private readonly CustomAuthenticationStateProvider _authStateProvider;
    private readonly HttpClient _httpClient;
    private UserProfile? _currentUser;

    public AuthService(
        GoogleAuthSettings googleSettings,
        IJSRuntime jsRuntime,
        ProtectedSessionStorage sessionStorage,
        CustomAuthenticationStateProvider authStateProvider,
        HttpClient httpClient)
    {
        _googleSettings = googleSettings;
        _jsRuntime = jsRuntime;
        _sessionStorage = sessionStorage;
        _authStateProvider = authStateProvider;
        _httpClient = httpClient;
    }

    public async Task<bool> LoginWithGoogleAsync()
    {
        try
        {
            Console.WriteLine($"Starting Google login...");
            Console.WriteLine($"Client ID: {_googleSettings.ClientId}");
            
            var redirectUri = $"{await GetBaseUrlAsync()}/authentication/login-callback";
            Console.WriteLine($"Redirect URI: {redirectUri}");
            
            var state = Guid.NewGuid().ToString("N");
            
            var authUrl = "https://accounts.google.com/o/oauth2/v2/auth?" +
                $"client_id={_googleSettings.ClientId}&" +
                $"redirect_uri={Uri.EscapeDataString(redirectUri)}&" +
                $"response_type=token id_token&" +
                $"scope={Uri.EscapeDataString(string.Join(" ", _googleSettings.Scopes))}&" +
                $"state={state}&" +
                $"nonce={Guid.NewGuid():N}";

            Console.WriteLine($"Auth URL: {authUrl}");
            
            await _sessionStorage.SetAsync(AuthStateKey, state);
            await _jsRuntime.InvokeVoidAsync("open", authUrl, "_self");
            
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Login error: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
            throw;
        }
    }

    public async Task<bool> HandleCallbackAsync(string hash)
    {
        try
        {
            Console.WriteLine($"Handling callback with hash: {hash}");
            
            var parameters = ParseHashFragment(hash);
            
            Console.WriteLine($"Parsed parameters: {string.Join(", ", parameters.Select(p => $"{p.Key}={p.Value?.Substring(0, Math.Min(10, p.Value.Length))}..."))}");
            
            if (!parameters.TryGetValue("access_token", out var accessToken))
            {
                Console.WriteLine("No access token found in hash");
                return false;
            }

            parameters.TryGetValue("id_token", out var idToken);
            parameters.TryGetValue("expires_in", out var expiresIn);

            var token = new AuthToken
            {
                AccessToken = accessToken,
                IdToken = idToken,
                ExpiresIn = int.TryParse(expiresIn, out var exp) ? exp : 3600
            };

            Console.WriteLine($"Token expires in: {token.ExpiresIn} seconds");
            
            await SaveAuthTokenAsync(token);
            var userProfile = await LoadUserProfileFromTokenAsync(idToken ?? accessToken);
            
            if (userProfile != null)
            {
                _authStateProvider.MarkUserAsAuthenticated(userProfile);
            }
            
            Console.WriteLine("Callback handled successfully");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Callback error: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
            return false;
        }
    }

    public async Task LogoutAsync()
    {
        Console.WriteLine("Logging out...");
        await _sessionStorage.DeleteAsync(AuthTokenKey);
        await _sessionStorage.DeleteAsync(RefreshTokenKey);
        await _sessionStorage.DeleteAsync(TokenExpiryKey);
        await _sessionStorage.DeleteAsync(UserProfileKey);
        _currentUser = null;
        _authStateProvider.MarkUserAsLoggedOut();
        Console.WriteLine("Logout complete");
    }

    public async Task<bool> IsAuthenticatedAsync()
    {
        try
        {
            var tokenResult = await _sessionStorage.GetAsync<string>(AuthTokenKey);
            if (!tokenResult.Success || string.IsNullOrEmpty(tokenResult.Value))
            {
                Console.WriteLine("No token found in session storage");
                return false;
            }

            var expiryResult = await _sessionStorage.GetAsync<string>(TokenExpiryKey);
            if (expiryResult.Success && DateTime.TryParse(expiryResult.Value, out var expiry))
            {
                var isValid = expiry > DateTime.UtcNow.AddMinutes(5);
                Console.WriteLine($"Token expiry: {expiry}, Is valid: {isValid}");
                return isValid;
            }

            Console.WriteLine("Token expiry not found or invalid");
            return false;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"IsAuthenticated error: {ex.Message}");
            return false;
        }
    }

    public async Task<UserProfile?> GetUserProfileAsync()
    {
        if (_currentUser != null)
            return _currentUser;

        try
        {
            var result = await _sessionStorage.GetAsync<UserProfile>(UserProfileKey);
            if (result.Success)
            {
                _currentUser = result.Value;
                Console.WriteLine($"User profile loaded: {_currentUser?.Name}");
            }
            return _currentUser;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetUserProfile error: {ex.Message}");
            return null;
        }
    }

    public async Task<string?> GetAccessTokenAsync()
    {
        try
        {
            var isAuthenticated = await IsAuthenticatedAsync();
            if (!isAuthenticated)
            {
                Console.WriteLine("User not authenticated");
                return null;
            }

            var result = await _sessionStorage.GetAsync<string>(AuthTokenKey);
            return result.Success ? result.Value : null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"GetAccessToken error: {ex.Message}");
            return null;
        }
    }

    // In the SaveAuthTokenAsync method, also save which token to use
    private async Task SaveAuthTokenAsync(AuthToken token)
    {
        Console.WriteLine("Saving auth token...");
        
        // Save the ID token for API calls (this is what the API validates)
        var tokenToUse = token.IdToken ?? token.AccessToken;
        
        await _sessionStorage.SetAsync(AuthTokenKey, tokenToUse);
        if (!string.IsNullOrEmpty(token.RefreshToken))
        {
            await _sessionStorage.SetAsync(RefreshTokenKey, token.RefreshToken);
        }
        await _sessionStorage.SetAsync(TokenExpiryKey, token.ExpiresAt.ToString("o"));
        Console.WriteLine($"Auth token saved successfully (using {(token.IdToken != null ? "ID token" : "access token")})");
    }

    private async Task<UserProfile?> LoadUserProfileFromTokenAsync(string token)
    {
        try
        {
            Console.WriteLine("Loading user profile from token...");
            var handler = new JwtSecurityTokenHandler();
            var jwtToken = handler.ReadJwtToken(token);

            _currentUser = new UserProfile
            {
                Id = jwtToken.Claims.FirstOrDefault(c => c.Type == "sub")?.Value ?? string.Empty,
                Email = jwtToken.Claims.FirstOrDefault(c => c.Type == "email")?.Value ?? string.Empty,
                Name = jwtToken.Claims.FirstOrDefault(c => c.Type == "name")?.Value ?? string.Empty,
                Picture = jwtToken.Claims.FirstOrDefault(c => c.Type == "picture")?.Value
            };

            if (_currentUser != null)
            {
                Console.WriteLine($"User profile created: {_currentUser.Name} ({_currentUser.Email})");
                await _sessionStorage.SetAsync(UserProfileKey, _currentUser);
                return _currentUser;
            }
            
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading user profile: {ex.Message}");
            Console.WriteLine($"Stack trace: {ex.StackTrace}");
            return null;
        }
    }

    private Dictionary<string, string> ParseHashFragment(string hash)
    {
        var result = new Dictionary<string, string>();
        if (string.IsNullOrEmpty(hash)) return result;

        hash = hash.TrimStart('#');
        var pairs = hash.Split('&');
        
        foreach (var pair in pairs)
        {
            var kv = pair.Split('=');
            if (kv.Length == 2)
            {
                result[Uri.UnescapeDataString(kv[0])] = Uri.UnescapeDataString(kv[1]);
            }
        }

        return result;
    }

    private async Task<string> GetBaseUrlAsync()
    {
        return await _jsRuntime.InvokeAsync<string>("eval", "window.location.origin");
    }
}