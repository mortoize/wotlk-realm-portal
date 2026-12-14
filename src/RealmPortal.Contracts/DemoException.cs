namespace RealmPortal.Contracts;

/// <summary>A bounded, user-facing dummy API rejection, shared by the client and simulator.</summary>
public sealed class DemoException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
