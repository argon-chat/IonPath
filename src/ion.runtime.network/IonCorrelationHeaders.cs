namespace ion.runtime.network;

public static class IonCorrelationHeaders
{
    public const string SessionId = "X-Ion-Session-Id";
    public const string CorrelationId = "X-Ion-Correlation-Id";

    /// <summary>
    /// The ID, or null when it cannot be echoed: Kestrel accepts non-ASCII in a request header but
    /// throws when it is written to a response header.
    /// </summary>
    internal static string? Usable(string? id) => id is not null && id.All(c => c is >= ' ' and <= '~') ? id : null;
}
