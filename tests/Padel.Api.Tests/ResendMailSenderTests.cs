using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Padel.Application;
using Padel.Infrastructure.Mail;

namespace Padel.Api.Tests;

public class ResendMailSenderTests
{
    private sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent("{\"message\":\"to lucia@example.com is invalid\"}") };
        }
    }

    private static ResendMailSender Sender(Handler handler) =>
        new(new HttpClient(handler), Options.Create(new ResendOptions { ApiKey = "re_test_key", From = "Club <club@example.com>" }));

    [Fact]
    public async Task Posts_the_mail_to_Resend_with_the_key_as_a_bearer_token()
    {
        using var handler = new Handler(HttpStatusCode.OK);

        await Sender(handler).SendAsync(new MailMessage("lucia@example.com", "Lucia", "Hello", "Body text"));

        Assert.Equal("https://api.resend.com/emails", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer re_test_key", handler.Request.Headers.Authorization!.ToString());
        var json = JsonDocument.Parse(handler.Body!).RootElement;
        Assert.Equal("Club <club@example.com>", json.GetProperty("from").GetString());
        Assert.Equal("lucia@example.com", json.GetProperty("to")[0].GetString());
        Assert.Equal("Hello", json.GetProperty("subject").GetString());
        Assert.Equal("Body text", json.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Throws_on_failure_without_repeating_the_response_body()
    {
        using var handler = new Handler(HttpStatusCode.UnprocessableEntity);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => Sender(handler).SendAsync(new MailMessage("lucia@example.com", "Lucia", "Hi", "x")));

        Assert.Contains("422", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("lucia", error.Message, StringComparison.Ordinal);
    }
}
