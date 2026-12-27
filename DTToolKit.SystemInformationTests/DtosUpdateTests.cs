#nullable enable

using DTToolKit.Services.DTOSUpdate;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

internal static class DTOSUpdateTests
{
    public static void RunAll()
    {
        RunStep(nameof(TestVersionComparison), TestVersionComparison);
        RunStep(nameof(TestGetUpdateStatus), TestGetUpdateStatus);
        RunStep(nameof(TestNotifyDecision), TestNotifyDecision);
        RunStep(nameof(TestDismissDoesNotChangeAvailability), TestDismissDoesNotChangeAvailability);
        RunStep(nameof(TestSettingsStatusTextMapping), TestSettingsStatusTextMapping);
        RunStep(nameof(TestDismissDoesNotClearCacheOrEnabled), TestDismissDoesNotClearCacheOrEnabled);
        RunStep(nameof(TestNoticeContent), TestNoticeContent);
        RunStep(nameof(TestReleaseUrlValidation), TestReleaseUrlValidation);
        RunStep(nameof(TestSettingsPersistenceDefaults), TestSettingsPersistenceDefaults);
        RunStep(nameof(TestLegacyCachedNotesIgnored), TestLegacyCachedNotesIgnored);
        RunStep(nameof(TestParseUsesTagNotName), TestParseUsesTagNotName);
        if (string.IsNullOrWhiteSpace(DTOSUpdateConstants.ReleasesApiUrl))
        {
            RunStep(nameof(TestDisabledFeedDoesNotFetch), () => TestDisabledFeedDoesNotFetch().GetAwaiter().GetResult());
        }
        else
        {
            RunStep(nameof(TestFetchHandling), () => TestFetchHandling().GetAwaiter().GetResult());
            RunStep(nameof(TestThrottleAndManualBypass), () => TestThrottleAndManualBypass().GetAwaiter().GetResult());
            RunStep(nameof(TestManualCheckAfterSkipAndToggleOff), () => TestManualCheckAfterSkipAndToggleOff().GetAwaiter().GetResult());
        }
        RunStep(nameof(TestRequiredHeaders), () => TestRequiredHeaders().GetAwaiter().GetResult());
        Console.WriteLine("DTOSUpdateTests: all passed.");
    }

