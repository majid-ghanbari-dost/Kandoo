using System.Net;
using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class PO31PhoneSessionTests
{
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    [Fact]
    public async Task A_Paired_Phone_Gets_A_New_Session_With_Its_Credential()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kandoo-po31-" + Guid.NewGuid().ToString("N"));
        try
        {
            var storeId = Guid.NewGuid();
            var deviceId = Guid.NewGuid();
            var pairings = new PhonePairingStore(folder);
            pairings.Save(new PhonePairingRecord(
                storeId, deviceId, "http://192.168.1.10:54573", storeId.ToString("D"), "old", "credential", "OPERATOR"));
            var handler = new Answer(HttpStatusCode.OK, "{\"session_token\":\"new\"}");

            var renewed = await PhoneSessionKeeper.RenewAsync(new HttpClient(handler), pairings, folder);

            Assert.True(renewed);
            Assert.Equal($"/v1/stores/{storeId:D}/devices/{deviceId:D}/sessions", handler.Asked!.AbsolutePath);
            Assert.Equal("new", pairings.Load()!.SessionToken);
            Assert.Equal("new", HubConnectionResolver.Resolve(null, folder)!.SessionToken);

            var refused = new Answer(HttpStatusCode.Forbidden, "{}");
            Assert.False(await PhoneSessionKeeper.RenewAsync(new HttpClient(refused), pairings, folder));
            Assert.Equal("new", pairings.Load()!.SessionToken);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
