using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using NovelReader.Client.Models;

namespace NovelReader.Client.Services;

public sealed class AuthService : IAuthService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;
    private readonly IJSRuntime _js;
    private readonly ILogger<AuthService> _logger;
    private SupabaseConfig _config = new();
    private SupabaseSession? _session;

    public AuthService(HttpClient http, IJSRuntime js, ILogger<AuthService> logger)
    {
        _http = http;
        _js = js;
        _logger = logger;
    }

    public bool IsConfigured => _config.IsConfigured;
    public bool IsSignedIn => _session is not null && SupabaseSessionPolicy.IsValid(_session);
    public bool IsInitialized { get; private set; }
    public string? Email => _session?.User?.Email;
    public string? SessionPersistenceWarning { get; private set; }
    internal string? UserId => _session?.User?.Id;
    internal string? AccessToken => _session?.AccessToken;
    internal SupabaseConfig Config => _config;
    public event Action? Changed;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var stored = await _js.InvokeAsync<string?>("novelReader.account.getSession", cancellationToken);
            if (!string.IsNullOrWhiteSpace(stored))
            {
                _session = JsonSerializer.Deserialize<SupabaseSession>(stored, JsonOptions);
                if (_session is not null && !SupabaseSessionPolicy.IsValid(_session))
                {
                    await ClearSessionAsync(cancellationToken);
                }
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Discarding an invalid persisted authentication session.");
            await ClearSessionAsync(cancellationToken);
        }
        catch (JSException ex)
        {
            _logger.LogWarning(ex, "Browser session storage is unavailable.");
            SessionPersistenceWarning = "This browser could not restore a saved sign-in. You can still continue as a guest.";
        }

        try
        {
            _config = await _http.GetFromJsonAsync<SupabaseConfig>("api/config", cancellationToken) ?? new();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogInformation(ex, "Cloud configuration is unavailable while offline; local reading remains available.");
            _config = new();
        }

        if (_config.IsConfigured
            && _session is not null
            && SupabaseSessionPolicy.NeedsRefresh(_session, DateTimeOffset.UtcNow))
        {
            await RefreshSessionAsync(cancellationToken);
        }
        IsInitialized = true;
        Changed?.Invoke();
    }

    public async Task SignUpAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        using var request = CreateRequest(HttpMethod.Post, "auth/v1/signup");
        request.Content = JsonContent.Create(new { email, password });
        using var response = await SendAsync(request, cancellationToken);
        var auth = await ReadAuthResponseAsync(response, cancellationToken);
        if (auth.AccessToken is null || auth.User is null)
        {
            throw new InvalidOperationException("Your account was created. Check your email to confirm it, then sign in.");
        }

        await SetSessionAsync(CreateSession(auth), cancellationToken);
    }

    public async Task SignInAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var path = "auth/v1/token?grant_type=password";
        using var request = CreateRequest(HttpMethod.Post, path);
        request.Content = JsonContent.Create(new { email, password });
        using var response = await SendAsync(request, cancellationToken);
        var auth = await ReadAuthResponseAsync(response, cancellationToken);
        if (auth.AccessToken is null || auth.User is null)
        {
            throw new InvalidOperationException("Sign-in did not return an authenticated session. Try confirming your email first.");
        }

        await SetSessionAsync(CreateSession(auth), cancellationToken);
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (_config.IsConfigured && _session is not null)
            {
                using var request = CreateRequest(HttpMethod.Post, "auth/v1/logout", authenticated: true);
                using var response = await SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Supabase sign-out returned HTTP {StatusCode}; clearing the local session.", (int)response.StatusCode);
                }
            }
        }
        finally
        {
            await ClearSessionAsync(cancellationToken);
            Changed?.Invoke();
        }
    }

    internal HttpRequestMessage CreateRequest(HttpMethod method, string path, bool authenticated = false)
    {
        EnsureConfigured();
        var request = new HttpRequestMessage(method, new Uri($"{_config.Url!.TrimEnd('/')}/{path}"));
        request.Headers.Add("apikey", _config.AnonKey);
        if (authenticated && _session is not null)
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _session.AccessToken);
        }
        else
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _config.AnonKey);
        }
        return request;
    }

    internal async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        await _http.SendAsync(request, cancellationToken);

    internal void EnsureAuthenticated()
    {
        EnsureConfigured();
        if (!IsSignedIn)
        {
            throw new InvalidOperationException("Sign in to sync your library.");
        }
    }

    internal static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = await ReadErrorMessageAsync(response, cancellationToken);
        throw new InvalidOperationException(message);
    }

    private async Task RefreshSessionAsync(CancellationToken cancellationToken)
    {
        if (_session is null || string.IsNullOrWhiteSpace(_session.RefreshToken))
        {
            await ClearSessionAsync(cancellationToken);
            return;
        }

        try
        {
            using var request = CreateRequest(HttpMethod.Post, "auth/v1/token?grant_type=refresh_token");
            request.Content = JsonContent.Create(new { refresh_token = _session.RefreshToken });
            using var response = await SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogInformation("The saved Supabase session could not be refreshed; clearing it.");
                await ClearSessionAsync(cancellationToken);
                return;
            }

            var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions, cancellationToken);
            if (auth?.AccessToken is null || auth.User is null)
            {
                await ClearSessionAsync(cancellationToken);
                return;
            }

            await SetSessionAsync(CreateSession(auth), cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Could not refresh the saved Supabase session.");
        }
    }

    internal async Task EnsureFreshSessionAsync(CancellationToken cancellationToken)
    {
        if (_session is not null && SupabaseSessionPolicy.NeedsRefresh(_session, DateTimeOffset.UtcNow))
        {
            await RefreshSessionAsync(cancellationToken);
        }
    }

    private async Task SetSessionAsync(SupabaseSession session, CancellationToken cancellationToken)
    {
        _session = session;
        try
        {
            await _js.InvokeVoidAsync("novelReader.account.setSession", cancellationToken, JsonSerializer.Serialize(session, JsonOptions));
            SessionPersistenceWarning = null;
        }
        catch (JSException ex)
        {
            _logger.LogWarning(ex, "Could not persist the authentication session in browser storage.");
            SessionPersistenceWarning = "You’re signed in for this visit, but this browser could not save the session for next time.";
        }
        Changed?.Invoke();
    }

    private async Task ClearSessionAsync(CancellationToken cancellationToken)
    {
        _session = null;
        try
        {
            await _js.InvokeVoidAsync("novelReader.account.clearSession", cancellationToken);
        }
        catch (JSException ex)
        {
            _logger.LogWarning(ex, "Could not clear the persisted session from browser storage.");
        }
    }

    private static SupabaseSession CreateSession(AuthResponse response) => new()
    {
        AccessToken = response.AccessToken ?? "",
        RefreshToken = response.RefreshToken ?? "",
        ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(response.ExpiresIn ?? 3600).ToUnixTimeSeconds(),
        User = response.User!
    };

    private async Task<AuthResponse> ReadAuthResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(await ReadErrorMessageAsync(response, cancellationToken));
        }

        return await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Supabase returned an empty authentication response.");
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            var error = JsonSerializer.Deserialize<AuthError>(body, JsonOptions);
            var message = error?.Message ?? error?.Msg ?? error?.ErrorDescription ?? error?.Error;
            if (!string.IsNullOrWhiteSpace(message))
            {
                return message switch
                {
                    var value when value.Contains("Invalid login", StringComparison.OrdinalIgnoreCase) => "That email and password combination was not recognized.",
                    var value when value.Contains("already registered", StringComparison.OrdinalIgnoreCase) => "An account already uses that email. Try signing in instead.",
                    var value when value.Contains("password", StringComparison.OrdinalIgnoreCase) && value.Contains("least", StringComparison.OrdinalIgnoreCase) => "Choose a password with at least six characters.",
                    _ => message
                };
            }
        }
        catch (JsonException)
        {
        }
        return $"Supabase request failed (HTTP {(int)response.StatusCode}). Check the project configuration and try again.";
    }

    private void EnsureConfigured()
    {
        if (!_config.IsConfigured)
        {
            throw new InvalidOperationException("Cloud accounts are not configured for this app. You can continue reading as a guest.");
        }
    }

    private sealed class AuthResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }
        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }
        [JsonPropertyName("expires_in")]
        public int? ExpiresIn { get; set; }
        [JsonPropertyName("user")]
        public SupabaseUser? User { get; set; }
    }

    private sealed class AuthError
    {
        public string? Message { get; set; }
        public string? Msg { get; set; }
        [JsonPropertyName("error_description")]
        public string? ErrorDescription { get; set; }
        public string? Error { get; set; }
    }
}
