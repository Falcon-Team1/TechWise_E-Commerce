using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace TechWise.Api.Tests;

/// <summary>
/// Phase 7: account completion. Every test drives the real HTTP API. Password-reset links are read
/// from the development email outbox the host actually wrote, so the tests exercise the same
/// delivery path a local developer uses. No external provider is configured or contacted.
/// </summary>
[Collection("sqlserver")]
public sealed partial class Phase7AccountSecurityTests(SqlServerFixture fixture)
{
    private const string Password = "TechWise123!";
    private const string NewPassword = "Replacement456!";

    [GeneratedRegex(@"token=([A-Za-z0-9_\-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex ResetTokenPattern();

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private string OutboxPath() =>
        Path.Combine(Path.GetTempPath(), "techwise-email-tests", fixture.DatabaseName);

    private async Task<(string AccessToken, string RefreshToken, Guid UserId, string Email)> RegisterSessionAsync(
        string? email = null)
    {
        email ??= $"phase7.{Guid.NewGuid():N}@techwise.test";

        var response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            displayName = "Phase Seven",
            password = Password
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);

        return (
            body.GetProperty("accessToken").GetString()!,
            body.GetProperty("refreshToken").GetString()!,
            Guid.Parse(body.GetProperty("user").GetProperty("userId").GetString()!),
            email);
    }

    private async Task<(string AccessToken, string RefreshToken)> SignInSessionAsync(string email, string password)
    {
        var response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/sign-in", new { email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadAsync(response);
        return (body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
    }

    /// <summary>
    /// Reads the newest development message for a recipient and extracts the raw reset token. The
    /// delivery call completes before the request returns, so the file is already on disk.
    /// </summary>
    private async Task<string> ReadResetTokenAsync(string email, DateTimeOffset requestedAfter)
    {
        var directory = OutboxPath();
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < deadline)
        {
            var match = Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.eml")
                    .Select(path => new FileInfo(path))
                    .Where(file => file.LastWriteTimeUtc >= requestedAfter.UtcDateTime.AddSeconds(-1))
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .Select(file => File.ReadAllText(file.FullName))
                    .FirstOrDefault(content => content.Contains(email, StringComparison.OrdinalIgnoreCase))
                : null;

            if (match is not null)
            {
                var token = ResetTokenPattern().Match(match);

                if (token.Success)
                {
                    return token.Groups[1].Value;
                }
            }

            await Task.Delay(50);
        }

        throw new InvalidOperationException($"No reset message for {email} was written to the development outbox.");
    }

    [Fact]
    public async Task Reset_request_never_reveals_whether_the_account_exists()
    {
        var (_, _, _, knownEmail) = await RegisterSessionAsync();
        var unknownEmail = $"missing.{Guid.NewGuid():N}@techwise.test";

        var known = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/request",
            new { email = knownEmail });
        var unknown = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/request",
            new { email = unknownEmail });
        var malformed = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/request",
            new { email = "not-an-email" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, malformed.StatusCode);

        var knownBody = await known.Content.ReadAsStringAsync();
        var unknownBody = await unknown.Content.ReadAsStringAsync();
        var malformedBody = await malformed.Content.ReadAsStringAsync();

