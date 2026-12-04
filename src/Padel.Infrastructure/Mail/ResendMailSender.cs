using System.Net.Http.Headers;
using System.Net.Http.Json;
using Padel.Application;

namespace Padel.Infrastructure.Mail;

public sealed class ResendOptions
{
    public const string Section = "Mail";

    public string ApiKey { get; set; } = string.Empty;

    /// <summary>A sender address on a domain verified at Resend.</summary>
    public string From { get; set; } = string.Empty;
}

/// <summary>Production sender, over Resend's HTTP API.</summary>
public sealed class ResendMailSender(HttpClient http, Microsoft.Extensions.Options.IOptions<ResendOptions> options) : IMailSender
{
    public async Task SendAsync(MailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new { from = options.Value.From, to = new[] { message.ToEmail }, subject = message.Subject, text = message.Body }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            // The status is enough to diagnose; the body could echo the address.
            throw new HttpRequestException($"Resend answered {(int)response.StatusCode}.");
        }
    }
}
