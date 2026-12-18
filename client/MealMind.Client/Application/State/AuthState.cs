using System.Text;
using System.Text.Json;
using Blazored.LocalStorage;
using MealMind.Shared.Contracts.Dto.Identity;

namespace MealMind.Client.Application.State;

public class AuthState
{
    private const string TokenKey = "authToken";
    private const string UserKey = "currentUser";

    private readonly ILocalStorageService _localStorageService;
    private string? _token;
    public event Action? OnChange;
    public bool IsAuthenticated => CurrentUser != null && !string.IsNullOrEmpty(_token);
    public bool HasExpiredToken => !string.IsNullOrEmpty(_token) && IsTokenExpired(_token);
    public bool IsProfileLoaded { get; private set; }
    public IdentityDto? CurrentUser { get; private set; }

    public AuthState(ILocalStorageService localStorageService)
    {
        _localStorageService = localStorageService;
    }

    public async Task InitializeAsync()
    {
        _token = await _localStorageService.GetItemAsync<string>(TokenKey);
        CurrentUser = await _localStorageService.GetItemAsync<IdentityDto>(UserKey);

        // Drop partial or expired stored sessions so the user lands cleanly on /login.
        if ((CurrentUser is null && !string.IsNullOrEmpty(_token)) ||
            (CurrentUser is not null && string.IsNullOrEmpty(_token)) ||
            HasExpiredToken)
        {
            await LogoutAsync();
            return;
        }

        NotifyStateChanged();
    }

    public async Task LoginAsync(IdentityDto user, string token)
    {
        await _localStorageService.SetItemAsync(TokenKey, token);
        await _localStorageService.SetItemAsync(UserKey, user);

        CurrentUser = user;
        _token = token;
        IsProfileLoaded = false;

        NotifyStateChanged();
    }

    public async Task UpdateUserAsync(IdentityDto user)
    {
        if (string.IsNullOrEmpty(_token))
            return;

        await _localStorageService.SetItemAsync(UserKey, user);
        CurrentUser = user;
        IsProfileLoaded = true;

        NotifyStateChanged();
    }

    public async Task LogoutAsync()
    {
        CurrentUser = null;
        _token = null;
        IsProfileLoaded = false;

        await _localStorageService.RemoveItemAsync(TokenKey);
        await _localStorageService.RemoveItemAsync(UserKey);

        NotifyStateChanged();
    }

    public string? GetToken() => IsAuthenticated ? _token : null;

    private void NotifyStateChanged()
        => OnChange?.Invoke();

    /// <summary>Reads the "exp" claim from the JWT payload. Unreadable tokens are treated as expired.</summary>
    private static bool IsTokenExpired(string token)
    {
        try
        {
            var parts = token.Split('.');
            if (parts.Length != 3)
                return true;

            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');

            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            if (!doc.RootElement.TryGetProperty("exp", out var exp) || !exp.TryGetInt64(out var expSeconds))
                return false; // no expiry claim -> let the API decide

            return DateTimeOffset.FromUnixTimeSeconds(expSeconds) <= DateTimeOffset.UtcNow;
        }
        catch
        {
            return true;
        }
    }
}
