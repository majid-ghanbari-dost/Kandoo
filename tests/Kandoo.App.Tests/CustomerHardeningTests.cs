using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// ANY-AGENT test hardening for the customer-mode code read while integrating
/// (backlog «Test hardening: add tests for the code you read while integrating»):
/// pins the P-31 result/status semantics the session-expiry routing depends on,
/// the board date formats incl. Tehran-offset inputs, and the seen-invoices store.
/// All data is synthetic (C-92 fictional demo numbers only).
/// </summary>
public sealed class CustomerHardeningTests
{
    // The session-expiry routing (backlog item 2) checks result.Status for
    // UNAUTHENTICATED/REVOKED. On HTTP errors that still deserialize, Status comes
    // from the BODY envelope (the contract's source of truth) — pin that rule.
    [Fact]
    public void C97_ApiResult_Status_Is_Read_From_Body_Envelope_Even_On_Http_Error()
    {
        var ok = CustomerApiResult<string>.Ok(
            200, "x", "{\"status\": \"OTP_SENT\", \"challenge_id\": \"c1\"}");
        Assert.True(ok.IsSuccess);
        Assert.Equal(CustomerApiStatus.OtpSent, ok.Status);

        var expired = CustomerApiResult<string>.Ok(
            401, "x", "{\"status\": \"REVOKED\", \"error\": \"gone\"}");
        Assert.False(expired.IsSuccess);
        Assert.Equal(CustomerApiStatus.Revoked, expired.Status);

        var unauthenticated = CustomerApiResult<string>.Ok(
            401, "x", "{\"status\": \"UNAUTHENTICATED\"}");
        Assert.Equal(CustomerApiStatus.Unauthenticated, unauthenticated.Status);
    }

    // When no body status exists, the HTTP code maps 401/404/429 per contract and
    // everything else stays empty — never a guessed status.
    [Theory]
    [InlineData(401, CustomerApiStatus.Unauthenticated)]
    [InlineData(404, CustomerApiStatus.NotFound)]
    [InlineData(429, CustomerApiStatus.RateLimited)]
    [InlineData(503, "")]
    public void C97_ApiResult_Failure_Falls_Back_To_Http_Status_Mapping(int httpStatus, string expected)
    {
        var result = CustomerApiResult<string>.Failure(httpStatus, status: null, rawBody: string.Empty);
        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Status);
        Assert.Null(result.Value);
    }

    // Board date formats: card «۲۹ آبان ۱۴۰۵», detail «۱۴۰۵/۰۸/۲۹ — ۱۴:۳۵». The same
    // instant written with a Z suffix or a +03:30 offset must render identically.
    [Theory]
    [InlineData("2026-11-20T11:05:00Z")]
    [InlineData("2026-11-20T14:35:00+03:30")]
    [InlineData("2026-11-20T14:35:00.0000000+03:30")]
    public void C97_CustomerDates_Pins_Board_Formats_And_Tehran_Offsets(string issuedAt)
    {
        Assert.Equal("۲۹ آبان ۱۴۰۵", CustomerDates.FormatCardDate(issuedAt));
        Assert.Equal("۱۴۰۵/۰۸/۲۹ — ۱۴:۳۵", CustomerDates.FormatDetailDateTime(issuedAt));
    }

    // Honesty policy: unrecorded or unparseable timestamps become null (a data gap),
    // never a guessed date.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-date")]
    [InlineData("2026-13-99T99:99:99Z")]
    public void C97_CustomerDates_Unrecorded_Returns_Null_Not_A_Guess(string? issuedAt)
    {
        Assert.Null(CustomerDates.FormatCardDate(issuedAt));
        Assert.Null(CustomerDates.FormatDetailDateTime(issuedAt));
    }

    // The pages route by IsSuccess/Value; a 2xx with an empty or unparseable body
    // must be an explicit failure (Value null), never a silent success.
    [Fact]
    public void C97_ApiResult_Requires_A_Value_For_Success()
    {
        Assert.False(CustomerApiResult<string>.Failure(200, status: null, rawBody: "{oops").IsSuccess);
        Assert.False(CustomerApiResult<string>.Failure(204, status: null, rawBody: string.Empty).IsSuccess);
        Assert.True(CustomerApiResult<string>.Ok(200, "v", "{}").IsSuccess);
    }

    // Mid-demo the phone may hit a proxy/captive portal instead of the API. Garbage
    // bodies must fail explicitly and keep the raw body for the error copy — never
    // crash the customer app or invent a status.
    [Theory]
    [InlineData("{not-json", 200, "")]
    [InlineData("<html><body>502 Bad Gateway</body></html>", 502, "")]
    [InlineData("", 200, "")]
    public async Task C97_ApiClient_Garbage_Bodies_Fail_Explicitly_Not_A_Crash(
        string body, int httpStatus, string expectedStatus)
    {
        using var client = new CustomerApiClient(
            "http://127.0.0.1:9", CustomerDeviceId.New(), new FixedResponseHandler(httpStatus, body));
        var result = await client.ListInvoicesAsync("session-token");
        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(httpStatus, result.HttpStatus);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(body, result.RawBody);
    }

    private sealed class FixedResponseHandler : HttpMessageHandler
    {
        private readonly int _status;
        private readonly string _body;

        public FixedResponseHandler(int status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage((System.Net.HttpStatusCode)_status)
            {
                Content = new StringContent(_body),
            };
            return Task.FromResult(response);
        }
    }

    // The «فاکتور جدید» badge depends on this store: round-trip, idempotent marks,
    // and a corrupt file must degrade to an empty set instead of throwing.
    [Fact]
    public void C97_SeenInvoicesStore_Roundtrip_Idempotent_And_Corruption_Safe()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"kandoo-c97-hardening-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var store = new CustomerSeenInvoicesStore(dir);
            Assert.Empty(store.Load());

            store.MarkSeen("inv-1");
            store.MarkSeen("inv-2");
            store.MarkSeen("inv-1");
            var reloaded = new CustomerSeenInvoicesStore(dir).Load();
            Assert.Equal(2, reloaded.Count);
            Assert.Contains("inv-1", reloaded);
            Assert.Contains("inv-2", reloaded);

            File.WriteAllText(Path.Combine(dir, CustomerSeenInvoicesStore.FileName), "{corrupt");
            Assert.Empty(new CustomerSeenInvoicesStore(dir).Load());
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
