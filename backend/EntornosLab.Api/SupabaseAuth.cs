using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EntornosLab.Api;

internal sealed class SupabaseAuth(HttpClient http)
{
    public const string Scheme = "Supabase";

    public async Task<Guid?> ValidateAsync(string token, CancellationToken ct)
    {
        using var request = CreateRequest(HttpMethod.Get, token);
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return null;

        response.EnsureSuccessStatusCode();
        var user = await response.Content.ReadFromJsonAsync<AuthUser>(ct);
        return user is not null && user.Id != Guid.Empty ? user.Id : null;
    }

    public async Task<bool> ChangePasswordAsync(string token, Guid userId, string current, string next, CancellationToken ct)
    {
        using var request = CreateRequest(HttpMethod.Put, token);
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { current_password = current, password = next }),
            Encoding.UTF8, "application/json");
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity
            or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return false;

        response.EnsureSuccessStatusCode();
        var user = await response.Content.ReadFromJsonAsync<AuthUser>(ct);
        if (user?.Id != userId)
            throw new HttpRequestException("Auth no confirmó la identidad esperada.");

        return true;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string token) =>
        new(method, "user") { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) } };

    private sealed record AuthUser(Guid Id);
}

internal sealed record SupabaseSession(Guid UserId, string Token, long AuthenticatedAt, bool WithPassword);
internal sealed record SupabaseIssuer(string Value);

internal sealed class SupabaseAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, SupabaseAuth auth, SupabaseIssuer issuer)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) ||
            !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(header.Parameter))
            return AuthenticateResult.NoResult();

        var token = header.Parameter;
        try
        {
            if (!new JsonWebTokenHandler().CanReadToken(token))
                return AuthenticateResult.Fail("Token inválido.");

            var jwt = new JsonWebToken(token);
            if (jwt.Issuer != issuer.Value || !jwt.Audiences.Contains("authenticated", StringComparer.Ordinal) ||
                jwt.GetClaim("role")?.Value != "authenticated" ||
                (jwt.TryGetPayloadValue<bool>("is_anonymous", out var anonymous) && anonymous) ||
                !Guid.TryParse(jwt.Subject, out var subject) || subject == Guid.Empty ||
                !Guid.TryParse(jwt.GetClaim("session_id")?.Value, out var sessionId) || sessionId == Guid.Empty)
                return AuthenticateResult.Fail("Token inválido.");

            // Los claims se usan solo después de que Auth valide el token en el proyecto configurado.
            if (await auth.ValidateAsync(token, Context.RequestAborted) != subject)
                return AuthenticateResult.Fail("Token inválido.");

            var methods = jwt.TryGetPayloadValue<JsonElement>("amr", out var amr) && amr.ValueKind == JsonValueKind.Array
                ? amr.EnumerateArray().Where(IsPrimaryMethod).ToArray()
                : [];
            var authenticatedAt = methods.Select(method => method.GetProperty("timestamp").GetInt64()).DefaultIfEmpty().Max();
            var withPassword = methods.Any(method => method.GetProperty("method").GetString() == "password");
            Context.Features.Set(new SupabaseSession(subject, token, authenticatedAt, withPassword));
            var identity = new ClaimsIdentity([new Claim("sub", subject.ToString("D"))], Scheme.Name);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
        }
        catch (Exception ex) when (ex is ArgumentException or JsonException or FormatException)
        {
            return AuthenticateResult.Fail("Token inválido.");
        }
    }

    private static bool IsPrimaryMethod(JsonElement item) =>
        item.ValueKind == JsonValueKind.Object &&
        item.TryGetProperty("method", out var method) && method.ValueKind == JsonValueKind.String &&
        method.GetString() is "password" or "oauth" &&
        item.TryGetProperty("timestamp", out var at) && at.ValueKind == JsonValueKind.Number && at.TryGetInt64(out _);
}
