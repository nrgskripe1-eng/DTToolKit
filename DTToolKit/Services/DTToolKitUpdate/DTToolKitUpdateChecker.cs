#nullable enable

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DTToolKit.Utils;

namespace DTToolKit.Services.DTToolKitUpdate
{
    public enum DTToolKitUpdateCheckOutcome
    {
        SkippedDisabled,
        SkippedThrottled,
        SkippedRateLimited,
        UpToDate,
        UpdateAvailable,
        Failed,
        NoReleases
    }

    public sealed record DTToolKitUpdateCheckResult(
        DTToolKitUpdateCheckOutcome Outcome,
        string? InstalledVersion,
        DTToolKitCachedRelease? Latest,
        DTToolKitUpdateNotifyReason NotifyReason,
        bool ShouldNotify,
        string? UserMessageKey);

    public sealed class DTToolKitUpdateChecker
    {
        public static Func<string?> InstalledVersionProvider { get; set; } =
            DTToolKitInstalledVersion.GetInstalledDTToolKitVersion;

        private static readonly Lazy<DTToolKitUpdateChecker> DefaultInstance = new(() =>
            new DTToolKitUpdateChecker(
                new DTToolKitUpdateSettingsStore(),
                CreateDefaultHttpClient(),
                () => DateTimeOffset.UtcNow,
                () => InstalledVersionProvider()));

        private readonly DTToolKitUpdateSettingsStore _settings;
        private readonly HttpClient _httpClient;
        private readonly Func<DateTimeOffset> _utcNow;
        private readonly Func<string?> _getInstalledVersion;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private bool _notifiedThisSession;

        public DTToolKitUpdateChecker(
            DTToolKitUpdateSettingsStore settings,
            HttpClient httpClient,
            Func<DateTimeOffset>? utcNow = null,
            Func<string?>? getInstalledVersion = null)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
            _getInstalledVersion = getInstalledVersion ?? (() => InstalledVersionProvider());
        }

        public static DTToolKitUpdateChecker Default => DefaultInstance.Value;

        public DTToolKitUpdateSettingsStore Settings => _settings;

        public bool HasNotifiedThisSession => _notifiedThisSession;

        public void MarkNotifiedThisSession() => _notifiedThisSession = true;

