using EfDiagMcp.Formatting;

namespace EfDiagMcp.Tests;

public sealed class SecretRedactorTests
{
    [Theory]
    [InlineData(
        "Server=localhost;Database=AppDb;User Id=sa;Password=MySecret!123;Encrypt=False;",
        "MySecret!123",
        "Password=" + SecretRedactor.RedactedPlaceholder)]
    [InlineData(
        "Host=db.example.com;Port=5432;Database=app;Username=postgres;Pwd=pg_pass_99;",
        "pg_pass_99",
        "Pwd=" + SecretRedactor.RedactedPlaceholder)]
    [InlineData(
        "DefaultEndpointsProtocol=https;AccountName=prod;AccountKey=abcDEF123==;EndpointSuffix=core.windows.net",
        "abcDEF123==",
        "AccountKey=" + SecretRedactor.RedactedPlaceholder)]
    [InlineData(
        "Endpoint=sb://demo.servicebus.windows.net/;SharedAccessKey=TopSecretKey==",
        "TopSecretKey==",
        "SharedAccessKey=" + SecretRedactor.RedactedPlaceholder)]
    public void Redact_MasksConnectionStringSecrets(string input, string secret, string expectedFragment)
    {
        var redacted = SecretRedactor.Redact(input);

        Assert.DoesNotContain(secret, redacted);
        Assert.Contains(expectedFragment, redacted);
    }

    [Fact]
    public void Redact_MasksUriCredentials()
    {
        const string input = "Failed connecting to postgres://admin:s3cr3tPass@db.internal:5432/prod";

        var redacted = SecretRedactor.Redact(input);

        Assert.DoesNotContain("s3cr3tPass", redacted);
        Assert.Contains($"postgres://admin:{SecretRedactor.RedactedPlaceholder}@db.internal:5432/prod", redacted);
    }

    [Fact]
    public void Redact_MasksBearerTokens()
    {
        const string input = "Request failed with Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.payload.sig";

        var redacted = SecretRedactor.Redact(input);

        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", redacted);
        Assert.Contains($"Authorization: Bearer {SecretRedactor.RedactedPlaceholder}", redacted);
    }

    [Fact]
    public void Redact_MasksJsonSecretProperties()
    {
        const string input = """{"apiKey":"sk-live-12345","clientSecret":"top-secret","name":"orders"}""";

        var redacted = SecretRedactor.Redact(input);

        Assert.DoesNotContain("sk-live-12345", redacted);
        Assert.DoesNotContain("top-secret", redacted);
        Assert.Contains($"\"apiKey\":\"{SecretRedactor.RedactedPlaceholder}\"", redacted);
        Assert.Contains($"\"clientSecret\":\"{SecretRedactor.RedactedPlaceholder}\"", redacted);
        Assert.Contains("\"name\":\"orders\"", redacted);
    }

    [Fact]
    public void Redact_PreservesNonSensitiveFields()
    {
        const string input = "Server=localhost;Database=Orders;Trusted_Connection=True;";

        var redacted = SecretRedactor.Redact(input);

        Assert.Equal(input, redacted);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Redact_HandlesNullOrEmpty(string? input)
    {
        Assert.Equal(string.Empty, SecretRedactor.Redact(input));
    }
}
