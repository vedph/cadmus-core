using System;
using System.Text.RegularExpressions;

namespace Cadmus.Api.Security;

/// <summary>
/// Masks secrets (passwords, keys, tokens, and credentials in connection
/// strings) in configuration values, so that they can be safely logged.
/// </summary>
public static partial class SecretMasker
{
    /// <summary>
    /// The mask replacing secrets.
    /// </summary>
    public const string Mask = "***";

    // fragments of names of settings whose whole value is secret,
    // compared ignoring case and the separators _ - . :
    private static readonly string[] _secretNameParts =
    [
        "PASSWORD", "PASSWD", "PWD", "SECRET", "SECUREKEY", "TOKEN",
        "APIKEY", "PRIVATEKEY", "ACCESSKEY", "CREDENTIAL", "SIGNINGKEY",
        "CLIENTKEY", "AUTHKEY", "ENCRYPTIONKEY"
    ];

    // password=...; or pwd=...; in ADO.NET-like connection strings
    [GeneratedRegex(@"(?<k>\b(?:password|pwd)\s*=\s*)(?:""[^""]*""|'[^']*'|[^;]*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PasswordPairRegex();

    // user:password@ in URIs (e.g. mongodb://user:password@host)
    [GeneratedRegex(@"(?<k>://[^:/@\s]*:)[^@/\s]+@",
        RegexOptions.CultureInvariant)]
    private static partial Regex UriCredentialsRegex();

    /// <summary>
    /// Determines whether the setting or environment variable with the
    /// specified name has a secret value, e.g. <c>JWT__SECUREKEY</c> or
    /// <c>STOCKUSERS__0__PASSWORD</c>.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True if secret.</returns>
    public static bool IsSecretName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        string normalized = name.Replace("_", "").Replace("-", "")
            .Replace(".", "").Replace(":", "");
        foreach (string part in _secretNameParts)
        {
            if (normalized.Contains(part, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Masks the secrets in the specified value: the whole value when
    /// <paramref name="name"/> is a secret name (see <see cref="IsSecretName"/>),
    /// else only the passwords found in it, like in connection strings
    /// (<c>Password=...</c>) or URIs (<c>scheme://user:password@host</c>).
    /// </summary>
    /// <param name="name">The setting or variable name.</param>
    /// <param name="value">The value.</param>
    /// <returns>The masked value.</returns>
    public static string? MaskValue(string? name, string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        if (IsSecretName(name)) return Mask;

        string masked = PasswordPairRegex().Replace(value, "${k}" + Mask);
        return UriCredentialsRegex().Replace(masked, "${k}" + Mask + "@");
    }
}
