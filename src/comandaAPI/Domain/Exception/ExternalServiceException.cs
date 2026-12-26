using System.Net;


namespace comandaAPI.Domain.Exception;

/// <summary>
/// Failure of an external service. The message is shown to the user, so technical details
/// belong in the log.
/// </summary>
public class ExternalServiceException : System.Exception
{
    /// <summary>Status returned by the service, or null when there was no valid answer.</summary>
    public HttpStatusCode? UpstreamStatusCode { get; }

    public ExternalServiceException(
        string message,
        HttpStatusCode? upstreamStatusCode = null,
        System.Exception? innerException = null)
        : base(message, innerException)
    {
        UpstreamStatusCode = upstreamStatusCode;
    }
}