    private static void RunStep(string name, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"{name}: {exception.Message}", exception);
        }
    }

    private static void TestVersionComparison()
    {
        AssertEqual(0, DTOSSemVer.CompareVersions("v1.4.0", "1.4.0"));
        AssertTrue(DTOSSemVer.CompareVersions("1.10.0", "1.9.0") > 0);
        AssertTrue(DTOSSemVer.CompareVersions("v1.10", "v1.9") > 0);
        AssertEqual(0, DTOSSemVer.CompareVersions("1.4", "1.4.0"));
        AssertEqual(0, DTOSSemVer.CompareVersions("1.7.0.0", "v1.7.0"));
        AssertTrue(DTOSSemVer.CompareVersions("1.4.0-beta.1", "1.4.0") < 0);
        AssertTrue(DTOSSemVer.CompareVersions("1.5.0", "1.4.9") > 0);
        AssertNull(DTOSSemVer.CompareVersions("not-a-version", "1.0.0"));
        AssertNull(DTOSSemVer.CompareVersions("1.0.0", "??"));
        AssertFalse(DTOSSemVer.IsNewer("1.4.0", "1.4.0"));
        AssertTrue(DTOSSemVer.IsNewer("1.5.0", "1.4.0"));
    }

    private static void TestGetUpdateStatus()
    {
        AssertEqual(
            DTOSUpdateAvailability.UpdateAvailable,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", Release("1.6.0")));
        AssertEqual(
            DTOSUpdateAvailability.UpToDate,
            DTOSUpdateDecision.GetUpdateStatus("1.6.0", Release("1.6.0")));
        AssertEqual(
            DTOSUpdateAvailability.UpToDate,
            DTOSUpdateDecision.GetUpdateStatus("1.7.0", Release("1.6.0")));
        AssertEqual(
            DTOSUpdateAvailability.Unknown,
            DTOSUpdateDecision.GetUpdateStatus(null, Release("1.6.0")));
        AssertEqual(
            DTOSUpdateAvailability.Unknown,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", null));
        AssertEqual(
            DTOSUpdateAvailability.Unknown,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", Release("not-a-version")));
    }

    private static void TestNotifyDecision()
    {
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        DTOSCachedRelease latest = Release("1.7.0");
        DTOSUpdateSettingsDocument settings = new();

        AssertEqual(
            DTOSUpdateNotifyReason.Notify,
            DTOSUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));
        AssertEqual(
            DTOSUpdateNotifyReason.NotNewer,
            DTOSUpdateDecision.ShouldNotify("1.7.0", latest, settings, now, true));
        AssertEqual(
            DTOSUpdateNotifyReason.NotNewer,
            DTOSUpdateDecision.ShouldNotify("1.8.0", latest, settings, now, true));
        AssertEqual(
            DTOSUpdateNotifyReason.InstalledUnknown,
            DTOSUpdateDecision.ShouldNotify(null, latest, settings, now, true));
        // Draft/prerelease are filtered before decision; null latest => LatestUnknown.
        AssertEqual(
            DTOSUpdateNotifyReason.LatestUnknown,
            DTOSUpdateDecision.ShouldNotify("1.6.0", null, settings, now, true));

        settings.SkippedVersion = "1.7.0";
        AssertEqual(
            DTOSUpdateNotifyReason.SkippedVersion,
            DTOSUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));

        settings.SkippedVersion = "1.7.0";
        DTOSCachedRelease newer = Release("1.8.0");
        AssertEqual(
            DTOSUpdateNotifyReason.Notify,
            DTOSUpdateDecision.ShouldNotify("1.6.0", newer, settings, now, true));

        settings = new DTOSUpdateSettingsDocument
        {
            SnoozedVersion = "1.7.0",
            SnoozeUntilUtc = now.AddDays(1)
        };
        AssertEqual(
            DTOSUpdateNotifyReason.Snoozed,
            DTOSUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));

        settings.SnoozeUntilUtc = now.AddMinutes(-1);
        AssertEqual(
            DTOSUpdateNotifyReason.Notify,
            DTOSUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));

        AssertEqual(
            DTOSUpdateNotifyReason.Disabled,
            DTOSUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, false));

        AssertTrue(DTOSUpdateDecision.IsWithinCheckInterval(now.AddHours(-1), now));
        AssertFalse(DTOSUpdateDecision.IsWithinCheckInterval(now.AddHours(-25), now));
    }

    private static void TestDismissDoesNotChangeAvailability()
    {
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        DTOSCachedRelease latest = Release("1.6.0");
        DTOSUpdateSettingsDocument settings = new();

        AssertEqual(
            DTOSUpdateAvailability.UpdateAvailable,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", latest));

        // Session dismissed (X)
        AssertFalse(DTOSUpdateDecision.ShouldShowNotice("1.5.0", latest, settings, now, true, notifiedThisSession: true));
        AssertEqual(
            DTOSUpdateAvailability.UpdateAvailable,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", latest));

        // Remind me later
        settings = new DTOSUpdateSettingsDocument
        {
            SnoozedVersion = "1.6.0",
            SnoozeUntilUtc = now.AddDays(3)
        };
        AssertFalse(DTOSUpdateDecision.ShouldShowNotice("1.5.0", latest, settings, now, true, false));
        AssertEqual(
            DTOSUpdateAvailability.UpdateAvailable,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", latest));

        // Skip this version
        settings = new DTOSUpdateSettingsDocument { SkippedVersion = "1.6.0" };
        AssertFalse(DTOSUpdateDecision.ShouldShowNotice("1.5.0", latest, settings, now, true, false));
        AssertEqual(
            DTOSUpdateAvailability.UpdateAvailable,
            DTOSUpdateDecision.GetUpdateStatus("1.5.0", latest));

        string row = DTOSUpdateDecision.FormatSettingsStatusText(
            DTOSUpdateAvailability.UpdateAvailable,
            "1.5.0",
            latest,
            isSkipped: true,
            key => key switch
            {
                "DTOSUpdate_AvailableStatus" => "DTOS {0} is available. You're on {1}.",
                "DTOSUpdate_SkippedMarker" => "(skipped)",
                "DTOSUpdate_UpToDate" => "You're up to date",
                _ => key
            });
        AssertTrue(row.Contains("1.6.0", StringComparison.Ordinal));
        AssertTrue(row.Contains("1.5.0", StringComparison.Ordinal));
        AssertTrue(row.Contains("(skipped)", StringComparison.Ordinal));
        AssertFalse(row.Contains("You're up to date", StringComparison.Ordinal));
    }

    private static void TestSettingsStatusTextMapping()
    {
        string Get(string key) => key switch
        {
            "DTOSUpdate_AvailableStatus" => "DTOS {0} is available. You're on {1}.",
            "DTOSUpdate_SkippedMarker" => "(skipped)",
            "DTOSUpdate_UpToDate" => "You're up to date",
            "DTOSUpdate_CouldNotCheck" => "Couldn't check right now",
            "DTOSUpdate_VersionUnknown" => "Couldn't determine your DTOS version",
            _ => key
        };

        AssertEqual(
            "You're up to date",
            DTOSUpdateDecision.FormatSettingsStatusText(
                DTOSUpdateAvailability.UpToDate, "1.6.0", Release("1.6.0"), false, Get));
        AssertEqual(
            "Couldn't check right now",
            DTOSUpdateDecision.FormatSettingsStatusText(
                DTOSUpdateAvailability.CheckFailed, "1.5.0", null, false, Get));
        AssertEqual(
            "Couldn't determine your DTOS version",
            DTOSUpdateDecision.FormatSettingsStatusText(
                DTOSUpdateAvailability.Unknown, null, null, false, Get));

        string available = DTOSUpdateDecision.FormatSettingsStatusText(
            DTOSUpdateAvailability.UpdateAvailable, "1.5.0", Release("1.6.0"), false, Get);
        AssertTrue(available.StartsWith("DTOS 1.6.0 is available", StringComparison.Ordinal));
        AssertFalse(available.Contains("You're up to date", StringComparison.Ordinal));
    }

    private static void TestDismissDoesNotClearCacheOrEnabled()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        DTOSUpdateSettingsStore store = new(path);
        DTOSCachedRelease release = Release("1.6.0");
        store.MarkSuccessfulCheck(DateTimeOffset.UtcNow, "\"etag\"", release);
        store.IsEnabled = true;

        store.SnoozeVersion("1.6.0", DateTimeOffset.UtcNow.AddDays(3));
        DTOSUpdateSettingsDocument afterSnooze = store.Snapshot();
        AssertTrue(afterSnooze.Enabled);
        AssertEqual("1.6.0", afterSnooze.CachedRelease?.Version);
        AssertEqual("\"etag\"", afterSnooze.ETag);

        store.SkipVersion("1.6.0");
        DTOSUpdateSettingsDocument afterSkip = store.Snapshot();
        AssertTrue(afterSkip.Enabled);
        AssertEqual("1.6.0", afterSkip.CachedRelease?.Version);
        AssertEqual("\"etag\"", afterSkip.ETag);
        File.Delete(path);
    }

    private static void TestNoticeContent()
    {
        Dictionary<string, string> strings = new(StringComparer.Ordinal)
        {
            ["DTOSUpdate_Title"] = "DTOS update available",
            ["DTOSUpdate_Body"] = "DTOS {0} is out. You're on {1}.",
            ["DTOSUpdate_Published"] = "Published {0}",
            ["DTOSUpdate_ViewRelease"] = "View release",
            ["DTOSUpdate_RemindLater"] = "Remind me later",
            ["DTOSUpdate_SkipVersion"] = "Skip this version"
        };

        DTOSUpdateNoticeModel notice = DTOSUpdateNotice.Create(
            "1.6",
            "1.5",
            DateTimeOffset.Parse("2026-09-01T00:54:56Z"),
            key => strings[key],
            CultureInfo.GetCultureInfo("en-US"));

        AssertEqual("DTOS update available", notice.Title);
        AssertEqual("DTOS 1.6 is out. You're on 1.5.", notice.BodyLine);
        AssertTrue(notice.HasPublishedLine);
        AssertTrue(notice.PublishedLine!.StartsWith("Published ", StringComparison.Ordinal));
        AssertFalse(notice.PublishedLine.Contains("Tuesday", StringComparison.Ordinal));
        AssertEqual("View release", notice.ViewReleaseLabel);
        AssertEqual("Remind me later", notice.RemindLaterLabel);
        AssertEqual("Skip this version", notice.SkipVersionLabel);

        DTOSUpdateNoticeModel noDate = DTOSUpdateNotice.Create(
            "1.6",
            "1.5",
            publishedAtUtc: null,
            key => strings[key],
            CultureInfo.GetCultureInfo("en-US"));
        AssertFalse(noDate.HasPublishedLine);

        // Long markdown body must not appear in the notice model at all.
        DTOSCachedRelease? parsed = DTOSUpdateChecker.TryParseRelease(
            SampleReleaseJson("1.6", name: "DTOS v0.6", body: "# Notes\n\n" + new string('x', 500)));
        AssertTrue(parsed is not null);
        DTOSUpdateNoticeModel fromParsed = DTOSUpdateNotice.Create(
            parsed!.Version,
            "1.5",
            parsed.PublishedAtUtc,
            key => strings[key],
            CultureInfo.GetCultureInfo("en-US"));
        AssertEqual("1.6", parsed.Version);
        AssertFalse(fromParsed.BodyLine.Contains("Notes", StringComparison.Ordinal));
        AssertFalse(fromParsed.BodyLine.Contains("xxxx", StringComparison.Ordinal));
        AssertFalse(fromParsed.Title.Contains("v0.6", StringComparison.Ordinal));
    }

    private static void TestParseUsesTagNotName()
    {
        DTOSCachedRelease? release = DTOSUpdateChecker.TryParseRelease(
            SampleReleaseJson("1.6", name: "DTOS v0.6"));
        AssertTrue(release is not null);
        AssertEqual("1.6", release!.Version);
        AssertEqual(DTOSUpdateConstants.ReleasesPageUrl, release.HtmlUrl);
        AssertFalse(release.HtmlUrl.Contains("/tag/", StringComparison.OrdinalIgnoreCase));
    }

    private static void TestLegacyCachedNotesIgnored()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(
            path,
            """
            {
              "Enabled": true,
              "CachedRelease": {
                "Version": "1.6",
                "HtmlUrl": "https://github.com/DTToolKit-Tweaks/DTOS/releases/tag/1.6",
                "PublishedAtUtc": "2026-09-02T00:54:56Z",
                "NotesExcerpt": "should not appear",
                "Title": "DTOS v0.6"
              }
            }
            """);

        DTOSUpdateSettingsStore store = new(path);
        DTOSCachedRelease? cached = store.Snapshot().CachedRelease;
        AssertTrue(cached is not null);
        AssertEqual("1.6", cached!.Version);

        store.MarkSuccessfulCheck(DateTimeOffset.UtcNow, "etag", cached);
        string rewritten = File.ReadAllText(path);
        AssertFalse(rewritten.Contains("NotesExcerpt", StringComparison.Ordinal));
        AssertFalse(rewritten.Contains("should not appear", StringComparison.Ordinal));
        AssertFalse(rewritten.Contains("DTOS v0.6", StringComparison.Ordinal));
        File.Delete(path);
    }

    private static void TestReleaseUrlValidation()
    {
        string fixedUrl = DTOSUpdateConstants.ReleasesPageUrl;
        AssertFalse(fixedUrl.Contains("/tag/", StringComparison.OrdinalIgnoreCase));
        AssertFalse(fixedUrl.Contains("/latest", StringComparison.OrdinalIgnoreCase));

        // Always returns the fixed list page — never a tag-pinned API url.
        AssertEqual(fixedUrl, DTOSReleaseUrl.ResolveSafeOpenUrl(
            "https://github.com/DTToolKit-Tweaks/DTOS/releases/tag/1.7.0"));
        AssertEqual(fixedUrl, DTOSReleaseUrl.ResolveSafeOpenUrl(
            "http://github.com/DTToolKit-Tweaks/DTOS/releases/tag/1"));
        AssertEqual(fixedUrl, DTOSReleaseUrl.ResolveSafeOpenUrl(
            "https://evil.com/DTToolKit-Tweaks/DTOS/releases/tag/1"));
        AssertEqual(fixedUrl, DTOSReleaseUrl.ResolveSafeOpenUrl(
            "https://github.com/other/repo/releases/tag/1"));
        AssertEqual(fixedUrl, DTOSReleaseUrl.ResolveSafeOpenUrl("not a url"));
        AssertEqual(fixedUrl, DTOSReleaseUrl.ResolveSafeOpenUrl(null));

        AssertTrue(DTOSReleaseUrl.TryValidateReleaseUrl(fixedUrl, out string? valid));
        AssertEqual(fixedUrl, valid);
    }

    private static void TestSettingsPersistenceDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ not json");
        DTOSUpdateSettingsStore store = new(path);
        AssertTrue(store.IsEnabled);
        AssertNull(store.Snapshot().CachedRelease);
        File.Delete(path);
    }

    private static async Task TestDisabledFeedDoesNotFetch()
    {
        await using TempSettings settings = new();
        int calls = 0;
        RecordingHandler handler = new(_ => { calls++; return JsonResponse(200, SampleReleaseJson("1.7.0"), null); });
        DTOSUpdateChecker checker = CreateChecker(settings.Store, handler, DateTimeOffset.UtcNow, () => "1.6.0");
        DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
        AssertEqual(DTOSUpdateCheckOutcome.Failed, result.Outcome);
        AssertEqual(0, calls);
    }

    private static async Task TestFetchHandling()
    {
        await using TempSettings settings = new();
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");

        // 200 OK
        {
            RecordingHandler handler = new(_ => JsonResponse(200, SampleReleaseJson("1.7.0"), "etag-1"));
            DTOSUpdateChecker checker = CreateChecker(settings.Store, handler, now, () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, result.Outcome);
            AssertTrue(result.ShouldNotify);
            AssertEqual("1.7.0", result.Latest?.Version);
            AssertTrue(settings.Store.Snapshot().ETag?.Contains("etag-1", StringComparison.Ordinal) == true);
        }

        // 304 reuses cache + sends If-None-Match
        {
            RecordingHandler handler = new(request =>
            {
                AssertTrue(request.Headers.TryGetValues("If-None-Match", out var values));
                AssertTrue(values is not null && values.First().Contains("etag-1", StringComparison.Ordinal));
                return new HttpResponseMessage(HttpStatusCode.NotModified);
            });
            DTOSUpdateChecker checker = CreateChecker(settings.Store, handler, now.AddHours(25), () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, result.Outcome);
            AssertEqual("1.7.0", result.Latest?.Version);
        }

        // 404
        {
            await using TempSettings empty = new();
            RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
            DTOSUpdateChecker checker = CreateChecker(empty.Store, handler, now, () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.NoReleases, result.Outcome);
            AssertFalse(result.ShouldNotify);
        }

        // 429 sets back-off
        {
            await using TempSettings limited = new();
            RecordingHandler handler = new(_ =>
            {
                HttpResponseMessage response = new(HttpStatusCode.TooManyRequests);
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromHours(2));
                return response;
            });
            DTOSUpdateChecker checker = CreateChecker(limited.Store, handler, now, () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.Failed, result.Outcome);
            AssertTrue(limited.Store.Snapshot().RateLimitRetryAfterUtc > now);

            DTOSUpdateCheckResult blocked = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.SkippedRateLimited, blocked.Outcome);
        }

        // malformed JSON
        {
            await using TempSettings bad = new();
            RecordingHandler handler = new(_ => JsonResponse(200, "{bad", null));
            DTOSUpdateChecker checker = CreateChecker(bad.Store, handler, now, () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.Failed, result.Outcome);
            AssertFalse(result.ShouldNotify);
        }

        // draft ignored
        {
            await using TempSettings draft = new();
            RecordingHandler handler = new(_ => JsonResponse(200, SampleReleaseJson("1.9.0", draft: true), null));
            DTOSUpdateChecker checker = CreateChecker(draft.Store, handler, now, () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DTOSUpdateCheckOutcome.Failed, result.Outcome);
            AssertFalse(result.ShouldNotify);
        }

        // disabled automatic check makes no network call
        {
            await using TempSettings disabled = new();
            disabled.Store.IsEnabled = false;
            int calls = 0;
            RecordingHandler handler = new(_ =>
            {
                calls++;
                return JsonResponse(200, SampleReleaseJson("1.7.0"), null);
            });
            DTOSUpdateChecker checker = CreateChecker(disabled.Store, handler, now, () => "1.6.0");
            DTOSUpdateCheckResult result = await checker.CheckAsync(forceRefresh: false);
            AssertEqual(DTOSUpdateCheckOutcome.SkippedDisabled, result.Outcome);
            AssertEqual(0, calls);
        }
    }

    private static async Task TestThrottleAndManualBypass()
    {
        await using TempSettings settings = new();
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        int calls = 0;
        RecordingHandler handler = new(_ =>
        {
            calls++;
            return JsonResponse(200, SampleReleaseJson("1.7.0"), "etag-x");
        });

        DTOSUpdateChecker checker = CreateChecker(settings.Store, handler, now, () => "1.6.0");
        await checker.CheckAsync(forceRefresh: true);
        AssertEqual(1, calls);

        DTOSUpdateCheckResult throttled = await checker.CheckAsync(forceRefresh: false);
        AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, throttled.Outcome);
        AssertEqual(1, calls);

        DTOSUpdateCheckResult manual = await checker.CheckAsync(forceRefresh: true);
        AssertEqual(2, calls);
        AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, manual.Outcome);
    }

    private static async Task TestManualCheckAfterSkipAndToggleOff()
    {
        await using TempSettings settings = new();
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        RecordingHandler handler = new(_ => JsonResponse(200, SampleReleaseJson("1.6.0"), "etag-s"));
        DTOSUpdateChecker checker = CreateChecker(settings.Store, handler, now, () => "1.5.0");

        DTOSUpdateCheckResult first = await checker.CheckAsync(forceRefresh: true);
        AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, first.Outcome);
        AssertTrue(first.ShouldNotify);

        settings.Store.SkipVersion("1.6.0");
        settings.Store.IsEnabled = false;
        checker.MarkNotifiedThisSession();

        DTOSUpdateCheckResult manual = await checker.CheckAsync(forceRefresh: true, ignoreSessionGate: true);
        AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, manual.Outcome);
        AssertFalse(manual.ShouldNotify);
        AssertEqual(DTOSUpdateNotifyReason.SkippedVersion, manual.NotifyReason);

        // 304 with cache
        RecordingHandler notModified = new(_ => new HttpResponseMessage(HttpStatusCode.NotModified));
        DTOSUpdateChecker checker304 = CreateChecker(settings.Store, notModified, now.AddHours(25), () => "1.5.0");
        DTOSUpdateCheckResult reused = await checker304.CheckAsync(forceRefresh: true);
        AssertEqual(DTOSUpdateCheckOutcome.UpdateAvailable, reused.Outcome);

        // 304 with no cache → check-failed
        await using TempSettings empty = new();
        RecordingHandler empty304 = new(_ => new HttpResponseMessage(HttpStatusCode.NotModified));
        DTOSUpdateChecker noCache = CreateChecker(empty.Store, empty304, now, () => "1.5.0");
        DTOSUpdateCheckResult failed304 = await noCache.CheckAsync(forceRefresh: true);
        AssertEqual(DTOSUpdateCheckOutcome.Failed, failed304.Outcome);
    }

    private static async Task TestRequiredHeaders()
    {
        await using TempSettings settings = new();
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        RecordingHandler handler = new(request =>
        {
            AssertTrue(request.Headers.UserAgent.ToString().Contains("DTToolKit", StringComparison.OrdinalIgnoreCase));
            AssertTrue(request.Headers.Accept.ToString().Contains("application/vnd.github+json", StringComparison.Ordinal));
            AssertTrue(request.Headers.TryGetValues("X-GitHub-Api-Version", out var versions));
            AssertTrue(versions is not null);
            AssertEqual(DTOSUpdateConstants.ApiVersionHeader, versions!.First());
            return JsonResponse(200, SampleReleaseJson("1.7.0"), null);
        });

        HttpClient client = new(handler)
        {
            Timeout = TimeSpan.FromSeconds(DTOSUpdateConstants.RequestTimeoutSeconds)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(DTOSUpdateConstants.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd(DTOSUpdateConstants.AcceptHeader);
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-GitHub-Api-Version",
            DTOSUpdateConstants.ApiVersionHeader);

        DTOSUpdateChecker checker = new(settings.Store, client, () => now, () => "1.6.0");
        await checker.CheckAsync(forceRefresh: true);
    }

    private static DTOSUpdateChecker CreateChecker(
        DTOSUpdateSettingsStore store,
        HttpMessageHandler handler,
        DateTimeOffset now,
        Func<string?> installed)
    {
        HttpClient client = new(handler)
        {
            Timeout = TimeSpan.FromSeconds(DTOSUpdateConstants.RequestTimeoutSeconds)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(DTOSUpdateConstants.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd(DTOSUpdateConstants.AcceptHeader);
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-GitHub-Api-Version",
            DTOSUpdateConstants.ApiVersionHeader);
        return new DTOSUpdateChecker(store, client, () => now, installed);
    }

    private static DTOSCachedRelease Release(string version) =>
        new()
        {
            Version = version,
            HtmlUrl = DTOSUpdateConstants.ReleasesPageUrl,
            PublishedAtUtc = DateTimeOffset.Parse("2026-09-01T00:00:00Z")
        };

    private static string SampleReleaseJson(
        string tag,
        bool draft = false,
        bool prerelease = false,
        string? name = null,
        string? body = null)
    {
        string releaseName = name ?? $"DTOS {tag}";
        string releaseBody = body ?? "# Notes\n\nHello **world**";
        string escapedName = releaseName.Replace("\\", "\\\\").Replace("\"", "\\\"");
        string escapedBody = releaseBody
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "");
        return $$"""
        {
          "tag_name": "{{tag}}",
          "name": "{{escapedName}}",
          "html_url": "https://github.com/DTToolKit-Tweaks/DTOS/releases/tag/{{tag}}",
          "published_at": "2026-09-02T00:54:56Z",
          "body": "{{escapedBody}}",
          "draft": {{(draft ? "true" : "false")}},
          "prerelease": {{(prerelease ? "true" : "false")}}
        }
        """;
    }

    private static HttpResponseMessage JsonResponse(int statusCode, string json, string? etag)
    {
        HttpResponseMessage response = new((HttpStatusCode)statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrWhiteSpace(etag))
        {
            response.Headers.ETag = new EntityTagHeaderValue(etag.StartsWith('"') ? etag : $"\"{etag}\"");
        }

        return response;
    }

    private static void AssertTrue(bool value)
    {
        if (!value)
        {
            throw new InvalidOperationException("Expected true.");
        }
    }

    private static void AssertFalse(bool value)
    {
        if (value)
        {
            throw new InvalidOperationException("Expected false.");
        }
    }

    private static void AssertNull(object? value)
    {
        if (value is not null)
        {
            throw new InvalidOperationException("Expected null.");
        }
    }

    private static void AssertEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected {expected}, got {actual}.");
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
            _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }

    private sealed class TempSettings : IAsyncDisposable
    {
        public DTOSUpdateSettingsStore Store { get; }
        private readonly string _path;

        public TempSettings()
        {
            _path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            Store = new DTOSUpdateSettingsStore(_path);
        }

        public ValueTask DisposeAsync()
        {
            try
            {
                if (File.Exists(_path))
                {
                    File.Delete(_path);
                }
            }
            catch
            {
            }

            return ValueTask.CompletedTask;
        }
    }
}
