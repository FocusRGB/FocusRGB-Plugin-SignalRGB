using System.Text.Json;
using FocusRgb.Contracts;

namespace FocusRgb.Plugin.SignalRgb.Tests
{
    public sealed class PluginManifestTests
    {
        [Fact]
        public void Manifest_DeclaresExpectedContractAndDisplayName_WhenLoaded()
        {
            using JsonDocument manifest = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "focusrgb-plugin.json")));

            var contractVersion = manifest.RootElement.GetProperty("contractVersion").GetString();
            Assert.Equal("1.8", contractVersion);
            Assert.Equal(ContractVersion.Current, contractVersion);
            Assert.Equal("SignalRGB", manifest.RootElement.GetProperty("displayName").GetString());
        }

        [Fact]
        public void PluginVersion_MatchesAssemblyVersion()
        {
            using JsonDocument manifest = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "focusrgb-plugin.json")));

            Assert.Equal(
                typeof(SignalRgbPlugin).Assembly.GetName().Version!.ToString(3),
                manifest.RootElement.GetProperty("version").GetString());
        }
    }
}
