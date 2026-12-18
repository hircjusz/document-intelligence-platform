namespace DocumentIntelligence.IntegrationTests.Documents;

/// <summary>
/// Connection strings of the Compose Azurite and Service Bus emulator, from DOCINTEL_TEST_BLOB and
/// DOCINTEL_TEST_SERVICEBUS. Without them the tests that need them are skipped, unless
/// DOCINTEL_REQUIRE_SQL=true (CI), which turns the skip into a failure.
/// </summary>
internal static class LocalStack
{
    public const string BlobVariable = "DOCINTEL_TEST_BLOB";
    public const string ServiceBusVariable = "DOCINTEL_TEST_SERVICEBUS";

    public static string? Blob => Environment.GetEnvironmentVariable(BlobVariable);

    public static string? ServiceBus => Environment.GetEnvironmentVariable(ServiceBusVariable);

    public static void SkipIfUnavailable()
    {
        if (!string.IsNullOrWhiteSpace(Blob) && !string.IsNullOrWhiteSpace(ServiceBus))
        {
            return;
        }

        if (string.Equals(Environment.GetEnvironmentVariable(Persistence.SqlServerDatabase.RequireVariable), "true", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Fail($"{Persistence.SqlServerDatabase.RequireVariable}=true but {BlobVariable} or {ServiceBusVariable} is not set.");
        }

        Assert.Skip($"Set {BlobVariable} and {ServiceBusVariable} to run tests against the local stack (see CLAUDE.md).");
    }
}
