using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Mavio.Flow.Application;

namespace Mavio.Flow.Infrastructure;

public sealed class CustomerEmail(HttpClient http, string from, string apiKey, Action<string> logFailure) : ICustomerEmail
{
    public async Task<bool> Send(string to, string subject, string message, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new { from, to = new[] { to }, subject, text = message });
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) return true;
            logFailure($"Email provider returned status {(int)response.StatusCode}.");
        }
        catch (HttpRequestException)
        {
            logFailure("Email provider connection failed.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logFailure("Email provider request timed out.");
        }
        return false;
    }
}

public sealed class PickupCustomerEmail(string directory) : ICustomerEmail
{
    public async Task<bool> Send(string to, string subject, string message, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(new { to, subject, message }), ct);
        return true;
    }
}
