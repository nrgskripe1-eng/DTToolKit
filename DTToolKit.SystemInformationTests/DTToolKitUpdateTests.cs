#nullable enable

using DTToolKit.Services.DTOSUpdate;
using DTToolKit.Services.DTToolKitUpdate;
using DTToolKit.Utils;
using System.Globalization;
using System.Text.Json;

internal static class DTToolKitUpdateTests
{
    public static void RunAll()
    {
        RunStep(nameof(TestReleaseUrlAlwaysFixed), TestReleaseUrlAlwaysFixed);
        RunStep(nameof(TestVersionComparisonAssemblyVsTag), TestVersionComparisonAssemblyVsTag);
        RunStep(nameof(TestNotifyDecisionSkipSnoozeDisabled), TestNotifyDecisionSkipSnoozeDisabled);
        RunStep(nameof(TestNoticeContent), TestNoticeContent);
        RunStep(nameof(TestLegacyCachedTagUrlMigrated), TestLegacyCachedTagUrlMigrated);
        RunStep(nameof(TestParsePrefersAssetVersionAndIgnoresHtmlUrl), TestParsePrefersAssetVersionAndIgnoresHtmlUrl);
        RunStep(nameof(TestHelperAndCheckerAgreeOnNewer), TestHelperAndCheckerAgreeOnNewer);
        RunStep(nameof(TestVersionSyncAllowsOnePointZeroReset), TestVersionSyncAllowsOnePointZeroReset);
        if (!string.IsNullOrWhiteSpace(DTToolKitUpdateConstants.ReleasesApiUrl))
        {
            RunStep(nameof(TestManualCheckNeverReopensNotice), TestManualCheckNeverReopensNotice);
        }
        Console.WriteLine("DTToolKitUpdateTests: all passed.");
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

    private static void TestReleaseUrlAlwaysFixed()
    {
        string fixedUrl = DTToolKitUpdateConstants.ReleasesPageUrl;
        AssertEqual("https://github.com/nrgskripe1-eng/DTToolKit/releases", fixedUrl);
        AssertEqual("https://github.com/nrgskripe1-eng/DTToolKit/releases", fixedUrl);
        AssertFalse(fixedUrl.Contains("/tag/", StringComparison.OrdinalIgnoreCase));
        AssertFalse(fixedUrl.Contains("/latest", StringComparison.OrdinalIgnoreCase));

        AssertEqual(fixedUrl, DTToolKitReleaseUrl.ResolveSafeOpenUrl(
            "https://github.com/DTToolKit-Tweaks/DTToolKit/releases/tag/v1.7.0"));
        AssertEqual(fixedUrl, DTToolKitReleaseUrl.ResolveSafeOpenUrl(
            "https://evil.com/DTToolKit-Tweaks/DTToolKit/releases/tag/1"));
        AssertEqual(fixedUrl, DTToolKitReleaseUrl.ResolveSafeOpenUrl(null));
        AssertEqual(fixedUrl, DTToolKitReleaseUrl.ResolveSafeOpenUrl("not a url"));
    }

    private static void TestVersionComparisonAssemblyVsTag()
    {
        AssertEqual(0, DTOSSemVer.CompareVersions("1.7.0.0", "v1.7.0"));
        AssertTrue(DTOSSemVer.CompareVersions("v1.10", "v1.9") > 0);
        AssertFalse(DTOSSemVer.IsNewer("1.7.0", "1.7.0.0"));
        AssertTrue(DTOSSemVer.IsNewer("1.8.0", "1.7.0.0"));
    }

    private static void TestNotifyDecisionSkipSnoozeDisabled()
    {
        DateTimeOffset now = DateTimeOffset.Parse("2026-10-10T12:00:00Z");
        DTToolKitCachedRelease latest = Release("1.8.0");

        AssertFalse(DTToolKitUpdateDecision.ShouldShowNotice(
            "1.7.0.0",
            latest,
            new DTToolKitUpdateSettingsDocument { Enabled = false },
            now,
            updatesEnabled: false,
            notifiedThisSession: false));

        AssertFalse(DTToolKitUpdateDecision.ShouldShowNotice(
            "1.7.0.0",
            latest,
            new DTToolKitUpdateSettingsDocument { Enabled = true },
            now,
            updatesEnabled: true,
            notifiedThisSession: true));

        AssertEqual(
            DTToolKitUpdateNotifyReason.SkippedVersion,
            DTToolKitUpdateDecision.ShouldNotify(
                "1.7.0.0",
                latest,
                new DTToolKitUpdateSettingsDocument { SkippedVersion = "1.8.0" },
                now,
                updatesEnabled: true));

        AssertEqual(
            DTToolKitUpdateNotifyReason.Snoozed,
            DTToolKitUpdateDecision.ShouldNotify(
                "1.7.0.0",
                latest,
                new DTToolKitUpdateSettingsDocument
                {
                    SnoozedVersion = "1.8.0",
                    SnoozeUntilUtc = now.AddDays(1)
                },
                now,
                updatesEnabled: true));

        AssertTrue(DTToolKitUpdateDecision.ShouldShowNotice(
            "1.7.0.0",
            latest,
            new DTToolKitUpdateSettingsDocument { Enabled = true },
            now,
            updatesEnabled: true,
            notifiedThisSession: false));
    }

    private static void TestNoticeContent()
    {
        Dictionary<string, string> strings = new(StringComparer.Ordinal)
        {
            ["DTToolKitUpdate_Title"] = "DTToolKit update available",
            ["DTToolKitUpdate_Body"] = "DTToolKit {0} is out. You're on {1}.",
            ["DTToolKitUpdate_Published"] = "Published {0}",
            ["DTToolKitUpdate_ViewRelease"] = "View release",
            ["DTToolKitUpdate_RemindLater"] = "Remind me later",
            ["DTToolKitUpdate_SkipVersion"] = "Skip this version"
        };

        DTToolKitUpdateNoticeModel notice = DTToolKitUpdateNotice.Create(
            "1.8.0",
            "1.7.0.0",
            DateTimeOffset.Parse("2026-09-01T00:54:56Z"),
            key => strings[key],
            CultureInfo.GetCultureInfo("en-US"));

        AssertEqual("DTToolKit update available", notice.Title);
        AssertEqual("DTToolKit 1.8.0 is out. You're on 1.7.0.0.", notice.BodyLine);
        AssertTrue(notice.HasPublishedLine);
    }

    private static void TestLegacyCachedTagUrlMigrated()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(
            path,
            """
            {
              "Enabled": true,
              "CachedRelease": {
                "Version": "1.6.0",
                "HtmlUrl": "https://github.com/DTToolKit-Tweaks/DTToolKit/releases/tag/v1.6.0",
                "PublishedAtUtc": "2026-09-02T00:54:56Z"
              }
            }
            """);

        DTToolKitUpdateSettingsStore store = new(path);
        DTToolKitCachedRelease? cached = store.Snapshot().CachedRelease;
        AssertTrue(cached is not null);
        AssertEqual(DTToolKitUpdateConstants.ReleasesPageUrl, cached!.HtmlUrl);
        AssertFalse(cached.HtmlUrl.Contains("/tag/", StringComparison.OrdinalIgnoreCase));
        AssertEqual(
            DTToolKitUpdateConstants.ReleasesPageUrl,
            DTToolKitReleaseUrl.ResolveSafeOpenUrl(cached.HtmlUrl));
        File.Delete(path);
    }

