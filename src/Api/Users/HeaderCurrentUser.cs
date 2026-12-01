using System.Globalization;
using System.Text;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Api.Users;

/// <summary>
/// Reads the acting user from the X-User-Name header. Header values cannot carry Hebrew,
/// so clients send the name percent-encoded as UTF-8 (Q25), e.g. encodeURIComponent(name).
/// Read only when a write endpoint asks for it; GET endpoints never need the header.
/// </summary>
internal sealed class HeaderCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string HeaderName = "X-User-Name";

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public string Name
    {
        get
        {
            var raw = accessor.HttpContext?.Request.Headers[HeaderName].ToString();
            if (string.IsNullOrWhiteSpace(raw))
            {
                throw Invalid("Required: your name, percent-encoded as UTF-8.");
            }

            var name = TryDecode(raw)?.Trim();
            if (name is null || name.Any(char.IsControl))
            {
                throw Invalid("Must be percent-encoded UTF-8 without control characters.");
            }

            if (name.Length is 0 or > StatusChangeService.ChangedByMaxLength)
            {
                throw Invalid($"Must be 1 to {StatusChangeService.ChangedByMaxLength} characters.");
            }

            return name;
        }
    }

    /// <summary>
    /// Strict percent-decoding: every %XX becomes a byte, other characters must be printable
    /// ASCII, and the bytes must be valid UTF-8. Returns null otherwise. (Uri.UnescapeDataString
    /// would silently keep invalid sequences such as %FF as literal text.)
    /// </summary>
    private static string? TryDecode(string raw)
    {
        var bytes = new List<byte>(raw.Length);
        for (var i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (c == '%')
            {
                if (i + 2 >= raw.Length ||
                    !byte.TryParse(raw.AsSpan(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
                {
                    return null;
                }

                bytes.Add(value);
                i += 2;
            }
            else if (c is >= ' ' and <= '~')
            {
                bytes.Add((byte)c);
            }
            else
            {
                return null;
            }
        }

        try
        {
            return StrictUtf8.GetString(bytes.ToArray());
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static ValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { [HeaderName] = [message] });
}
