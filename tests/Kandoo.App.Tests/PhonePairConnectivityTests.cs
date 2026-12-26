using System.Net;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class PhonePairConnectivityTests
{
    [Fact]
    public async Task Pairing_Valid_Code_Is_Normalized_And_Persisted()
    {
        using var folder = new TestFolder();
        var store = new PhonePairingStore(folder.Path);
        var expected = Pairing("store-key");
        var transport = new FakePairingTransport { Result = expected };

        var result = await new PhonePairingFlow(transport, store).PairAsync("ab12-cd34-ef56");

        Assert.Equal("AB12CD34EF56", transport.LastCode);
        Assert.Equal(expected, result);
        Assert.Equal(expected, store.Load());
    }

    [Fact]
    public async Task Real_Typed_Code_Resolver_Reports_The_Missing_Hub_Lookup_Capability()
    {
        var error = await Assert.ThrowsAsync<PhonePairingException>(() =>
            new HubDisplayCodeGrantResolver().ResolveAsync("AB12CD34EF56"));
        Assert.Equal(PairingFailureKind.CapabilityMissing, error.Kind);
        Assert.Contains("امکان پیدا کردن کد جفت‌سازی", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pairing_Wrong_Short_Code_Is_Rejected_Before_Transport()
    {
        using var folder = new TestFolder();
        var transport = new FakePairingTransport();
        var error = await Assert.ThrowsAsync<PhonePairingException>(() =>
            new PhonePairingFlow(transport, new PhonePairingStore(folder.Path)).PairAsync("bad!"));
        Assert.Equal(PairingFailureKind.InvalidCode, error.Kind);
        Assert.Null(transport.LastCode);
    }

    [Theory]
    [InlineData(PairingFailureKind.Expired)]
    [InlineData(PairingFailureKind.Reused)]
    public async Task Pairing_Expired_And_Reused_Grants_Are_Reported(PairingFailureKind kind)
    {
        using var folder = new TestFolder();
        var transport = new FakePairingTransport
        {
            Error = new PhonePairingException(kind, kind.ToString())
        };
        var error = await Assert.ThrowsAsync<PhonePairingException>(() =>
            new PhonePairingFlow(transport, new PhonePairingStore(folder.Path)).PairAsync("AB12CD34EF56"));
        Assert.Equal(kind, error.Kind);
    }

    [Fact]
    public async Task Address_Change_Rediscovery_Finds_Stable_Store_And_Updates_Pairing()
    {
        using var folder = new TestFolder();
        var pairingStore = new PhonePairingStore(folder.Path);
        pairingStore.Save(Pairing("stable-store", "http://192.168.1.10:54573"));
        var moved = new Uri("http://192.168.1.42:54573");
        var discovery = new FakeDiscovery(moved);
        var handler = new SequenceHandler(
            _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            request => request.Method == HttpMethod.Get
                ? new HttpResponseMessage(HttpStatusCode.OK)
                : new HttpResponseMessage(HttpStatusCode.Accepted));
        using var client = new HttpClient(handler);
        var transport = new LocalHubSyncTransport(client, discovery, pairingStore);

        using var response = await transport.SendAsync(Operation());

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, discovery.Calls);
        Assert.Equal("stable-store", discovery.LastIdentity);
        Assert.Equal(moved.AbsoluteUri.TrimEnd('/'), pairingStore.Load()!.HubEndpoint);
        Assert.Contains("192.168.1.42", handler.RequestUris.Last()!.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Outbox_Keeps_Operation_And_Shows_Pending_When_Hub_Is_Unreachable()
    {
        using var folder = new TestFolder();
        var outbox = new PhoneOperationOutbox(folder.Path);
        await outbox.EnqueueAsync(Operation());

        await outbox.FlushAsync(new UnreachableTransport());

        var entries = await outbox.LoadAsync();
        var entry = Assert.Single(entries);
        Assert.Equal("op-1", entry.Operation.OperationId);
        Assert.Equal("در انتظار همگام‌سازی", entry.Status);
    }

    [Fact]
    public async Task Conflict_Uses_The_Hub_Wins_Message_And_Retains_Operation()
    {
        using var folder = new TestFolder();
        var outbox = new PhoneOperationOutbox(folder.Path);
        await outbox.EnqueueAsync(Operation());
        await outbox.FlushAsync(new ConflictTransport());
        var entry = Assert.Single(await outbox.LoadAsync());
        Assert.Equal("کالا تغییر کرده، دوباره بررسی کنید", entry.Status);
        Assert.Equal("op-1", entry.Operation.OperationId);
    }

    // CS1998 fix (PM 2026-12-20, PR #177): nothing is awaited here, so the method is synchronous.
    [Fact]
    public void Offline_Draft_Has_No_Issue_Number_And_Explains_Not_Issued_State()
    {
        using var folder = new TestFolder();
        var draft = new PhoneDraftStore(folder.Path).Save("draft-1", "{\"items\":[]}");
        Assert.Equal("فاکتور هنوز صادر نشده", draft.Status);
        Assert.DoesNotContain("invoice_number", draft.JsonBody, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(draft, Assert.Single(new PhoneDraftStore(folder.Path).Load()));
    }

    // PM 2026-12-20: source files may be checked out with CRLF on the Windows runner, so the
    // multi-line pin is made line-ending independent (as the other source-pinned tests do).
    [Fact]
    public void Android_Start_Routes_To_Role_Selection_And_Not_The_Windows_Setup_Wizard()
    {
        var repository = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/App.xaml.cs");
        var app = File.ReadAllText(repository).Replace("\r\n", "\n");
        var roleStart = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/RoleStartPages.cs")).Replace("\r\n", "\n");
        Assert.Contains("#if WINDOWS", app, StringComparison.Ordinal);
        Assert.Contains("profile is null\n                    ? new RoleSelectionPage(profiles)", app, StringComparison.Ordinal);
        Assert.Contains("new PhonePairingStore(FileSystem.AppDataDirectory).Load() is null", roleStart, StringComparison.Ordinal);
        Assert.Contains("return new PhonePairPage(profiles);", roleStart, StringComparison.Ordinal);
    }

    private static StoreSyncOperation Operation() =>
        new("op-1", "/v1/stores/11111111-1111-1111-1111-111111111111/products", "{\"operation_id\":\"op-1\"}", DateTimeOffset.UtcNow);

    private static PhonePairingRecord Pairing(string identity, string endpoint = "http://192.168.1.10:54573") =>
        new(Guid.Parse("11111111-1111-1111-1111-111111111111"), Guid.Parse("22222222-2222-2222-2222-222222222222"),
            endpoint, identity, "session", "credential", "SELLER");

    private sealed class FakePairingTransport : IPhonePairingTransport
    {
        public PhonePairingRecord Result { get; set; } = Pairing("identity");
        public PhonePairingException? Error { get; init; }
        public string? LastCode { get; private set; }
        public Task<PhonePairingRecord> PairAsync(string shortCode, CancellationToken cancellationToken = default)
        {
            LastCode = shortCode;
            return Error is null ? Task.FromResult(Result) : Task.FromException<PhonePairingRecord>(Error);
        }
    }

    private sealed class FakeDiscovery(Uri result) : IHubEndpointDiscovery
    {
        public int Calls { get; private set; }
        public string? LastIdentity { get; private set; }
        public Task<Uri?> FindStoreAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastIdentity = pairing.StableHubIdentity;
            return Task.FromResult<Uri?>(result);
        }
    }

    private sealed class ConflictTransport : IStoreSyncTransport
    {
        public Task<HttpResponseMessage> SendAsync(StoreSyncOperation operation, CancellationToken cancellationToken = default) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
        public Task<Uri?> RediscoverAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default) =>
            Task.FromResult<Uri?>(null);
    }

    private sealed class UnreachableTransport : IStoreSyncTransport
    {
        public Task<HttpResponseMessage> SendAsync(StoreSyncOperation operation, CancellationToken cancellationToken = default) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("offline"));
        public Task<Uri?> RediscoverAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default) =>
            Task.FromResult<Uri?>(null);
    }

    private sealed class SequenceHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        private int _index;
        public List<Uri?> RequestUris { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri);
            var responder = responses[Math.Min(_index++, responses.Length - 1)];
            return Task.FromResult(responder(request));
        }
    }

    private sealed class TestFolder : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kandoo-phone-pair-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { try { Directory.Delete(Path, recursive: true); } catch (IOException) { } }
    }
}
