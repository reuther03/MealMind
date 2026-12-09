using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MealMind.Client.Application.State;
using MealMind.Client.Infrastructure.Abstractions;
using MealMind.Shared.Contracts.Result;
using Microsoft.AspNetCore.Components;

namespace MealMind.Client.Infrastructure;

/// <summary>
/// Single entry point for HTTP calls to the API.
/// - attaches the JWT per request (no shared DefaultRequestHeaders state),
/// - unwraps the backend Result{T} envelope,
/// - turns HTTP/network failures into a failed Result with a readable message,
/// - on 401 for a logged-in user: logs out and redirects to /login.
/// </summary>
public class ApiClient : IApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _client;
    private readonly AuthState _authState;
    private readonly NavigationManager _navigation;

    public ApiClient(HttpClient client, AuthState authState, NavigationManager navigation)
    {
        _client = client;
        _authState = authState;
        _navigation = navigation;
    }

    public Task<Result<T>> GetAsync<T>(string endpoint)
        => SendAsync<T>(HttpMethod.Get, endpoint);

    public Task<Result<T>> PostAsync<T>(string endpoint, object? data = null)
        => SendAsync<T>(HttpMethod.Post, endpoint, data is null ? null : JsonContent.Create(data, options: JsonOptions));

    public Task<Result<T>> PutAsync<T>(string endpoint, object data)
        => SendAsync<T>(HttpMethod.Put, endpoint, JsonContent.Create(data, options: JsonOptions));

    public Task<Result<T>> PatchAsync<T>(string endpoint, object data)
        => SendAsync<T>(HttpMethod.Patch, endpoint, JsonContent.Create(data, options: JsonOptions));

    public Task<Result<T>> PostMultipartAsync<T>(string endpoint, MultipartFormDataContent content)
        => SendAsync<T>(HttpMethod.Post, endpoint, content);

    public async Task<Result> DeleteAsync(string endpoint)
        => await SendAsync<object?>(HttpMethod.Delete, endpoint);

    private async Task<Result<T>> SendAsync<T>(HttpMethod method, string endpoint, HttpContent? content = null)
    {
        try
        {
            if (_authState.HasExpiredToken)
            {
                await _authState.LogoutAsync();
                _navigation.NavigateTo("login", replace: true);
                return Fail<T>(401, "Your session has expired. Please sign in again.");
            }

            using var request = new HttpRequestMessage(method, endpoint);
            request.Content = content;

            var token = _authState.GetToken();
            if (!string.IsNullOrEmpty(token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return await HandleUnauthorizedAsync<T>(body);

            var result = TryParseResult<T>(body);

            if (response.IsSuccessStatusCode)
            {
                if (result is not null)
                    return result;

                if (response.StatusCode == HttpStatusCode.NoContent)
                    return Result<T>.Ok(default!);

                // Usually a stale app in the browser tab expecting an older response shape - a reload fixes it.
                return Fail<T>((int)response.StatusCode,
                    "Unexpected response from the server. Please refresh the page (Ctrl+F5) - the app may be out of date.");
            }

            // Non-2xx: prefer backend message, then ProblemDetails, then generic text.
            return Fail<T>((int)response.StatusCode,
                result?.Message ?? ExtractErrorMessage(body) ?? $"Request failed ({(int)response.StatusCode}).");
        }
        catch (HttpRequestException)
        {
            return Fail<T>(503, "Cannot reach the server. Check your connection and try again.");
        }
        catch (TaskCanceledException)
        {
            return Fail<T>(408, "Request timed out.");
        }
        catch (Exception ex)
        {
            return Fail<T>(500, $"Unexpected error: {ex.Message}");
        }
    }

    private async Task<Result<T>> HandleUnauthorizedAsync<T>(string body)
    {
        // Only a logged-in user can have an expired session. For anonymous calls (e.g. wrong password on sign-in)
        // just surface the message.
        if (_authState.IsAuthenticated)
        {
            await _authState.LogoutAsync();
            _navigation.NavigateTo("login", replace: true);
            return Fail<T>(401, "Your session has expired. Please sign in again.");
        }

        return Fail<T>(401, TryParseResult<T>(body)?.Message ?? ExtractErrorMessage(body) ?? "Unauthorized.");
    }

    private static Result<T>? TryParseResult<T>(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            // Only treat it as a Result envelope if it contains an "isSuccess" property (case-insensitive).
            var hasEnvelope = false;
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, "isSuccess", StringComparison.OrdinalIgnoreCase))
                {
                    hasEnvelope = true;
                    break;
                }
            }

            return hasEnvelope ? doc.RootElement.Deserialize<Result<T>>(JsonOptions) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            // ASP.NET validation ProblemDetails: { errors: { field: [msg, ...] } }
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var messages = errors.EnumerateObject()
                    .SelectMany(p => p.Value.ValueKind == JsonValueKind.Array
                        ? p.Value.EnumerateArray().Select(e => e.GetString())
                        : new string?[] { p.Value.ToString() })
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .ToList();

                if (messages.Count > 0)
                    return string.Join(" ", messages);
            }

            foreach (var key in new[] { "message", "detail", "title" })
            {
                if (root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String)
                    return value.GetString();
            }
        }
        catch (JsonException)
        {
            // Plain-text body
            return body.Length <= 200 ? body : null;
        }

        return null;
    }

    private static Result<T> Fail<T>(int statusCode, string message)
        => new() { IsSuccess = false, StatusCode = statusCode, Message = message };
}
