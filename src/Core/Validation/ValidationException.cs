namespace RequestsSystem.Core.Validation;

/// <summary>
/// Thrown when input breaks a validation rule. The API turns it into a 400
/// ProblemDetails with one entry per field. Messages must not echo input values.
/// </summary>
public sealed class ValidationException : Exception
{
    public ValidationException()
        : this(new Dictionary<string, string[]>())
    {
    }

    public ValidationException(string message)
        : base(message)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = errors;
    }

    /// <summary>Field name → error messages.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
