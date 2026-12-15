using Xunit;

namespace Cadmus.Api.Security.Test;

public sealed class SecretMaskerTest
{
    [Theory]
    [InlineData("JWT__SECUREKEY")]
    [InlineData("Jwt:SecureKey")]
    [InlineData("STOCKUSERS__0__PASSWORD")]
    [InlineData("MAILER__PASSWORD")]
    [InlineData("ASPNETCORE_Kestrel__Certificates__Default__Password")]
    [InlineData("SOME_API_KEY")]
    [InlineData("GITHUB_TOKEN")]
    [InlineData("CLIENT_SECRET")]
    public void IsSecretName_Secret_True(string name)
    {
        Assert.True(SecretMasker.IsSecretName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ASPNETCORE_URLS")]
    [InlineData("CONNECTIONSTRINGS__DEFAULT")]
    [InlineData("ALLOWEDORIGINS__0")]
    [InlineData("SEED__DELAY")]
    public void IsSecretName_NotSecret_False(string? name)
    {
        Assert.False(SecretMasker.IsSecretName(name));
    }

    [Fact]
    public void MaskValue_SecretName_WholeValueMasked()
    {
        Assert.Equal(SecretMasker.Mask,
            SecretMasker.MaskValue("JWT__SECUREKEY", "abc"));
    }

    [Fact]
    public void MaskValue_Empty_Unchanged()
    {
        Assert.Equal("", SecretMasker.MaskValue("JWT__SECUREKEY", ""));
        Assert.Null(SecretMasker.MaskValue("JWT__SECUREKEY", null));
    }

    [Fact]
    public void MaskValue_ConnectionString_PasswordMasked()
    {
        string? masked = SecretMasker.MaskValue("CONNECTIONSTRINGS__AUTH",
            "Server=db;Database={0};User Id=postgres;Password=s3cr3t;" +
            "Include Error Detail=True");

        Assert.Equal("Server=db;Database={0};User Id=postgres;Password=***;" +
            "Include Error Detail=True", masked);
    }

    [Fact]
    public void MaskValue_ConnectionStringPwdLast_PasswordMasked()
    {
        Assert.Equal("Host=db;pwd=***",
            SecretMasker.MaskValue("CS", "Host=db;pwd=x"));
    }

    [Fact]
    public void MaskValue_UriWithCredentials_PasswordMasked()
    {
        Assert.Equal("mongodb://admin:***@mongo:27017/{0}",
            SecretMasker.MaskValue("CONNECTIONSTRINGS__DEFAULT",
                "mongodb://admin:p4ss@mongo:27017/{0}"));
    }

    [Fact]
    public void MaskValue_NoSecret_Unchanged()
    {
        Assert.Equal("mongodb://mongo:27017/{0}",
            SecretMasker.MaskValue("CONNECTIONSTRINGS__DEFAULT",
                "mongodb://mongo:27017/{0}"));
        Assert.Equal("http://+:8080",
            SecretMasker.MaskValue("ASPNETCORE_URLS", "http://+:8080"));
    }
}