        public async Task<DTToolKitUpdateCheckResult> CheckAsync(
            bool forceRefresh = false,
            bool ignoreSessionGate = false,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                DateTimeOffset now = _utcNow();
                DTToolKitUpdateSettingsDocument snapshot = _settings.Snapshot();

                string? installed = _getInstalledVersion();
                if (string.IsNullOrWhiteSpace(installed))
                {
                    return new DTToolKitUpdateCheckResult(
                        DTToolKitUpdateCheckOutcome.Failed,
                        null,
                        snapshot.CachedRelease,
                        DTToolKitUpdateNotifyReason.InstalledUnknown,
                        ShouldNotify: false,
                        "DTToolKitUpdate_CouldNotCheck");
                }

                if (string.IsNullOrWhiteSpace(DTToolKitUpdateConstants.ReleasesApiUrl))
                {
                    return new DTToolKitUpdateCheckResult(
                        DTToolKitUpdateCheckOutcome.NoReleases,
                        installed,
                        null,
                        DTToolKitUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTToolKitUpdate_CouldNotCheck");
                }

                if (!forceRefresh && !snapshot.Enabled)
                {
                    return new DTToolKitUpdateCheckResult(
                        DTToolKitUpdateCheckOutcome.SkippedDisabled,
                        installed,
                        snapshot.CachedRelease,
                        DTToolKitUpdateNotifyReason.Disabled,
                        ShouldNotify: false,
                        UserMessageKey: null);
                }

                if (DTToolKitUpdateDecision.IsRateLimited(snapshot.RateLimitRetryAfterUtc, now))
                {
                    return FinishWithCache(
                        DTToolKitUpdateCheckOutcome.SkippedRateLimited,
                        installed,
                        snapshot,
                        now,
                        ignoreSessionGate,
                        "DTToolKitUpdate_CouldNotCheck");
                }

                if (!forceRefresh &&
                    DTToolKitUpdateDecision.IsWithinCheckInterval(snapshot.LastSuccessfulCheckUtc, now))
                {
                    return FinishWithCache(
                        DTToolKitUpdateCheckOutcome.SkippedThrottled,
                        installed,
                        snapshot,
                        now,
                        ignoreSessionGate,
                        null);
                }

                FetchResult fetch = await FetchLatestAsync(snapshot, now, cancellationToken)
                    .ConfigureAwait(false);

                snapshot = _settings.Snapshot();
                DTToolKitCachedRelease? latest = fetch.Release ?? snapshot.CachedRelease;

                if (fetch.Status == FetchStatus.NoReleases)
                {
                    return new DTToolKitUpdateCheckResult(
                        DTToolKitUpdateCheckOutcome.NoReleases,
                        installed,
                        null,
                        DTToolKitUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTToolKitUpdate_CouldNotCheck");
                }

                if (fetch.Status == FetchStatus.Failed ||
                    (fetch.Status == FetchStatus.NotModified && latest is null) ||
                    (fetch.Status == FetchStatus.Ok && latest is null))
                {
                    return new DTToolKitUpdateCheckResult(
                        DTToolKitUpdateCheckOutcome.Failed,
                        installed,
                        snapshot.CachedRelease,
                        DTToolKitUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTToolKitUpdate_CouldNotCheck");
                }

                if (latest is null)
                {
                    return new DTToolKitUpdateCheckResult(
                        DTToolKitUpdateCheckOutcome.Failed,
                        installed,
                        null,
                        DTToolKitUpdateNotifyReason.LatestUnknown,
                        ShouldNotify: false,
                        "DTToolKitUpdate_CouldNotCheck");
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
                App.logger.Debug(exception, "DTToolKit update check failed.");
                return new DTToolKitUpdateCheckResult(
                    DTToolKitUpdateCheckOutcome.Failed,
                    null,
                    _settings.Snapshot().CachedRelease,
                    DTToolKitUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    "DTToolKitUpdate_CouldNotCheck");
            }
            finally
            {
                _gate.Release();
            }
        }

        public void RemindLater(DTToolKitCachedRelease release)
        {
            DateTimeOffset until = _utcNow().AddDays(DTToolKitUpdateConstants.SnoozeDays);
            _settings.SnoozeVersion(release.Version, until);
        }

        public void SkipVersion(DTToolKitCachedRelease release) =>
            _settings.SkipVersion(release.Version);

        private DTToolKitUpdateCheckResult FinishWithCache(
            DTToolKitUpdateCheckOutcome outcome,
            string installed,
            DTToolKitUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            bool ignoreSessionGate,
            string? fallbackMessageKey)
        {
            if (outcome is DTToolKitUpdateCheckOutcome.SkippedRateLimited)
            {
                DTToolKitUpdateNotifyReason limitedReason = DTToolKitUpdateDecision.ShouldNotify(
                    installed,
                    snapshot.CachedRelease,
                    snapshot,
                    now,
                    updatesEnabled: true);
                return new DTToolKitUpdateCheckResult(
                    outcome,
                    installed,
                    snapshot.CachedRelease,
                    limitedReason,
                    ShouldNotify: false,
                    fallbackMessageKey);
            }

            if (snapshot.CachedRelease is null)
            {
                return new DTToolKitUpdateCheckResult(
                    outcome,
                    installed,
                    null,
                    DTToolKitUpdateNotifyReason.LatestUnknown,
                    ShouldNotify: false,
                    fallbackMessageKey);
            }

            return BuildAvailabilityResult(
                installed,
                snapshot.CachedRelease,
                snapshot,
                now,
                ignoreSessionGate);
        }

        private DTToolKitUpdateCheckResult BuildAvailabilityResult(
            string installed,
            DTToolKitCachedRelease latest,
            DTToolKitUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            bool ignoreSessionGate)
        {
            DTToolKitUpdateAvailability availability =
                DTToolKitUpdateDecision.GetUpdateStatus(installed, latest);
            DTToolKitUpdateNotifyReason notifyReason = DTToolKitUpdateDecision.ShouldNotify(
                installed,
                latest,
                snapshot,
                now,
                updatesEnabled: true);

            DTToolKitUpdateCheckOutcome outcome = availability switch
            {
                DTToolKitUpdateAvailability.UpdateAvailable => DTToolKitUpdateCheckOutcome.UpdateAvailable,
                DTToolKitUpdateAvailability.UpToDate => DTToolKitUpdateCheckOutcome.UpToDate,
                _ => DTToolKitUpdateCheckOutcome.Failed,
            };

            bool shouldNotify = DTToolKitUpdateDecision.ShouldShowNotice(
                installed,
                latest,
                snapshot,
                now,
                updatesEnabled: true,
                // A manual Settings check refreshes the status but must never
                // re-open the update notice, so treat it as already notified.
                notifiedThisSession: ignoreSessionGate || _notifiedThisSession);

            string? messageKey = outcome switch
            {
                DTToolKitUpdateCheckOutcome.UpdateAvailable => "DTToolKitUpdate_Available",
                DTToolKitUpdateCheckOutcome.UpToDate => "DTToolKitUpdate_UpToDate",
                _ => "DTToolKitUpdate_CouldNotCheck",
            };

            return new DTToolKitUpdateCheckResult(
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

        private readonly record struct FetchResult(FetchStatus Status, DTToolKitCachedRelease? Release);

        private async Task<FetchResult> FetchLatestAsync(
            DTToolKitUpdateSettingsDocument snapshot,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, DTToolKitUpdateConstants.ReleasesApiUrl);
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
                App.logger.Debug($"DTToolKit update check rate-limited until {retryAfter:O}.");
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
                App.logger.Debug($"DTToolKit update check received HTTP {(int)response.StatusCode}.");
                return new FetchResult(FetchStatus.Failed, null);
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            DTToolKitCachedRelease? release = TryParseRelease(json);
            if (release is null)
            {
                App.logger.Debug("DTToolKit update check received malformed JSON or ignored draft/prerelease.");
                return new FetchResult(FetchStatus.Failed, null);
            }

            string? etag = response.Headers.ETag?.Tag;
            _settings.MarkSuccessfulCheck(now, etag, release);
            _settings.ClearRateLimitRetryAfter();
            return new FetchResult(FetchStatus.Ok, release);
        }

        internal static DTToolKitCachedRelease? TryParseRelease(string json)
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

                // Same version source as DTToolKitUpdateHelper / Needs Attention:
                // installer asset name first, then tag_name.
                string? normalized = DTToolKitUpdateHelper.TryResolveReleaseVersionDisplay(root);
                if (normalized is null)
                {
                    return null;
                }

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

                return new DTToolKitCachedRelease
                {
                    Version = normalized,
                    HtmlUrl = DTToolKitReleaseUrl.ResolveSafeOpenUrl(),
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
                Timeout = TimeSpan.FromSeconds(DTToolKitUpdateConstants.RequestTimeoutSeconds)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(DTToolKitUpdateConstants.UserAgent);
            client.DefaultRequestHeaders.Accept.ParseAdd(DTToolKitUpdateConstants.AcceptHeader);
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "X-GitHub-Api-Version",
                DTToolKitUpdateConstants.ApiVersionHeader);
            return client;
        }
    }
}
