
using BankingInsurance.Api.Models;
using Microsoft.Extensions.Options;

namespace BankingInsurance.Api;

public sealed class TwoFactorMethodResolver
{
    private readonly TwoFactorSettings _settings;

    public TwoFactorMethodResolver(IOptions<TwoFactorSettings> options)
    {
        _settings = options.Value;
    }

    public bool IsEnabled => _settings.Enabled;

  public IReadOnlyList<string> GetAllowedMethods()
{
    return (_settings.AllowedMethods ?? new List<string>())
        .Where(m =>
            string.Equals(m, "Email",
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(m, "Authenticator",
                StringComparison.OrdinalIgnoreCase))
        .Select(NormalizeMethod)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}

    public string Resolve(string? requestedMethod = null)
    {
        if (!_settings.Enabled)
            return "Disabled";

        var allowedMethods = GetAllowedMethods();

        if (allowedMethods.Count == 0)
            throw new InvalidOperationException(
                "No valid TwoFactor methods are configured.");

        if (_settings.AllowMethodSelection &&
            !string.IsNullOrWhiteSpace(requestedMethod))
        {
            var requested = NormalizeIfSupported(requestedMethod);

            if (requested == null ||
                !allowedMethods.Contains(
                    requested, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "The selected TwoFactor method is not allowed.");
            }

            return requested;
        }

        var configuredDefault = NormalizeIfSupported(
            _settings.DefaultMethod);

        if (configuredDefault != null &&
            allowedMethods.Contains(
                configuredDefault, StringComparer.OrdinalIgnoreCase))
        {
            return configuredDefault;
        }

        throw new InvalidOperationException(
            "The configured default TwoFactor method is not allowed.");
    }

    private static bool IsSupportedMethod(string? method)
    {
        return string.Equals(method?.Trim(), "Email",
                   StringComparison.OrdinalIgnoreCase)
            || string.Equals(method?.Trim(), "Authenticator",
                   StringComparison.OrdinalIgnoreCase)
            || string.Equals(method?.Trim(), "Google Authenticator",
                   StringComparison.OrdinalIgnoreCase);
    }

    private static string? NormalizeIfSupported(string? method)
    {
        if (string.IsNullOrWhiteSpace(method))
            return null;

        return IsSupportedMethod(method)
            ? NormalizeMethod(method)
            : null;
    }

    private static string NormalizeMethod(string method)
    {
        var value = method.Trim();

        if (string.Equals(value, "Email",
            StringComparison.OrdinalIgnoreCase))
            return "Email";

        if (string.Equals(value, "Authenticator",
            StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "Google Authenticator",
                StringComparison.OrdinalIgnoreCase))
            return "Authenticator";

        throw new InvalidOperationException(
            "Unsupported TwoFactor method.");
    }
}
