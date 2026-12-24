using Polly.Timeout;

namespace ConsoleWebScraper.Services;

internal static class HttpFailure
{
    /// <summary>
    /// True for what a site or a network can cause. A cancellation counts as a timeout,
    /// so check first whether the user asked for it.
    /// </summary>
    public static bool IsExpected(Exception exception) =>
        exception is HttpRequestException or IOException or InvalidDataException
            or TimeoutRejectedException or OperationCanceledException;

    public static string Describe(Exception exception) =>
        exception is TimeoutRejectedException or OperationCanceledException ? "timed out" : exception.Message;
}
