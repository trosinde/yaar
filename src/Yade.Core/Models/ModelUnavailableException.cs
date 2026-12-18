namespace Yade.Core.Models;

/// <summary>The model could not be asked: the endpoint answered with an error status, or the model source failed
/// (change fix-gym-transport-errors). Unlike a wrong or invalid answer it says nothing about the rule.</summary>
public sealed class ModelUnavailableException : InvalidOperationException
{
    public ModelUnavailableException()
    {
    }

    public ModelUnavailableException(string message)
        : base(message)
    {
    }

    public ModelUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ModelUnavailableException(string message, bool transient, int? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        Transient = transient;
        StatusCode = statusCode;
    }

    /// <summary>Trying again may help (time-out, too many requests, server error, connection lost).</summary>
    public bool Transient { get; }

    /// <summary>HTTP status of the endpoint's answer, if there was one.</summary>
    public int? StatusCode { get; }

    /// <summary>408, 429 and 5xx are worth a retry; other statuses (wrong key, unknown model, bad request) are not.</summary>
    public static bool IsTransient(int statusCode) => statusCode is 408 or 429 or >= 500;
}