        Assert.Equal(knownBody, unknownBody);
        Assert.Equal(knownBody, malformedBody);
    }

    [Fact]
    public async Task Reset_link_is_single_use_and_revokes_every_refresh_session()
    {
        var (_, refreshBeforeReset, _, email) = await RegisterSessionAsync();

        var requestedAt = DateTimeOffset.UtcNow;
        var requested = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/request",
            new { email });
        Assert.Equal(HttpStatusCode.Accepted, requested.StatusCode);

        var token = await ReadResetTokenAsync(email, requestedAt);

        var validated = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/validate",
            new { token });
        Assert.Equal(HttpStatusCode.OK, validated.StatusCode);
        Assert.True((await ReadAsync(validated)).GetProperty("isValid").GetBoolean());

        var completed = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/complete",
            new { token, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, completed.StatusCode);

        // The old password no longer signs in; the new one does.
        var oldSignIn = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/sign-in",
            new { email, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldSignIn.StatusCode);

        var (_, newRefresh) = await SignInSessionAsync(email, NewPassword);
        Assert.False(string.IsNullOrWhiteSpace(newRefresh));

        // The pre-reset refresh token is revoked.
        var staleRefresh = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = refreshBeforeReset });
        Assert.Equal(HttpStatusCode.Unauthorized, staleRefresh.StatusCode);

        // Resetting again with the same link is rejected and does not change the password back.
        var reused = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/complete",
            new { token, newPassword = "AnotherPass789!" });
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);

        var reusedBody = await ReadAsync(reused);
        Assert.Equal("password_reset_token_invalid", reusedBody.GetProperty("code").GetString());

        var (_, stillNewPassword) = await SignInSessionAsync(email, NewPassword);
        Assert.False(string.IsNullOrWhiteSpace(stillNewPassword));
    }

    [Fact]
    public async Task Expired_reset_link_is_rejected_without_consuming_the_password()
    {
        var (_, _, userId, email) = await RegisterSessionAsync();

        var requestedAt = DateTimeOffset.UtcNow;
        await fixture.Client.PostAsJsonAsync("/api/v1/auth/password-reset/request", new { email });
        var token = await ReadResetTokenAsync(email, requestedAt);

        var db = await fixture.CreateContextAsync();
        var stored = await db.PasswordResetTokens.SingleAsync(item => item.UserId == userId);
        stored.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        var validated = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/validate",
            new { token });
        Assert.Equal(HttpStatusCode.OK, validated.StatusCode);
        Assert.False((await ReadAsync(validated)).GetProperty("isValid").GetBoolean());

        var completed = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/complete",
            new { token, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.BadRequest, completed.StatusCode);

        // The existing password is untouched.
        var (_, refresh) = await SignInSessionAsync(email, Password);
        Assert.False(string.IsNullOrWhiteSpace(refresh));
    }

    [Fact]
    public async Task Refresh_rotates_once_and_reuse_of_a_consumed_token_revokes_the_family()
    {
        var (_, firstRefresh, _, _) = await RegisterSessionAsync();

        var rotated = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = firstRefresh });
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);

        var rotatedBody = await ReadAsync(rotated);
        var secondRefresh = rotatedBody.GetProperty("refreshToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(secondRefresh));
        Assert.NotEqual(firstRefresh, secondRefresh);

        // The consumed token is rejected when presented again.
        var replay = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = firstRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("invalid_session", (await ReadAsync(replay)).GetProperty("code").GetString());

        // Reuse is treated as theft: the whole family, including the freshly rotated token, is dead.
        var afterTheft = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken = secondRefresh });
        Assert.Equal(HttpStatusCode.Unauthorized, afterTheft.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_presented_refresh_session()
    {
        var (accessToken, refreshToken, _, _) = await RegisterSessionAsync();

        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var refresh = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task A_weak_new_password_is_rejected_with_field_errors_and_leaves_the_link_usable()
    {
        var (_, _, _, email) = await RegisterSessionAsync();

        var requestedAt = DateTimeOffset.UtcNow;
        await fixture.Client.PostAsJsonAsync("/api/v1/auth/password-reset/request", new { email });
        var token = await ReadResetTokenAsync(email, requestedAt);

        var weak = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/complete",
            new { token, newPassword = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        var body = await ReadAsync(weak);
        Assert.True(body.TryGetProperty("errors", out var errors));
        Assert.True(errors.TryGetProperty("newPassword", out _));

        // The failed attempt did not consume the link; a compliant password still works.
        var strong = await fixture.Client.PostAsJsonAsync(
            "/api/v1/auth/password-reset/complete",
            new { token, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, strong.StatusCode);
    }
}
