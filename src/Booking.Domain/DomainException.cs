namespace Booking.Domain;

public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
}

/// <summary>An expected business failure. The API turns it into a ProblemDetails response.</summary>
public sealed class DomainException(ErrorKind kind, string code, string message) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;

    /// <summary>Stable machine-readable code, so that clients don't have to parse the message.</summary>
    public string Code { get; } = code;
}