    private static void TestParsePrefersAssetVersionAndIgnoresHtmlUrl()
    {
        string json = """
        {
          "tag_name": "v1.0.0",
          "name": "DTToolKit 1.0.0",
          "html_url": "https://github.com/DTToolKit-Tweaks/DTToolKit/releases/tag/v1.0.0",
          "published_at": "2026-09-02T00:54:56Z",
          "draft": false,
          "prerelease": false,
          "assets": [
            {
              "name": "DTToolKit-Setup-1.8.0-Stable.exe",
              "browser_download_url": "https://example.com/setup.exe"
            }
          ]
        }
        """;

        DTToolKitCachedRelease? release = DTToolKitUpdateChecker.TryParseRelease(json);
        AssertTrue(release is not null);
        AssertEqual("1.8.0", release!.Version);
        AssertEqual(DTToolKitUpdateConstants.ReleasesPageUrl, release.HtmlUrl);

        using JsonDocument document = JsonDocument.Parse(json);
        AssertTrue(DTToolKitUpdateHelper.TryResolveReleaseVersion(document.RootElement, out Version? helperVersion));
        AssertEqual("1.8.0", helperVersion!.ToString());
    }

    private static void TestHelperAndCheckerAgreeOnNewer()
    {
        Version current = new(1, 7, 0, 0);
        Version available = new(1, 8, 0);
        DTToolKitUpdateStatus status = new(current, available, "https://example.com/setup.exe");
        AssertTrue(status.IsUpdateAvailable);

        AssertEqual(
            DTToolKitUpdateAvailability.UpdateAvailable,
            DTToolKitUpdateDecision.GetUpdateStatus("1.7.0.0", Release("1.8.0")));
        AssertEqual(
            DTToolKitUpdateAvailability.UpToDate,
            DTToolKitUpdateDecision.GetUpdateStatus("1.7.0.0", Release("1.7.0")));
    }

