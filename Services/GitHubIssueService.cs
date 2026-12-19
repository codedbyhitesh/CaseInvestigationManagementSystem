using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CaseInvestigationManagementSystem.Services;

public sealed record GitHubIssuePreview(
    string HtmlUrl,
    string Title,
    string State,
    int Number,
    string Repository,
    string Author,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<string> Labels);

public sealed class GitHubIssueService
{
    private static readonly Regex OwnerPattern = new(@"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex RepoPattern = new(@"\A[A-Za-z0-9_.-]{1,100}\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly HttpClient _httpClient;

    public GitHubIssueService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GitHubIssuePreview?> GetPublicIssueAsync(string issueUrl, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(issueUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.Port != 443)
        {
            throw new ArgumentException("Use a public URL in the format https://github.com/owner/repository/issues/number.");
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 4 ||
            !OwnerPattern.IsMatch(segments[0]) ||
            !RepoPattern.IsMatch(segments[1]) ||
            !string.Equals(segments[2], "issues", StringComparison.Ordinal) ||
            !int.TryParse(segments[3], NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0)
        {
            throw new ArgumentException("Use a public issue URL in the format https://github.com/owner/repository/issues/number.");
        }

        var owner = Uri.EscapeDataString(segments[0]);
        var repository = Uri.EscapeDataString(segments[1]);
        using var response = await _httpClient.GetAsync(
            $"https://api.github.com/repos/{owner}/{repository}/issues/{number}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<GitHubIssueResponse>(cancellationToken: cancellationToken);
        if (payload is null || string.IsNullOrWhiteSpace(payload.HtmlUrl) || string.IsNullOrWhiteSpace(payload.Title))
            return null;

        return new GitHubIssuePreview(
            payload.HtmlUrl,
            payload.Title,
            payload.State ?? "unknown",
            payload.Number,
            $"{segments[0]}/{segments[1]}",
            payload.User?.Login ?? "unknown",
            payload.UpdatedAt,
            payload.Labels?.Select(label => label.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToArray() ?? []);
    }

    private sealed class GitHubIssueResponse
    {
        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("state")]
        public string? State { get; init; }

        [JsonPropertyName("number")]
        public int Number { get; init; }

        [JsonPropertyName("updated_at")]
        public DateTimeOffset UpdatedAt { get; init; }

        [JsonPropertyName("user")]
        public GitHubIssueUser? User { get; init; }

        [JsonPropertyName("labels")]
        public List<GitHubIssueLabel>? Labels { get; init; }
    }

    private sealed class GitHubIssueUser
    {
        [JsonPropertyName("login")]
        public string? Login { get; init; }
    }

    private sealed class GitHubIssueLabel
    {
        [JsonPropertyName("name")]
        public string? Name { get; init; }
    }
}
