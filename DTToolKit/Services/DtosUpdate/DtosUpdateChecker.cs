#nullable enable

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DTToolKit.Services.DTOSUpdate
{
    public enum DTOSUpdateCheckOutcome
    {
        SkippedNotDTOS,
        SkippedDisabled,
        SkippedThrottled,
        SkippedRateLimited,
        UpToDate,
        UpdateAvailable,
        Failed,
        NoReleases
    }

    public sealed record DTOSUpdateCheckResult(
        DTOSUpdateCheckOutcome Outcome,
        string? InstalledVersion,
        DTOSCachedRelease? Latest,
        DTOSUpdateNotifyReason NotifyReason,
        bool ShouldNotify,
        string? UserMessageKey);

    public sealed class DTOSUpdateChecker
    {
        /// <summary>
        /// Override for tests or host wiring. Defaults to a no-op until the app assigns
        /// <see cref="DTOSInstalledVersion.GetInstalledDTOSVersion"/>.
        /// </summary>
        public static Func<string?> InstalledVersionProvider { get; set; } = static () => null;

        private static readonly Lazy<DTOSUpdateChecker> DefaultInstance = new(() =>
            new DTOSUpdateChecker(
                new DTOSUpdateSettingsStore(),
                CreateDefaultHttpClient(),
                () => DateTimeOffset.UtcNow,
                () => InstalledVersionProvider()));

        private readonly DTOSUpdateSettingsStore _settings;
        private readonly HttpClient _httpClient;
        private readonly Func<DateTimeOffset> _utcNow;
        private readonly Func<string?> _getInstalledVersion;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private bool _notifiedThisSession;

        public DTOSUpdateChecker(
            DTOSUpdateSettingsStore settings,
            HttpClient httpClient,
            Func<DateTimeOffset>? utcNow = null,
            Func<string?>? getInstalledVersion = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
            _getInstalledVersion = getInstalledVersion ?? (() => InstalledVersionProvider());
        }

        public static DTOSUpdateChecker Default => DefaultInstance.Value;

        public DTOSUpdateSettingsStore Settings => _settings;

        public bool HasNotifiedThisSession => _notifiedThisSession;

        public void MarkNotifiedThisSession() => _notifiedThisSession = true;

        public async Task<DTOSUpdateCheckResult> CheckAsync(
            bool forceRefresh = false,
            bool ignoreSessionGate = false,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                DateTimeOffset now = _utcNow();
                DTOSUpdateSettingsDocument snapshot = _settings.Snapshot();

                string? installed = _getInstalledVersion();
                if (string.IsNullOrWhiteSpace(installed))
                {
                    return new DTOSUpdateCheckResult(
                        DTOSUpdateCheckOutcome.SkippedNotDTOS,
                        null,
                        snapshot.CachedRelease,
                        DTOSUpdateNotifyReason.InstalledUnknown,
                        ShouldNotify: false,
                        UserMessageKey: null);
                }

                if (!forceRefresh && !snapshot.Enabled)
                {
                    return new DTOSUpdateCheckResult(
                        DTOSUpdateCheckOutcome.SkippedDisabled,
                        installed,
                        snapshot.CachedRelease,
                        DTOSUpdateNotifyReason.Disabled,
                        ShouldNotify: false,
                        UserMessageKey: null);
                }

                if (DTOSUpdateDecision.IsRateLimited(snapshot.RateLimitRetryAfterUtc, now))
                {
                    return FinishWithCache(
                        DTOSUpdateCheckOutcome.SkippedRateLimited,
                        installed,
                        snapshot,
                        now,
                        forceRefresh,
                        ignoreSessionGate,
                        "DTOSUpdate_CouldNotCheck");
                }

                if (!forceRefresh &&
                    DTOSUpdateDecision.IsWithinCheckInterval(snapshot.LastSuccessfulCheckUtc, now))
                {
                    return FinishWithCache(
                        DTOSUpdateCheckOutcome.SkippedThrottled,
                        installed,
                        snapshot,
                        now,
                        forceRefresh,
                        ignoreSessionGate,
                        null);
                }

                FetchResult fetch = await FetchLatestAsync(snapshot, now, cancellationToken)
                    .ConfigureAwait(false);

                snapshot = _settings.Snapshot();
                DTOSCachedRelease? latest = fetch.Release ?? snapshot.CachedRelease;

                if (fetch.Status == FetchStatus.NoReleases)
                {
                    return new DTOSUpdateCheckResult(
                        DTOSUpdateCheckOutcome.NoReleases,
                        installed,
                        null,
                        DTOSUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTOSUpdate_VersionUnknown");
                }

                if (string.IsNullOrWhiteSpace(DTOSUpdateConstants.ReleasesApiUrl))
                {
                    return new DTOSUpdateCheckResult(
                        DTOSUpdateCheckOutcome.NoReleases,
                        installed,
                        null,
                        DTOSUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTOSUpdate_VersionUnknown");
                }

                // 304 with no cached release, or a failed fetch with nothing usable.
                if (fetch.Status == FetchStatus.Failed ||
                    (fetch.Status == FetchStatus.NotModified && latest is null) ||
                    (fetch.Status == FetchStatus.Ok && latest is null))
                {
                    return new DTOSUpdateCheckResult(
                        DTOSUpdateCheckOutcome.Failed,
                        installed,
                        snapshot.CachedRelease,
                        DTOSUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTOSUpdate_CouldNotCheck");
                }

                if (latest is null)
                {
                    return new DTOSUpdateCheckResult(
                        DTOSUpdateCheckOutcome.Failed,
                        installed,
                        null,
                        DTOSUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTOSUpdate_CouldNotCheck");
                }

                return BuildAvailabilityResult(
                    installed,
                    latest,
                    snapshot,
                    now,
                    ignoreSessionGate);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                App.logger.Debug(exception, "DTOS update check failed.");
                return new DTOSUpdateCheckResult(
                    DTOSUpdateCheckOutcome.Failed,
                    null,
                    _settings.Snapshot().CachedRelease,
                    DTOSUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    "DTOSUpdate_CouldNotCheck");
            }
            finally
            {
                _gate.Release();
            }
        }

        public void RemindLater(DTOSCachedRelease release)
        {
            DateTimeOffset until = _utcNow().AddDays(DTOSUpdateConstants.SnoozeDays);
            _settings.SnoozeVersion(release.Version, until);
        }

        public void SkipVersion(DTOSCachedRelease release) =>
            _settings.SkipVersion(release.Version);

        private DTOSUpdateCheckResult FinishWithCache(
            DTOSUpdateCheckOutcome outcome,
            string installed,
            DTOSUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            bool forceRefresh,
            bool ignoreSessionGate,
            string? fallbackMessageKey)
        {
            if (outcome is DTOSUpdateCheckOutcome.SkippedRateLimited)
            {
                DTOSUpdateNotifyReason limitedReason = DTOSUpdateDecision.ShouldNotify(
                    installed,
                    snapshot.CachedRelease,
                    snapshot,
                    now,
                    updatesEnabled: true);
                return new DTOSUpdateCheckResult(
                    outcome,
                    installed,
                    snapshot.CachedRelease,
                    limitedReason,
                    ShouldNotify: false,
                    fallbackMessageKey);
            }

            if (snapshot.CachedRelease is null)
            {
                return new DTOSUpdateCheckResult(
                    outcome,
                    installed,
                    null,
                    DTOSUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    fallbackMessageKey);
            }

            // Throttled / cache hit: still report real availability (never map skip/snooze → up to date).
            DTOSUpdateCheckResult availability = BuildAvailabilityResult(
                installed,
                snapshot.CachedRelease,
                snapshot,
                now,
                ignoreSessionGate);

            return availability;
        }

        private DTOSUpdateCheckResult BuildAvailabilityResult(
            string installed,
            DTOSCachedRelease latest,
            DTOSUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            bool ignoreSessionGate)
        {
            DTOSUpdateAvailability availability =
                DTOSUpdateDecision.GetUpdateStatus(installed, latest);
            DTOSUpdateNotifyReason notifyReason = DTOSUpdateDecision.ShouldNotify(
                installed,
                latest,
                snapshot,
                now,
                updatesEnabled: true);

            DTOSUpdateCheckOutcome outcome = availability switch
            {
                DTOSUpdateAvailability.UpdateAvailable => DTOSUpdateCheckOutcome.UpdateAvailable,
                DTOSUpdateAvailability.UpToDate => DTOSUpdateCheckOutcome.UpToDate,
                _ => DTOSUpdateCheckOutcome.Failed,
            };

            bool shouldNotify = DTOSUpdateDecision.ShouldShowNotice(
                installed,
                latest,
                snapshot,
                now,
                updatesEnabled: true,
                notifiedThisSession: ignoreSessionGate || _notifiedThisSession);

            string? messageKey = outcome switch
            {
                DTOSUpdateCheckOutcome.UpdateAvailable => "DTOSUpdate_Available",
                DTOSUpdateCheckOutcome.UpToDate => "DTOSUpdate_UpToDate",
                _ => "DTOSUpdate_VersionUnknown",
            };

            return new DTOSUpdateCheckResult(
                outcome,
                installed,
                latest,
                notifyReason,
                shouldNotify,
                messageKey);
        }

        private enum FetchStatus
        {
            Ok,
            NotModified,
            NoReleases,
            Failed
        }

        private readonly record struct FetchResult(FetchStatus Status, DTOSCachedRelease? Release);

        private async Task<FetchResult> FetchLatestAsync(
            DTOSUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, DTOSUpdateConstants.ReleasesApiUrl);
            if (!string.IsNullOrWhiteSpace(snapshot.ETag))
            {
                request.Headers.TryAddWithoutValidation("If-None-Match", snapshot.ETag);
            }

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                _settings.MarkSuccessfulCheck(now, snapshot.ETag, snapshot.CachedRelease);
                _settings.ClearRateLimitRetryAfter();
                return new FetchResult(FetchStatus.NotModified, snapshot.CachedRelease);
            }

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                DateTimeOffset retryAfter = ResolveRetryAfter(response, now);
                _settings.SetRateLimitRetryAfter(retryAfter);
                App.logger.Debug($"DTOS update check rate-limited until {retryAfter:O}.");
                return new FetchResult(FetchStatus.Failed, null);
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _settings.MarkSuccessfulCheck(now, etag: null, release: null);
                _settings.ClearRateLimitRetryAfter();
                return new FetchResult(FetchStatus.NoReleases, null);
            }

            if ((int)response.StatusCode >= 500 || !response.IsSuccessStatusCode)
            {
                App.logger.Debug($"DTOS update check received HTTP {(int)response.StatusCode}.");
                return new FetchResult(FetchStatus.Failed, null);
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            DTOSCachedRelease? release = TryParseRelease(json);
            if (release is null)
            {
                App.logger.Debug("DTOS update check received malformed JSON or ignored draft/prerelease.");
                return new FetchResult(FetchStatus.Failed, null);
            }

            string? etag = response.Headers.ETag?.Tag;
            _settings.MarkSuccessfulCheck(now, etag, release);
            _settings.ClearRateLimitRetryAfter();
            return new FetchResult(FetchStatus.Ok, release);
        }

        internal static DTOSCachedRelease? TryParseRelease(string json)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                JsonElement root = document.RootElement;

                bool draft = root.TryGetProperty("draft", out JsonElement draftElement) &&
                    draftElement.ValueKind == JsonValueKind.True;
                bool prerelease = root.TryGetProperty("prerelease", out JsonElement preElement) &&
                    preElement.ValueKind == JsonValueKind.True;
                if (draft || prerelease)
                {
                    return null;
                }

                string? tagName = root.TryGetProperty("tag_name", out JsonElement tagElement)
                    ? tagElement.GetString()
                    : null;
                string? normalized = DTOSSemVer.NormalizeDisplay(tagName);
                if (normalized is null)
                {
                    return null;
                }

                string? name = root.TryGetProperty("name", out JsonElement nameElement)
                    ? nameElement.GetString()
                    : null;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    string? nameVersion = DTOSSemVer.NormalizeDisplay(name);
                    if (nameVersion is null ||
                        !string.Equals(nameVersion, normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        App.logger.Debug(
                            $"DTOS release name '{name.Trim()}' does not match tag-derived version '{normalized}'.");
                    }
                }

                // Navigation never uses API html_url (tag-pinned). Always store the list page.
                string safeUrl = DTOSReleaseUrl.ResolveSafeOpenUrl();

                DateTimeOffset? publishedAt = null;
                if (root.TryGetProperty("published_at", out JsonElement publishedElement) &&
                    publishedElement.ValueKind == JsonValueKind.String &&
                    DateTimeOffset.TryParse(
                        publishedElement.GetString(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out DateTimeOffset parsedPublished))
                {
                    publishedAt = parsedPublished.ToUniversalTime();
                }

                return new DTOSCachedRelease
                {
                    Version = normalized,
                    HtmlUrl = safeUrl,
                    PublishedAtUtc = publishedAt
                };
            }
            catch
            {
                return null;
            }
        }

        private static DateTimeOffset ResolveRetryAfter(HttpResponseMessage response, DateTimeOffset now)
        {
            if (response.Headers.RetryAfter?.Delta is TimeSpan delta)
            {
                return now.Add(delta);
            }

            if (response.Headers.RetryAfter?.Date is DateTimeOffset date)
            {
                return date.ToUniversalTime();
            }

            if (response.Headers.TryGetValues("x-ratelimit-reset", out var values))
            {
                foreach (string value in values)
                {
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long epoch) &&
                        epoch > 0)
                    {
                        return DateTimeOffset.FromUnixTimeSeconds(epoch);
                    }
                }
            }

            return now.AddHours(1);
        }

        private static HttpClient CreateDefaultHttpClient()
        {
            HttpClient client = new()
            {
                Timeout = TimeSpan.FromSeconds(DTOSUpdateConstants.RequestTimeoutSeconds)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(DTOSUpdateConstants.UserAgent);
            client.DefaultRequestHeaders.Accept.ParseAdd(DTOSUpdateConstants.AcceptHeader);
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "X-GitHub-Api-Version",
                DTOSUpdateConstants.ApiVersionHeader);
            return client;
        }
    }
}
