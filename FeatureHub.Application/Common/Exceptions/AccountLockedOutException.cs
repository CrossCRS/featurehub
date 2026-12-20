using System.Net;

namespace FeatureHub.Application.Common.Exceptions;

public class AccountLockedOutException : AppException
{
    public int RetryAfterSeconds { get; }

    public AccountLockedOutException(int retryAfterSeconds, string message = "Account is temporarily locked. Try again later.")
        : base(message, HttpStatusCode.TooManyRequests)
    {
        RetryAfterSeconds = Math.Max(retryAfterSeconds, 1);
    }
}
