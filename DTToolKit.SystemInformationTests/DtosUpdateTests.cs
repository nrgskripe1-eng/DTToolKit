#nullable enable

using DTToolKit.Services.DtosUpdate;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

internal static class DtosUpdateTests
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
        RunStep(nameof(TestFetchHandling), () => TestFetchHandling().GetAwaiter().GetResult());
        RunStep(nameof(TestThrottleAndManualBypass), () => TestThrottleAndManualBypass().GetAwaiter().GetResult());
        RunStep(nameof(TestManualCheckAfterSkipAndToggleOff), () => TestManualCheckAfterSkipAndToggleOff().GetAwaiter().GetResult());
        RunStep(nameof(TestRequiredHeaders), () => TestRequiredHeaders().GetAwaiter().GetResult());
        Console.WriteLine("DtosUpdateTests: all passed.");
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
        AssertEqual(0, DtosSemVer.CompareVersions("v1.4.0", "1.4.0"));
        AssertTrue(DtosSemVer.CompareVersions("1.10.0", "1.9.0") > 0);
        AssertTrue(DtosSemVer.CompareVersions("v1.10", "v1.9") > 0);
        AssertEqual(0, DtosSemVer.CompareVersions("1.4", "1.4.0"));
        AssertEqual(0, DtosSemVer.CompareVersions("1.7.0.0", "v1.7.0"));
        AssertTrue(DtosSemVer.CompareVersions("1.4.0-beta.1", "1.4.0") < 0);
        AssertTrue(DtosSemVer.CompareVersions("1.5.0", "1.4.9") > 0);
        AssertNull(DtosSemVer.CompareVersions("not-a-version", "1.0.0"));
        AssertNull(DtosSemVer.CompareVersions("1.0.0", "??"));
        AssertFalse(DtosSemVer.IsNewer("1.4.0", "1.4.0"));
        AssertTrue(DtosSemVer.IsNewer("1.5.0", "1.4.0"));
    }

    private static void TestGetUpdateStatus()
    {
        AssertEqual(
            DtosUpdateAvailability.UpdateAvailable,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", Release("1.6.0")));
        AssertEqual(
            DtosUpdateAvailability.UpToDate,
            DtosUpdateDecision.GetUpdateStatus("1.6.0", Release("1.6.0")));
        AssertEqual(
            DtosUpdateAvailability.UpToDate,
            DtosUpdateDecision.GetUpdateStatus("1.7.0", Release("1.6.0")));
        AssertEqual(
            DtosUpdateAvailability.Unknown,
            DtosUpdateDecision.GetUpdateStatus(null, Release("1.6.0")));
        AssertEqual(
            DtosUpdateAvailability.Unknown,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", null));
        AssertEqual(
            DtosUpdateAvailability.Unknown,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", Release("not-a-version")));
    }

    private static void TestNotifyDecision()
    {
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        DtosCachedRelease latest = Release("1.7.0");
        DtosUpdateSettingsDocument settings = new();

        AssertEqual(
            DtosUpdateNotifyReason.Notify,
            DtosUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));
        AssertEqual(
            DtosUpdateNotifyReason.NotNewer,
            DtosUpdateDecision.ShouldNotify("1.7.0", latest, settings, now, true));
        AssertEqual(
            DtosUpdateNotifyReason.NotNewer,
            DtosUpdateDecision.ShouldNotify("1.8.0", latest, settings, now, true));
        AssertEqual(
            DtosUpdateNotifyReason.InstalledUnknown,
            DtosUpdateDecision.ShouldNotify(null, latest, settings, now, true));
        // Draft/prerelease are filtered before decision; null latest => LatestUnknown.
        AssertEqual(
            DtosUpdateNotifyReason.LatestUnknown,
            DtosUpdateDecision.ShouldNotify("1.6.0", null, settings, now, true));

        settings.SkippedVersion = "1.7.0";
        AssertEqual(
            DtosUpdateNotifyReason.SkippedVersion,
            DtosUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));

        settings.SkippedVersion = "1.7.0";
        DtosCachedRelease newer = Release("1.8.0");
        AssertEqual(
            DtosUpdateNotifyReason.Notify,
            DtosUpdateDecision.ShouldNotify("1.6.0", newer, settings, now, true));

        settings = new DtosUpdateSettingsDocument
        {
            SnoozedVersion = "1.7.0",
            SnoozeUntilUtc = now.AddDays(1)
        };
        AssertEqual(
            DtosUpdateNotifyReason.Snoozed,
            DtosUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));

        settings.SnoozeUntilUtc = now.AddMinutes(-1);
        AssertEqual(
            DtosUpdateNotifyReason.Notify,
            DtosUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, true));

        AssertEqual(
            DtosUpdateNotifyReason.Disabled,
            DtosUpdateDecision.ShouldNotify("1.6.0", latest, settings, now, false));

        AssertTrue(DtosUpdateDecision.IsWithinCheckInterval(now.AddHours(-1), now));
        AssertFalse(DtosUpdateDecision.IsWithinCheckInterval(now.AddHours(-25), now));
    }

    private static void TestDismissDoesNotChangeAvailability()
    {
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        DtosCachedRelease latest = Release("1.6.0");
        DtosUpdateSettingsDocument settings = new();

        AssertEqual(
            DtosUpdateAvailability.UpdateAvailable,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", latest));

        // Session dismissed (X)
        AssertFalse(DtosUpdateDecision.ShouldShowNotice("1.5.0", latest, settings, now, true, notifiedThisSession: true));
        AssertEqual(
            DtosUpdateAvailability.UpdateAvailable,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", latest));

        // Remind me later
        settings = new DtosUpdateSettingsDocument
        {
            SnoozedVersion = "1.6.0",
            SnoozeUntilUtc = now.AddDays(3)
        };
        AssertFalse(DtosUpdateDecision.ShouldShowNotice("1.5.0", latest, settings, now, true, false));
        AssertEqual(
            DtosUpdateAvailability.UpdateAvailable,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", latest));

        // Skip this version
        settings = new DtosUpdateSettingsDocument { SkippedVersion = "1.6.0" };
        AssertFalse(DtosUpdateDecision.ShouldShowNotice("1.5.0", latest, settings, now, true, false));
        AssertEqual(
            DtosUpdateAvailability.UpdateAvailable,
            DtosUpdateDecision.GetUpdateStatus("1.5.0", latest));

        string row = DtosUpdateDecision.FormatSettingsStatusText(
            DtosUpdateAvailability.UpdateAvailable,
            "1.5.0",
            latest,
            isSkipped: true,
            key => key switch
            {
                "DtosUpdate_AvailableStatus" => "DTOS {0} is available. You're on {1}.",
                "DtosUpdate_SkippedMarker" => "(skipped)",
                "DtosUpdate_UpToDate" => "You're up to date",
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
            "DtosUpdate_AvailableStatus" => "DTOS {0} is available. You're on {1}.",
            "DtosUpdate_SkippedMarker" => "(skipped)",
            "DtosUpdate_UpToDate" => "You're up to date",
            "DtosUpdate_CouldNotCheck" => "Couldn't check right now",
            "DtosUpdate_VersionUnknown" => "Couldn't determine your DTOS version",
            _ => key
        };

        AssertEqual(
            "You're up to date",
            DtosUpdateDecision.FormatSettingsStatusText(
                DtosUpdateAvailability.UpToDate, "1.6.0", Release("1.6.0"), false, Get));
        AssertEqual(
            "Couldn't check right now",
            DtosUpdateDecision.FormatSettingsStatusText(
                DtosUpdateAvailability.CheckFailed, "1.5.0", null, false, Get));
        AssertEqual(
            "Couldn't determine your DTOS version",
            DtosUpdateDecision.FormatSettingsStatusText(
                DtosUpdateAvailability.Unknown, null, null, false, Get));

        string available = DtosUpdateDecision.FormatSettingsStatusText(
            DtosUpdateAvailability.UpdateAvailable, "1.5.0", Release("1.6.0"), false, Get);
        AssertTrue(available.StartsWith("DTOS 1.6.0 is available", StringComparison.Ordinal));
        AssertFalse(available.Contains("You're up to date", StringComparison.Ordinal));
    }

    private static void TestDismissDoesNotClearCacheOrEnabled()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        DtosUpdateSettingsStore store = new(path);
        DtosCachedRelease release = Release("1.6.0");
        store.MarkSuccessfulCheck(DateTimeOffset.UtcNow, "\"etag\"", release);
        store.IsEnabled = true;

        store.SnoozeVersion("1.6.0", DateTimeOffset.UtcNow.AddDays(3));
        DtosUpdateSettingsDocument afterSnooze = store.Snapshot();
        AssertTrue(afterSnooze.Enabled);
        AssertEqual("1.6.0", afterSnooze.CachedRelease?.Version);
        AssertEqual("\"etag\"", afterSnooze.ETag);

        store.SkipVersion("1.6.0");
        DtosUpdateSettingsDocument afterSkip = store.Snapshot();
        AssertTrue(afterSkip.Enabled);
        AssertEqual("1.6.0", afterSkip.CachedRelease?.Version);
        AssertEqual("\"etag\"", afterSkip.ETag);
        File.Delete(path);
    }

    private static void TestNoticeContent()
    {
        Dictionary<string, string> strings = new(StringComparer.Ordinal)
        {
            ["DtosUpdate_Title"] = "DTOS update available",
            ["DtosUpdate_Body"] = "DTOS {0} is out. You're on {1}.",
            ["DtosUpdate_Published"] = "Published {0}",
            ["DtosUpdate_ViewRelease"] = "View release",
            ["DtosUpdate_RemindLater"] = "Remind me later",
            ["DtosUpdate_SkipVersion"] = "Skip this version"
        };

        DtosUpdateNoticeModel notice = DtosUpdateNotice.Create(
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

        DtosUpdateNoticeModel noDate = DtosUpdateNotice.Create(
            "1.6",
            "1.5",
            publishedAtUtc: null,
            key => strings[key],
            CultureInfo.GetCultureInfo("en-US"));
        AssertFalse(noDate.HasPublishedLine);

        // Long markdown body must not appear in the notice model at all.
        DtosCachedRelease? parsed = DtosUpdateChecker.TryParseRelease(
            SampleReleaseJson("1.6", name: "DTOS v0.6", body: "# Notes\n\n" + new string('x', 500)));
        AssertTrue(parsed is not null);
        DtosUpdateNoticeModel fromParsed = DtosUpdateNotice.Create(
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
        DtosCachedRelease? release = DtosUpdateChecker.TryParseRelease(
            SampleReleaseJson("1.6", name: "DTOS v0.6"));
        AssertTrue(release is not null);
        AssertEqual("1.6", release!.Version);
        AssertEqual(DtosUpdateConstants.ReleasesPageUrl, release.HtmlUrl);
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
                "HtmlUrl": "https://github.com/Unconfigured/DTOS/releases/tag/1.6",
                "PublishedAtUtc": "2026-09-02T00:54:56Z",
                "NotesExcerpt": "should not appear",
                "Title": "DTOS v0.6"
              }
            }
            """);

        DtosUpdateSettingsStore store = new(path);
        DtosCachedRelease? cached = store.Snapshot().CachedRelease;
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
        string fixedUrl = DtosUpdateConstants.ReleasesPageUrl;
        AssertFalse(fixedUrl.Contains("/tag/", StringComparison.OrdinalIgnoreCase));
        AssertFalse(fixedUrl.Contains("/latest", StringComparison.OrdinalIgnoreCase));

        // Always returns the fixed list page — never a tag-pinned API url.
        AssertEqual(fixedUrl, DtosReleaseUrl.ResolveSafeOpenUrl(
            "https://github.com/Unconfigured/DTOS/releases/tag/1.7.0"));
        AssertEqual(fixedUrl, DtosReleaseUrl.ResolveSafeOpenUrl(
            "http://github.com/Unconfigured/DTOS/releases/tag/1"));
        AssertEqual(fixedUrl, DtosReleaseUrl.ResolveSafeOpenUrl(
            "https://evil.com/Unconfigured/DTOS/releases/tag/1"));
        AssertEqual(fixedUrl, DtosReleaseUrl.ResolveSafeOpenUrl(
            "https://github.com/other/repo/releases/tag/1"));
        AssertEqual(fixedUrl, DtosReleaseUrl.ResolveSafeOpenUrl("not a url"));
        AssertEqual(fixedUrl, DtosReleaseUrl.ResolveSafeOpenUrl(null));

        AssertTrue(DtosReleaseUrl.TryValidateReleaseUrl(fixedUrl, out string? valid));
        AssertEqual(fixedUrl, valid);
    }

    private static void TestSettingsPersistenceDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ not json");
        DtosUpdateSettingsStore store = new(path);
        AssertTrue(store.IsEnabled);
        AssertNull(store.Snapshot().CachedRelease);
        File.Delete(path);
    }

    private static async Task TestFetchHandling()
    {
        await using TempSettings settings = new();
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");

        // 200 OK
        {
            RecordingHandler handler = new(_ => JsonResponse(200, SampleReleaseJson("1.7.0"), "etag-1"));
            DtosUpdateChecker checker = CreateChecker(settings.Store, handler, now, () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, result.Outcome);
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
            DtosUpdateChecker checker = CreateChecker(settings.Store, handler, now.AddHours(25), () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, result.Outcome);
            AssertEqual("1.7.0", result.Latest?.Version);
        }

        // 404
        {
            await using TempSettings empty = new();
            RecordingHandler handler = new(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
            DtosUpdateChecker checker = CreateChecker(empty.Store, handler, now, () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.NoReleases, result.Outcome);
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
            DtosUpdateChecker checker = CreateChecker(limited.Store, handler, now, () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.Failed, result.Outcome);
            AssertTrue(limited.Store.Snapshot().RateLimitRetryAfterUtc > now);

            DtosUpdateCheckResult blocked = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.SkippedRateLimited, blocked.Outcome);
        }

        // malformed JSON
        {
            await using TempSettings bad = new();
            RecordingHandler handler = new(_ => JsonResponse(200, "{bad", null));
            DtosUpdateChecker checker = CreateChecker(bad.Store, handler, now, () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.Failed, result.Outcome);
            AssertFalse(result.ShouldNotify);
        }

        // draft ignored
        {
            await using TempSettings draft = new();
            RecordingHandler handler = new(_ => JsonResponse(200, SampleReleaseJson("1.9.0", draft: true), null));
            DtosUpdateChecker checker = CreateChecker(draft.Store, handler, now, () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: true);
            AssertEqual(DtosUpdateCheckOutcome.Failed, result.Outcome);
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
            DtosUpdateChecker checker = CreateChecker(disabled.Store, handler, now, () => "1.6.0");
            DtosUpdateCheckResult result = await checker.CheckAsync(forceRefresh: false);
            AssertEqual(DtosUpdateCheckOutcome.SkippedDisabled, result.Outcome);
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

        DtosUpdateChecker checker = CreateChecker(settings.Store, handler, now, () => "1.6.0");
        await checker.CheckAsync(forceRefresh: true);
        AssertEqual(1, calls);

        DtosUpdateCheckResult throttled = await checker.CheckAsync(forceRefresh: false);
        AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, throttled.Outcome);
        AssertEqual(1, calls);

        DtosUpdateCheckResult manual = await checker.CheckAsync(forceRefresh: true);
        AssertEqual(2, calls);
        AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, manual.Outcome);
    }

    private static async Task TestManualCheckAfterSkipAndToggleOff()
    {
        await using TempSettings settings = new();
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        RecordingHandler handler = new(_ => JsonResponse(200, SampleReleaseJson("1.6.0"), "etag-s"));
        DtosUpdateChecker checker = CreateChecker(settings.Store, handler, now, () => "1.5.0");

        DtosUpdateCheckResult first = await checker.CheckAsync(forceRefresh: true);
        AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, first.Outcome);
        AssertTrue(first.ShouldNotify);

        settings.Store.SkipVersion("1.6.0");
        settings.Store.IsEnabled = false;
        checker.MarkNotifiedThisSession();

        DtosUpdateCheckResult manual = await checker.CheckAsync(forceRefresh: true, ignoreSessionGate: true);
        AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, manual.Outcome);
        AssertFalse(manual.ShouldNotify);
        AssertEqual(DtosUpdateNotifyReason.SkippedVersion, manual.NotifyReason);

        // 304 with cache
        RecordingHandler notModified = new(_ => new HttpResponseMessage(HttpStatusCode.NotModified));
        DtosUpdateChecker checker304 = CreateChecker(settings.Store, notModified, now.AddHours(25), () => "1.5.0");
        DtosUpdateCheckResult reused = await checker304.CheckAsync(forceRefresh: true);
        AssertEqual(DtosUpdateCheckOutcome.UpdateAvailable, reused.Outcome);

        // 304 with no cache → check-failed
        await using TempSettings empty = new();
        RecordingHandler empty304 = new(_ => new HttpResponseMessage(HttpStatusCode.NotModified));
        DtosUpdateChecker noCache = CreateChecker(empty.Store, empty304, now, () => "1.5.0");
        DtosUpdateCheckResult failed304 = await noCache.CheckAsync(forceRefresh: true);
        AssertEqual(DtosUpdateCheckOutcome.Failed, failed304.Outcome);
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
            AssertEqual(DtosUpdateConstants.ApiVersionHeader, versions!.First());
            return JsonResponse(200, SampleReleaseJson("1.7.0"), null);
        });

        HttpClient client = new(handler)
        {
            Timeout = TimeSpan.FromSeconds(DtosUpdateConstants.RequestTimeoutSeconds)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(DtosUpdateConstants.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd(DtosUpdateConstants.AcceptHeader);
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-GitHub-Api-Version",
            DtosUpdateConstants.ApiVersionHeader);

        DtosUpdateChecker checker = new(settings.Store, client, () => now, () => "1.6.0");
        await checker.CheckAsync(forceRefresh: true);
    }

    private static DtosUpdateChecker CreateChecker(
        DtosUpdateSettingsStore store,
        HttpMessageHandler handler,
        DateTimeOffset now,
        Func<string?> installed)
    {
        HttpClient client = new(handler)
        {
            Timeout = TimeSpan.FromSeconds(DtosUpdateConstants.RequestTimeoutSeconds)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(DtosUpdateConstants.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd(DtosUpdateConstants.AcceptHeader);
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-GitHub-Api-Version",
            DtosUpdateConstants.ApiVersionHeader);
        return new DtosUpdateChecker(store, client, () => now, installed);
    }

    private static DtosCachedRelease Release(string version) =>
        new()
        {
            Version = version,
            HtmlUrl = DtosUpdateConstants.ReleasesPageUrl,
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
          "html_url": "https://github.com/Unconfigured/DTOS/releases/tag/{{tag}}",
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
        public DtosUpdateSettingsStore Store { get; }
        private readonly string _path;

        public TempSettings()
        {
            _path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            Store = new DtosUpdateSettingsStore(_path);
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
