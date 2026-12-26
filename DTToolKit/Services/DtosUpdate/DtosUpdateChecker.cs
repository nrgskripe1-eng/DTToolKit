#nullable enable

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DTToolKit.Services.DtosUpdate
{
    public enum DtosUpdateCheckOutcome
    {
        SkippedNotDtos,
        SkippedDisabled,
        SkippedThrottled,
        SkippedRateLimited,
        UpToDate,
        UpdateAvailable,
        Failed,
        NoReleases
    }

    public sealed record DtosUpdateCheckResult(
        DtosUpdateCheckOutcome Outcome,
        string? InstalledVersion,
        DtosCachedRelease? Latest,
        DtosUpdateNotifyReason NotifyReason,
        bool ShouldNotify,
        string? UserMessageKey);

    public sealed class DtosUpdateChecker
    {
        /// <summary>
        /// Override for tests or host wiring. Defaults to a no-op until the app assigns
        /// <see cref="DtosInstalledVersion.GetInstalledDTOSVersion"/>.
        /// </summary>
        public static Func<string?> InstalledVersionProvider { get; set; } = static () => null;

        private static readonly Lazy<DtosUpdateChecker> DefaultInstance = new(() =>
            new DtosUpdateChecker(
                new DtosUpdateSettingsStore(),
                CreateDefaultHttpClient(),
                () => DateTimeOffset.UtcNow,
                () => null)); // No release feed for this distribution. Skip before HTTP.

        private readonly DtosUpdateSettingsStore _settings;
        private readonly HttpClient _httpClient;
        private readonly Func<DateTimeOffset> _utcNow;
        private readonly Func<string?> _getInstalledVersion;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private bool _notifiedThisSession;

        public DtosUpdateChecker(
            DtosUpdateSettingsStore settings,
            HttpClient httpClient,
            Func<DateTimeOffset>? utcNow = null,
            Func<string?>? getInstalledVersion = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
            _getInstalledVersion = getInstalledVersion ?? (() => InstalledVersionProvider());
        }

        public static DtosUpdateChecker Default => DefaultInstance.Value;

        public DtosUpdateSettingsStore Settings => _settings;

        public bool HasNotifiedThisSession => _notifiedThisSession;

        public void MarkNotifiedThisSession() => _notifiedThisSession = true;

        public async Task<DtosUpdateCheckResult> CheckAsync(
            bool forceRefresh = false,
            bool ignoreSessionGate = false,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                DateTimeOffset now = _utcNow();
                DtosUpdateSettingsDocument snapshot = _settings.Snapshot();

                string? installed = _getInstalledVersion();
                if (string.IsNullOrWhiteSpace(installed))
                {
                    return new DtosUpdateCheckResult(
                        DtosUpdateCheckOutcome.SkippedNotDtos,
                        null,
                        snapshot.CachedRelease,
                        DtosUpdateNotifyReason.InstalledUnknown,
                        ShouldNotify: false,
                        UserMessageKey: null);
                }

                if (!forceRefresh && !snapshot.Enabled)
                {
                    return new DtosUpdateCheckResult(
                        DtosUpdateCheckOutcome.SkippedDisabled,
                        installed,
                        snapshot.CachedRelease,
                        DtosUpdateNotifyReason.Disabled,
                        ShouldNotify: false,
                        UserMessageKey: null);
                }

                if (DtosUpdateDecision.IsRateLimited(snapshot.RateLimitRetryAfterUtc, now))
                {
                    return FinishWithCache(
                        DtosUpdateCheckOutcome.SkippedRateLimited,
                        installed,
                        snapshot,
                        now,
                        forceRefresh,
                        ignoreSessionGate,
                        "DtosUpdate_CouldNotCheck");
                }

                if (!forceRefresh &&
                    DtosUpdateDecision.IsWithinCheckInterval(snapshot.LastSuccessfulCheckUtc, now))
                {
                    return FinishWithCache(
                        DtosUpdateCheckOutcome.SkippedThrottled,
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
                DtosCachedRelease? latest = fetch.Release ?? snapshot.CachedRelease;

                if (fetch.Status == FetchStatus.NoReleases)
                {
                    return new DtosUpdateCheckResult(
                        DtosUpdateCheckOutcome.NoReleases,
                        installed,
                        null,
                        DtosUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DtosUpdate_VersionUnknown");
                }

                // 304 with no cached release, or a failed fetch with nothing usable.
                if (fetch.Status == FetchStatus.Failed ||
                    (fetch.Status == FetchStatus.NotModified && latest is null) ||
                    (fetch.Status == FetchStatus.Ok && latest is null))
                {
                    return new DtosUpdateCheckResult(
                        DtosUpdateCheckOutcome.Failed,
                        installed,
                        snapshot.CachedRelease,
                        DtosUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DtosUpdate_CouldNotCheck");
                }

                if (latest is null)
                {
                    return new DtosUpdateCheckResult(
                        DtosUpdateCheckOutcome.Failed,
                        installed,
                        null,
                        DtosUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DtosUpdate_CouldNotCheck");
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
                return new DtosUpdateCheckResult(
                    DtosUpdateCheckOutcome.Failed,
                    null,
                    _settings.Snapshot().CachedRelease,
                    DtosUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    "DtosUpdate_CouldNotCheck");
            }
            finally
            {
                _gate.Release();
            }
        }

        public void RemindLater(DtosCachedRelease release)
        {
            DateTimeOffset until = _utcNow().AddDays(DtosUpdateConstants.SnoozeDays);
            _settings.SnoozeVersion(release.Version, until);
        }

        public void SkipVersion(DtosCachedRelease release) =>
            _settings.SkipVersion(release.Version);

        private DtosUpdateCheckResult FinishWithCache(
            DtosUpdateCheckOutcome outcome,
            string installed,
            DtosUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            bool forceRefresh,
            bool ignoreSessionGate,
            string? fallbackMessageKey)
        {
            if (outcome is DtosUpdateCheckOutcome.SkippedRateLimited)
            {
                DtosUpdateNotifyReason limitedReason = DtosUpdateDecision.ShouldNotify(
                    installed,
                    snapshot.CachedRelease,
                    snapshot,
                    now,
                    updatesEnabled: true);
                return new DtosUpdateCheckResult(
                    outcome,
                    installed,
                    snapshot.CachedRelease,
                    limitedReason,
                    ShouldNotify: false,
                    fallbackMessageKey);
            }

            if (snapshot.CachedRelease is null)
            {
                return new DtosUpdateCheckResult(
                    outcome,
                    installed,
                    null,
                    DtosUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    fallbackMessageKey);
            }

            // Throttled / cache hit: still report real availability (never map skip/snooze → up to date).
            DtosUpdateCheckResult availability = BuildAvailabilityResult(
                installed,
                snapshot.CachedRelease,
                snapshot,
                now,
                ignoreSessionGate);

            return availability;
        }

        private DtosUpdateCheckResult BuildAvailabilityResult(
            string installed,
            DtosCachedRelease latest,
            DtosUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            bool ignoreSessionGate)
        {
            DtosUpdateAvailability availability =
                DtosUpdateDecision.GetUpdateStatus(installed, latest);
            DtosUpdateNotifyReason notifyReason = DtosUpdateDecision.ShouldNotify(
                installed,
                latest,
                snapshot,
                now,
                updatesEnabled: true);

            DtosUpdateCheckOutcome outcome = availability switch
            {
                DtosUpdateAvailability.UpdateAvailable => DtosUpdateCheckOutcome.UpdateAvailable,
                DtosUpdateAvailability.UpToDate => DtosUpdateCheckOutcome.UpToDate,
                _ => DtosUpdateCheckOutcome.Failed,
            };

            bool shouldNotify = DtosUpdateDecision.ShouldShowNotice(
                installed,
                latest,
                snapshot,
                now,
                updatesEnabled: true,
                notifiedThisSession: ignoreSessionGate || _notifiedThisSession);

            string? messageKey = outcome switch
            {
                DtosUpdateCheckOutcome.UpdateAvailable => "DtosUpdate_Available",
                DtosUpdateCheckOutcome.UpToDate => "DtosUpdate_UpToDate",
                _ => "DtosUpdate_VersionUnknown",
            };

            return new DtosUpdateCheckResult(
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

        private readonly record struct FetchResult(FetchStatus Status, DtosCachedRelease? Release);

        private async Task<FetchResult> FetchLatestAsync(
            DtosUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, DtosUpdateConstants.ReleasesApiUrl);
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
            DtosCachedRelease? release = TryParseRelease(json);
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

        internal static DtosCachedRelease? TryParseRelease(string json)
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
                string? normalized = DtosSemVer.NormalizeDisplay(tagName);
                if (normalized is null)
                {
                    return null;
                }

                string? name = root.TryGetProperty("name", out JsonElement nameElement)
                    ? nameElement.GetString()
                    : null;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    string? nameVersion = DtosSemVer.NormalizeDisplay(name);
                    if (nameVersion is null ||
                        !string.Equals(nameVersion, normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        App.logger.Debug(
                            $"DTOS release name '{name.Trim()}' does not match tag-derived version '{normalized}'.");
                    }
                }

                // Navigation never uses API html_url (tag-pinned). Always store the list page.
                string safeUrl = DtosReleaseUrl.ResolveSafeOpenUrl();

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

                return new DtosCachedRelease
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
                Timeout = TimeSpan.FromSeconds(DtosUpdateConstants.RequestTimeoutSeconds)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(DtosUpdateConstants.UserAgent);
            client.DefaultRequestHeaders.Accept.ParseAdd(DtosUpdateConstants.AcceptHeader);
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "X-GitHub-Api-Version",
                DtosUpdateConstants.ApiVersionHeader);
            return client;
        }
    }
}
