using DocumentIntelligence.ServiceDefaults;
using Microsoft.Extensions.Configuration;
using Microsoft.OpenTelemetry;

namespace DocumentIntelligence.UnitTests.ServiceDefaults;

public sealed class TelemetrySettingsTests
{
    private const string ConnectionString = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://example.invalid/";

    [Fact]
    public void Nothing_is_exported_without_a_destination()
    {
        var settings = TelemetrySettings.From(Configuration());

        Assert.Equal(ExportTarget.None, settings.Exporters);
        Assert.False(settings.AzureMonitorEnabled);
    }

    [Fact]
    public void The_standard_connection_string_variable_turns_on_application_insights()
    {
        var settings = TelemetrySettings.From(Configuration(("APPLICATIONINSIGHTS_CONNECTION_STRING", ConnectionString)));

        Assert.Equal(ExportTarget.AzureMonitor, settings.Exporters);
        Assert.Equal(ConnectionString, settings.AzureMonitorConnectionString);
        Assert.Null(settings.ManagedIdentityClientId);
    }

    [Fact]
    public void The_connection_string_can_come_from_the_azure_monitor_section()
    {
        var settings = TelemetrySettings.From(Configuration(
            ("AzureMonitor:ConnectionString", ConnectionString),
            ("AzureMonitor:ManagedIdentityClientId", "11111111-1111-1111-1111-111111111111")));

        Assert.True(settings.AzureMonitorEnabled);
        Assert.Equal("11111111-1111-1111-1111-111111111111", settings.ManagedIdentityClientId);
    }

    [Fact]
    public void A_blank_connection_string_counts_as_not_set()
    {
        var settings = TelemetrySettings.From(Configuration(("APPLICATIONINSIGHTS_CONNECTION_STRING", " ")));

        Assert.Equal(ExportTarget.None, settings.Exporters);
    }

    [Fact]
    public void An_otlp_endpoint_turns_on_otlp_alongside_application_insights()
    {
        var settings = TelemetrySettings.From(Configuration(
            ("APPLICATIONINSIGHTS_CONNECTION_STRING", ConnectionString),
            ("OTEL_EXPORTER_OTLP_ENDPOINT", "http://localhost:4317")));

        Assert.Equal(ExportTarget.AzureMonitor | ExportTarget.Otlp, settings.Exporters);
    }

    [Fact]
    public void Sampling_settings_are_read_with_the_invariant_culture()
    {
        var settings = TelemetrySettings.From(Configuration(
            ("AzureMonitor:TracesPerSecond", "1.5"),
            ("AzureMonitor:SamplingRatio", "0.25")));

        Assert.Equal(1.5, settings.TracesPerSecond);
        Assert.Equal(0.25F, settings.SamplingRatio);
    }

    [Theory]
    [InlineData("AzureMonitor:SamplingRatio", "1.5")]
    [InlineData("AzureMonitor:SamplingRatio", "-0.1")]
    [InlineData("AzureMonitor:TracesPerSecond", "-1")]
    [InlineData("AzureMonitor:TracesPerSecond", "many")]
    public void Invalid_sampling_settings_fail_naming_the_key(string key, string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => TelemetrySettings.From(Configuration((key, value))));

        Assert.Contains(key, error.Message, StringComparison.Ordinal);
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();
}
