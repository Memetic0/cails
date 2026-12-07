using System.Net.Http;
using Cails.Cli.Processes;

namespace Cails.Cli.Dev;

/// <summary>
/// Polls a frontend dev server URL until it begins answering HTTP requests or fails fast if the server exits.
/// </summary>
public static class DevServerReadinessProbe
{
    /// <summary>Waits until <paramref name="url"/> responds to HTTP requests or throws on process exit/timeout.</summary>
    public static async Task WaitUntilReadyAsync(
        Uri url,
        SupervisedProcessHandle serverProcess,
        TimeSpan timeout,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(serverProcess);

        using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(500) };
        var deadline = DateTimeOffset.UtcNow + timeout;

        while (DateTimeOffset.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();

            if (serverProcess.HasExited)
            {
                throw new InvalidOperationException(
                    $"Frontend dev server exited prematurely before listening on '{url}'. Output:{Environment.NewLine}{serverProcess.GetRecentOutput()}");
            }

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                if ((int)resp.StatusCode < 500)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
            }

            await Task.Delay(40, ct).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"Timed out after {timeout.TotalSeconds:F1}s waiting for frontend dev server at '{url}'. Output:{Environment.NewLine}{serverProcess.GetRecentOutput()}");
    }
}
