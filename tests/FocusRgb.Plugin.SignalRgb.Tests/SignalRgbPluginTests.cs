using System.Text.Json;
using FocusRgb.Contracts;

namespace FocusRgb.Plugin.SignalRgb.Tests
{
    public sealed class SignalRgbPluginTests
    {
        [Fact]
        public async Task Initialize_ReportsManifestVersionAndVerifiedCapabilityLimits()
        {
            var result = await Plugin().InitializeAsync(Initialize(), TestContext.Current.CancellationToken);
            using var manifest = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "focusrgb-plugin.json")));

            Assert.Equal("signalrgb", result.PluginId);
            Assert.Equal(manifest.RootElement.GetProperty("version").GetString(), result.PluginVersion);
            Assert.Equal(ContractVersion.Current, result.ContractVersion);
            Assert.Equal("supported", result.Capabilities.Single(item => item.Id == "plugin.deactivate").Support);
            Assert.Equal("unverified", result.Capabilities.Single(item => item.Id == "provider.effect.select").Support);
            Assert.Equal("unsupported", result.Capabilities.Single(item => item.Id == "provider.layout.select").Support);
        }

        [Fact]
        public async Task Status_ReturnsUnavailable_WithoutStartingProvider()
        {
            var platform = new FakePlatform { Running = false };

            var result = await Plugin(platform).GetStatusAsync(TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Availability);
            Assert.Equal("provider-not-running", result.Reason?.Code);
            Assert.Empty(platform.Submissions);
        }

        [Fact]
        public async Task Apply_EncodesEffectName_AndReturnsUnverified()
        {
            var platform = new FakePlatform
            {
                Effects = [new SignalRgbEffect("catalog:one", "Aurora & Snow/Fire", true)]
            };

            var result = await Plugin(platform).ApplyBindingAsync(
                Apply(new PluginResourceReference
                {
                    ResourceId = "catalog:one",
                    DisplayName = "Aurora & Snow/Fire"
                }),
                TestContext.Current.CancellationToken);

            Assert.Equal("unverified", result.Outcome);
            var submission = Assert.Single(platform.Submissions);
            Assert.Equal("signalrgb://effect/apply/Aurora%20%26%20Snow%2FFire?-silentlaunch-", submission.Url);
        }

        [Fact]
        public async Task Apply_DoesNotSubmit_WhenProviderIsStopped()
        {
            var platform = new FakePlatform
            {
                Running = false,
                Effects = [new SignalRgbEffect("catalog:one", "Aurora", true)]
            };

            var result = await Plugin(platform).ApplyBindingAsync(
                Apply(new PluginResourceReference { ResourceId = "catalog:one", DisplayName = "Aurora" }),
                TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Outcome);
            Assert.Equal("provider-not-running", result.Reason?.Code);
            Assert.Empty(platform.Submissions);
        }

        [Fact]
        public async Task Apply_RejectsMismatchedCatalogIdentity()
        {
            var platform = new FakePlatform
            {
                Effects = [new SignalRgbEffect("catalog:one", "Aurora", true)]
            };

            var result = await Plugin(platform).ApplyBindingAsync(
                Apply(new PluginResourceReference { ResourceId = "catalog:one", DisplayName = "aurora" }),
                TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Outcome);
            Assert.Equal("resource-not-found", result.Reason?.Code);
            Assert.Empty(platform.Submissions);
        }

        [Fact]
        public async Task Apply_ReturnsUnsupported_WhenLayoutIsRequested()
        {
            var parameters = Apply(new PluginResourceReference { ResourceId = "catalog:one", DisplayName = "Aurora" });
            parameters = new BindingApplyParameters
            {
                Profile = parameters.Profile,
                BindingId = parameters.BindingId,
                RenderingAuthority = parameters.RenderingAuthority,
                DeviceScope = parameters.DeviceScope,
                Effect = parameters.Effect,
                Layout = new PluginResourceReference { ResourceId = "desk", DisplayName = "Desk" }
            };

            var result = await Plugin().ApplyBindingAsync(parameters, TestContext.Current.CancellationToken);

            Assert.Equal("unsupported", result.Outcome);
            Assert.Equal("capability-unsupported", result.Reason?.Code);
        }

        [Fact]
        public async Task Apply_ReportsLauncherFailure()
        {
            var platform = new FakePlatform
            {
                Effects = [new SignalRgbEffect("catalog:one", "Aurora", true)],
                SubmitException = new InvalidOperationException("Launcher failed.")
            };

            var result = await Plugin(platform).ApplyBindingAsync(
                Apply(new PluginResourceReference { ResourceId = "catalog:one", DisplayName = "Aurora" }),
                TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Outcome);
            Assert.Equal("provider-not-running", result.Reason?.Code);
        }

        private const string BlackUrl =
            "signalrgb://effect/apply/Solid%20Color?color=%23000000&breathe=false&-silentlaunch-";

        [Fact]
        public async Task Release_SubmitsBlackOnce_WhenProviderIsRunning()
        {
            var platform = new FakePlatform { Launcher = @"C:\SignalRGB\SignalRgbLauncher.exe" };

            var result = await Plugin(platform).ReleaseBindingAsync(Release(), TestContext.Current.CancellationToken);

            Assert.Equal("released", result.Outcome);
            var submission = Assert.Single(platform.Submissions);
            Assert.Equal(platform.Launcher, submission.Launcher);
            Assert.Equal(BlackUrl, submission.Url);
        }

        [Fact]
        public async Task Release_ReturnsNothingToRelease_WhenProviderIsStopped()
        {
            var platform = new FakePlatform { Running = false, Launcher = null };

            var result = await Plugin(platform).ReleaseBindingAsync(Release(), TestContext.Current.CancellationToken);

            Assert.Equal("nothing-to-release", result.Outcome);
            Assert.Empty(platform.Submissions);
        }

        [Fact]
        public async Task Release_ReturnsUnavailable_WhenLauncherIsMissing()
        {
            var platform = new FakePlatform { Launcher = null };

            var result = await Plugin(platform).ReleaseBindingAsync(Release(), TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Outcome);
            Assert.Empty(platform.Submissions);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Release_ReturnsUnavailable_WhenSubmissionFails(bool win32)
        {
            var platform = new FakePlatform
            {
                SubmitException = win32 ? new System.ComponentModel.Win32Exception(2) : new InvalidOperationException()
            };

            var result = await Plugin(platform).ReleaseBindingAsync(Release(), TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Outcome);
            Assert.Equal(BlackUrl, Assert.Single(platform.Submissions).Url);
        }

        [Fact]
        public async Task Release_ThrowsArgumentNullException_WhenParametersAreNull()
        {
            var platform = new FakePlatform();

            await Assert.ThrowsAsync<ArgumentNullException>("parameters",
                () => Plugin(platform).ReleaseBindingAsync(null!, TestContext.Current.CancellationToken));
            Assert.Empty(platform.Submissions);
        }

        [Fact]
        public async Task Apply_ResubmitsProfileEffect_WhenReappliedAfterRelease()
        {
            var platform = new FakePlatform { Effects = [new SignalRgbEffect("catalog:one", "Aurora", true)] };
            var plugin = Plugin(platform);
            var parameters = Apply(new PluginResourceReference { ResourceId = "catalog:one", DisplayName = "Aurora" });
            var token = TestContext.Current.CancellationToken;

            Assert.Equal("unverified", (await plugin.ApplyBindingAsync(parameters, token)).Outcome);
            Assert.Equal("released", (await plugin.ReleaseBindingAsync(Release(), token)).Outcome);
            Assert.Equal("unverified", (await plugin.ApplyBindingAsync(parameters, token)).Outcome);

            const string effectUrl = "signalrgb://effect/apply/Aurora?-silentlaunch-";
            Assert.Equal([effectUrl, BlackUrl, effectUrl], platform.Submissions.Select(item => item.Url));
        }

        [Fact]
        public async Task Deactivate_DoesNothing_WhenProviderIsStopped()
        {
            var platform = new FakePlatform { Running = false };

            var result = await Plugin(platform).DeactivateAsync(TestContext.Current.CancellationToken);

            Assert.Equal("nothing-to-deactivate", result.Outcome);
            Assert.Empty(platform.Submissions);
            Assert.Null(platform.SubmissionsAtClose);
        }

        [Theory]
        [InlineData(true, "deactivated")]
        [InlineData(false, "still-running")]
        public async Task Deactivate_ReportsExitAfterBlack_WhenCloseAttemptCompletes(bool exits, string outcome)
        {
            var platform = new FakePlatform { Exits = exits };

            var result = await Plugin(platform).DeactivateAsync(TestContext.Current.CancellationToken);

            Assert.Equal(outcome, result.Outcome);
            Assert.Equal(1, platform.SubmissionsAtClose);
            Assert.Equal(BlackUrl, Assert.Single(platform.Submissions).Url);
            if (exits)
            {
                Assert.Null(result.Reason);
            }
            else
            {
                Assert.Equal("provider-still-running", result.Reason?.Code);
                Assert.Equal("SignalRGB is still running. Lights-off was requested.", result.Reason?.Message);
            }
        }

        [Theory]
        [InlineData("missing")]
        [InlineData("invalid")]
        [InlineData("win32")]
        public async Task Deactivate_SkipsClose_WhenLauncherIsUnavailable(string failure)
        {
            var platform = new FakePlatform
            {
                Launcher = failure == "missing" ? null : "SignalRgbLauncher.exe",
                SubmitException = failure switch
                {
                    "invalid" => new InvalidOperationException(),
                    "win32" => new System.ComponentModel.Win32Exception(2),
                    _ => null
                }
            };

            var result = await Plugin(platform).DeactivateAsync(TestContext.Current.CancellationToken);

            Assert.Equal("unavailable", result.Outcome);
            Assert.Equal(failure == "missing" ? "launcher-missing" : "launcher-failed", result.Reason?.Code);
            Assert.False(string.IsNullOrWhiteSpace(result.Reason?.Message));
            Assert.Null(platform.SubmissionsAtClose);
        }

        [Fact]
        public async Task Deactivate_SkipsSubmission_WhenAlreadyCancelled()
        {
            var platform = new FakePlatform();
            using var source = new CancellationTokenSource();
            source.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Plugin(platform).DeactivateAsync(source.Token));
            Assert.Empty(platform.Submissions);
            Assert.Null(platform.SubmissionsAtClose);
        }

        [Fact]
        public async Task Apply_ResubmitsEffect_WhenProviderReopensAfterDeactivation()
        {
            var platform = new FakePlatform { Effects = [new SignalRgbEffect("catalog:one", "Aurora", true)] };
            var plugin = Plugin(platform);
            var parameters = Apply(new PluginResourceReference { ResourceId = "catalog:one", DisplayName = "Aurora" });
            var token = TestContext.Current.CancellationToken;

            Assert.Equal("unverified", (await plugin.ApplyBindingAsync(parameters, token)).Outcome);
            Assert.Equal("deactivated", (await plugin.DeactivateAsync(token)).Outcome);
            Assert.Equal("unavailable", (await plugin.ApplyBindingAsync(parameters, token)).Outcome);
            platform.Running = true;
            Assert.Equal("unverified", (await plugin.ApplyBindingAsync(parameters, token)).Outcome);

            const string effectUrl = "signalrgb://effect/apply/Aurora?-silentlaunch-";
            Assert.Equal([effectUrl, BlackUrl, effectUrl], platform.Submissions.Select(item => item.Url));
        }

        [Fact]
        public async Task Catalog_ReturnsEffects_AndRejectsLayouts()
        {
            var platform = new FakePlatform
            {
                Effects =
                [
                    new SignalRgbEffect("builtin:one", "One", true),
                    new SignalRgbEffect("catalog:two", "Two", false, "Not downloaded.")
                ]
            };
            var plugin = Plugin(platform);

            var effects = await plugin.ListCatalogAsync(
                new CatalogListParameters { Kind = "effect" }, TestContext.Current.CancellationToken);
            var layouts = await plugin.ListCatalogAsync(
                new CatalogListParameters { Kind = "layout" }, TestContext.Current.CancellationToken);

            Assert.Equal("supported", effects.Support);
            Assert.Equal(2, effects.Items.Count);
            Assert.False(effects.Items.Single(item => item.ResourceId == "catalog:two").Available);
            Assert.Equal("unsupported", layouts.Support);
        }

        private static SignalRgbPlugin Plugin(FakePlatform? platform = null) => new(platform ?? new FakePlatform());

        private static InitializeParameters Initialize() => new()
        {
            ContractVersion = ContractVersion.Current,
            Host = new PluginHostInfo { Name = "tests", Version = "1.0.0" }
        };

        private static BindingApplyParameters Apply(PluginResourceReference effect) => new()
        {
            Profile = "default",
            BindingId = "main",
            RenderingAuthority = "provider",
            DeviceScope = new PluginDeviceScope { Kind = "provider-managed" },
            Effect = effect
        };

        private static BindingReleaseParameters Release() => new() { Profile = "default", BindingId = "main" };

        private sealed class FakePlatform : ISignalRgbPlatform
        {
            public bool Running { get; set; } = true;
            public bool Exits { get; init; } = true;
            public int? SubmissionsAtClose { get; private set; }
            public IReadOnlyList<SignalRgbEffect> Effects { get; init; } = [];
            public string? Launcher { get; init; } = "SignalRgbLauncher.exe";
            public Exception? SubmitException { get; init; }
            public List<(string Launcher, string Url)> Submissions { get; } = [];

            public bool IsProviderRunning() => Running;

            public Task<bool> TryCloseProviderAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SubmissionsAtClose = Submissions.Count;
                Running = !Exits;
                return Task.FromResult(Exits);
            }

            public string? FindLauncher() => Launcher;
            public IReadOnlyList<SignalRgbEffect> ListEffects() => Effects;

            public void SubmitEffect(string launcherPath, string applicationUrl)
            {
                Submissions.Add((launcherPath, applicationUrl));
                if (SubmitException is not null)
                {
                    throw SubmitException;
                }
            }
        }
    }
}
