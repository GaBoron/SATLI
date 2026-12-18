using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public static class NetworkErrorMessage
{
    public static bool IsNetworkError(Exception exception) =>
        Find<HttpRequestException>(exception) is not null
        || Find<SocketException>(exception) is not null
        || Find<TimeoutException>(exception) is not null
        || Find<AuthenticationException>(exception) is not null
        || exception is OperationCanceledException;

    public static string Describe(Exception exception, string operation)
    {
        if (exception is OperationCanceledException)
        {
            return UiText.Format("NetworkOperationCancelled", operation);
        }

        var request = Find<HttpRequestException>(exception);
        if (request?.StatusCode is { } status)
        {
            return status switch
            {
                HttpStatusCode.ProxyAuthenticationRequired =>
                    UiText.Format("NetworkProxyAuthRequired", operation),
                HttpStatusCode.Unauthorized =>
                    UiText.Format("NetworkServerAuthRejected", operation),
                HttpStatusCode.Forbidden =>
                    UiText.Format("NetworkForbidden", operation),
                HttpStatusCode.NotFound =>
                    UiText.Format("NetworkResourceMissing", operation),
                HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout =>
                    UiText.Format("NetworkServerTimeout", operation),
                HttpStatusCode.TooManyRequests =>
                    UiText.Format("NetworkRateLimited", operation),
                >= HttpStatusCode.InternalServerError =>
                    UiText.Format("NetworkServiceUnavailable", operation),
                _ =>
                    UiText.Format("NetworkUnexpectedHttpStatus", operation, (int)status),
            };
        }

        var socket = Find<SocketException>(exception);
        if (socket is not null)
        {
            return socket.SocketErrorCode switch
            {
                SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData =>
                    UiText.Format("NetworkAddressResolutionFailed", operation),
                SocketError.ConnectionRefused =>
                    UiText.Format("NetworkConnectionRefused", operation),
                SocketError.NetworkUnreachable or SocketError.HostUnreachable =>
                    UiText.Format("NetworkServerUnreachable", operation),
                SocketError.TimedOut =>
                    UiText.Format("NetworkConnectTimeout", operation),
                SocketError.ConnectionReset or SocketError.ConnectionAborted =>
                    UiText.Format("NetworkConnectionLost", operation),
                _ =>
                    UiText.Format("NetworkConnectFailed", operation),
            };
        }

        if (Find<AuthenticationException>(exception) is not null)
        {
            return UiText.Format("NetworkTlsFailed", operation);
        }
        if (Find<TimeoutException>(exception) is not null
            || exception is TaskCanceledException)
        {
            return UiText.Format("NetworkResponseTimeout", operation);
        }
        return UiText.Format("NetworkFailed", operation);
    }

    private static T? Find<T>(Exception exception) where T : Exception
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is T match)
            {
                return match;
            }
        }
        return null;
    }
}
