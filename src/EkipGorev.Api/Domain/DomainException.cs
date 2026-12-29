namespace EkipGorev.Api.Domain;

public enum ErrorKind
{
    Invalid,
    Forbidden,
    NotFound,
    Conflict
}

/// <summary>
/// Reddedilen bir işlemi anlatır. HTTP durum koduna çevirme işi API katmanındadır.
/// </summary>
public class DomainException(ErrorKind kind, string code, string message) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;
    public string Code { get; } = code;
}