    private static void TestVersionSyncAllowsOnePointZeroReset()
    {
        AssertTrue(DTToolKitVersionSync.IsUpdateAvailable("1.0.0", "1.9.0.0"));
        AssertTrue(DTToolKitVersionSync.IsUpdateAvailable("1.0", "1.8.0"));
        AssertTrue(DTToolKitVersionSync.IsResetDowngrade("1.0.1", "1.9.0"));
        AssertFalse(DTToolKitVersionSync.IsUpdateAvailable("1.0.0", "1.0.0"));
        AssertFalse(DTToolKitVersionSync.IsUpdateAvailable("1.8.0", "1.9.0"));
        AssertFalse(DTToolKitVersionSync.IsUpdateAvailable("1.1.0", "1.9.0"));
        AssertTrue(DTToolKitVersionSync.IsUpdateAvailable("1.10.0", "1.9.0"));

        DTToolKitUpdateStatus status = new(new Version(1, 9, 0, 0), new Version(1, 0, 0), "https://example.com/setup.exe");
        AssertTrue(status.IsUpdateAvailable);

        AssertEqual(
            DTToolKitUpdateAvailability.UpdateAvailable,
            DTToolKitUpdateDecision.GetUpdateStatus("1.9.0.0", Release("1.0.0")));
        AssertEqual(
            DTToolKitUpdateAvailability.UpToDate,
            DTToolKitUpdateDecision.GetUpdateStatus("1.0.0", Release("1.0.0")));
    }

    private static void TestManualCheckNeverReopensNotice()
    {
        string path = Path.Combine(Path.GetTempPath(), "DTToolKit-tests", Guid.NewGuid().ToString("N") + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        const string releaseJson = """
        {
          "tag_name": "v1.8.0",
          "html_url": "https://github.com/DTToolKit-Tweaks/DTToolKit/releases/tag/v1.8.0",
          "published_at": "2026-09-02T00:54:56Z",
          "draft": false,
          "prerelease": false,
          "assets": [
            { "name": "DTToolKit-Setup-1.8.0-Stable.exe", "browser_download_url": "https://github.com/x/y.exe" }
          ]
        }
        """;

        DTToolKitUpdateChecker NewChecker() => new(
            new DTToolKitUpdateSettingsStore(path),
            new HttpClient(new StaticJsonHandler(releaseJson)),
            () => DateTimeOffset.Parse("2026-10-10T12:00:00Z"),
            () => "1.7.0.0");

        // Automatic startup check: the user should see the notice once.
        DTToolKitUpdateCheckResult startup = NewChecker().CheckAsync().GetAwaiter().GetResult();
        AssertEqual(DTToolKitUpdateCheckOutcome.UpdateAvailable, startup.Outcome);
        AssertTrue(startup.ShouldNotify);

        // Manual Settings check: refreshes status but must not re-open the notice.
        DTToolKitUpdateCheckResult manual = NewChecker()
            .CheckAsync(forceRefresh: true, ignoreSessionGate: true)
            .GetAwaiter()
            .GetResult();
        AssertEqual(DTToolKitUpdateCheckOutcome.UpdateAvailable, manual.Outcome);
        AssertFalse(manual.ShouldNotify);

        File.Delete(path);
    }

    private sealed class StaticJsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
    }

    private static DTToolKitCachedRelease Release(string version) =>
        new()
        {
            Version = version,
            HtmlUrl = DTToolKitUpdateConstants.ReleasesPageUrl,
            PublishedAtUtc = DateTimeOffset.Parse("2026-09-01T00:00:00Z")
        };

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

    private static void AssertEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
        }
    }
}
