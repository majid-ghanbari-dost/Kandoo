using System.Linq;
using System.Net.Http;
using System.Text.Json;
using Kandoo.Capture;
using Kandoo.Core;
using Kandoo.Hub;
using Microsoft.OpenApi.Models;

// WebApplication uses the standard appsettings.json + environment-variable
// configuration chain. The executable remains an ordinary console process,
// so a Windows-service adapter can host the same application later.

// First-run provisioning (the installed launcher calls this before starting the host). Checked
// before any host or configuration work so it cannot be affected by a missing/broken appsettings.
// Set the exit code and stop: a top-level `return <value>` is not a statement form the compiler
// accepts here, and the launcher depends on a non-zero code for a refused data folder.
if (KandooDataProvisioner.IsProvisioningRequest(args))
{
    Environment.ExitCode = KandooDataProvisioner.Run(args, Console.Out, Console.Error);
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    options.SerializerOptions.PropertyNameCaseInsensitive = false;
});
// Swashbuckle 6 prefers MVC JSON options when both option types are registered.
// Keep generated schema property names identical to the actual snake_case wire contract.
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = false;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Kandoo Hub API", Version = "v1" });
});
var sqliteConnection = builder.Configuration.GetConnectionString("HubSqlite")
    ?? "Data Source=kandoo-hub.db;Pooling=False";
// C-98 / DoD-A point 3: where the demo SMS outbox lives. Default is the same path the Windows
// app reads (SettingsPage.xaml.cs): %LOCALAPPDATA%\outbox\demo-sms.log. Override with
// Hub__Demo__OutboxDirectory; empty string disables the demo SMS entirely.
var demoSmsOutboxDirectory = builder.Configuration["Hub:Demo:OutboxDirectory"];
if (demoSmsOutboxDirectory is null)
{
    demoSmsOutboxDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "outbox");
}

var hubStore = new SqliteHubStore(
    sqliteConnection,
    demoSmsOutboxDirectory: demoSmsOutboxDirectory,
    demoStoreName: builder.Configuration["Hub:Demo:StoreName"]);
builder.Services.AddSingleton<IHubStore>(hubStore);
builder.Services.AddSingleton<SqliteHubStore>(hubStore);
builder.Services.AddSingleton<IHubAccessStore>(hubStore);
// The store also owns the outbox, so it is the replication source. It was never registered under
// this interface, which is why nothing could drive replication from DI before.
builder.Services.AddSingleton<IHubReplicationSource>(hubStore);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<HubStatsService>();
builder.Services.AddSingleton<IClock, SystemHubClock>();
builder.Services.AddSingleton<ICloudVersionClient>(sp =>
{
    var cloudUrl = builder.Configuration["Hub:CloudUrl"];
    if (string.IsNullOrEmpty(cloudUrl))
    {
        return new CloudVersionClient(new HttpClient(), string.Empty);
    }
    return new CloudVersionClient(new HttpClient { BaseAddress = new Uri(cloudUrl.TrimEnd('/')) }, cloudUrl);
});
builder.Services.AddSingleton<HubReplicationOptions>(sp =>
{
    var cloudUrl = builder.Configuration["Hub:CloudUrl"];
    var v11Enabled = false;
    if (!string.IsNullOrEmpty(cloudUrl))
    {
        try
        {
            using var client = new HttpClient();
            var response = client.GetAsync($"{cloudUrl.TrimEnd('/')}/health").GetAwaiter().GetResult();
            if (response.IsSuccessStatusCode)
            {
                var content = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                using var document = JsonDocument.Parse(content);
                if (document.RootElement.TryGetProperty("protocol_version", out var version)
                    && version.GetString() == "1.1")
                {
                    v11Enabled = true;
                }
            }
        }
        catch
        {
            // Fail-closed: if Cloud is not reachable, v1.1 remains disabled.
        }
    }
    return new HubReplicationOptions { PayloadV11Enabled = v11Enabled };
});
builder.Services.AddSingleton<HubOperationService>();
builder.Services.AddSingleton(new HubProductCatalogService(hubStore));
builder.Services.AddSingleton<IHubInvoicePrintAdapter, DisabledHubInvoicePrintAdapter>();
builder.Services.AddSingleton<IHubSmsDeliveryGateway, DisabledHubSmsDeliveryGateway>();
builder.Services.AddSingleton(new ExtractorBridgeOptions
{
    ExecutablePath = builder.Configuration["Hub:PythonExtractorPath"] ?? string.Empty
});
builder.Services.AddSingleton<IExtractorProcessRunner, ExtractorProcessRunner>();
builder.Services.AddSingleton<CaptureFolderExtractionBridge>();
builder.Services.AddSingleton(provider => new ModeBReviewService(
    hubStore,
    provider.GetRequiredService<HubOperationService>(),
    provider.GetRequiredService<IClock>()));
builder.Services.AddSingleton<HubPairingGrantDisplay>();
// C-PLAT item 5: FIRST-RUN.txt tells the owner that logs live in <dataRoot>\logs, so the Hub
// must actually write there by default. Previously Hub:LogDirectory was unset unless someone
// configured it, which meant the advertised folder stayed empty and a support call had nothing
// to read. An explicit setting still wins; this only fills the gap.
var configuredLogDirectory = builder.Configuration["Hub:LogDirectory"];
if (string.IsNullOrWhiteSpace(configuredLogDirectory))
{
    try
    {
        var dataPaths = KandooDataPaths.Resolve(
            KandooDataPaths.DefaultRoot(),
            AppContext.BaseDirectory);
        configuredLogDirectory = dataPaths.LogsDirectory;
    }
    catch (Exception)
    {
        // No resolvable data folder (service with no profile): keep the Hub silent on disk
        // rather than failing startup over a log path.
        configuredLogDirectory = null;
    }
}

var operationalLog = new HubOperationalLog(configuredLogDirectory);
builder.Services.AddSingleton(operationalLog);
var backupOptions = new HubBackupOptions();
builder.Configuration.GetSection("Hub:Backup").Bind(backupOptions);
backupOptions.Validate();
builder.Services.AddSingleton(backupOptions);

var demoOptions = new DemoHubOptions();
builder.Configuration.GetSection("Hub:Demo").Bind(demoOptions);
demoOptions.Validate();
builder.Services.AddSingleton(demoOptions);

builder.Services.AddSingleton(provider => new SqliteBackupService(
    hubStore,
    backupOptions,
    provider.GetRequiredService<IClock>()));
builder.Services.AddSingleton<IHubStatusProbe>(provider => new SystemHubStatusProbe(
    provider.GetRequiredService<IHubStore>(),
    backupOptions,
    provider.GetRequiredService<IConfiguration>(),
    SystemHubStatusProbe.DataPathFromConnectionString(sqliteConnection)));
if (backupOptions.Enabled)
{
    builder.Services.AddHostedService<SqliteBackupHostedService>();
}

// C-PLAT backlog item 3: replication retries on its own schedule. Before this the outbox was only
// pushed when a caller asked, so a shop that lost its link during a sale kept the operations in
// SQLite (nothing lost) but never retried them, and the owner could not see that the cloud copy
// was behind. Enabled only when a Cloud URL is configured; a Hub with no Cloud must not poll.
var replicationWorkerOptions = new HubReplicationWorkerOptions();
builder.Configuration.GetSection("Hub:Replication").Bind(replicationWorkerOptions);
replicationWorkerOptions.Validate();
builder.Services.AddSingleton(replicationWorkerOptions);
builder.Services.AddSingleton<HubReplicationState>();
if (!string.IsNullOrWhiteSpace(builder.Configuration["Hub:CloudUrl"]))
{
    var cloudUrl = builder.Configuration["Hub:CloudUrl"];
    // One HttpClient for the Hub's lifetime: a client per push would burn sockets on a store LAN.
    // Relative operation paths are resolved against the configured Cloud base URL.
    builder.Services.AddSingleton<ICloudReplicationTransport>(provider =>
    {
        var http = new HttpClient { BaseAddress = new Uri(cloudUrl!.TrimEnd('/') + "/") };
        http.Timeout = TimeSpan.FromSeconds(30);
        return new HttpCloudReplicationTransport(http);
    });
    builder.Services.AddSingleton(provider => new HubCloudReplicationClient(
        provider.GetRequiredService<IHubReplicationSource>(),
        provider.GetRequiredService<ICloudReplicationTransport>(),
        clock: provider.GetRequiredService<IClock>()));
    builder.Services.AddHostedService(provider => new HubReplicationWorker(
        provider.GetRequiredService<HubCloudReplicationClient>(),
        provider.GetRequiredService<IHubReplicationSource>(),
        provider.GetRequiredService<HubReplicationState>(),
        provider.GetRequiredService<HubReplicationWorkerOptions>(),
        provider.GetRequiredService<IClock>(),
        DemoStoreId));
}

var captureOptions = new PrintCaptureOptions();
builder.Configuration.GetSection("Hub:Capture").Bind(captureOptions);
captureOptions.Validate();
builder.Services.AddSingleton(captureOptions);
builder.Services.AddSingleton<ICapturedSpoolSink, HubCaptureSink>();
if (captureOptions.Enabled)
{
    builder.Services.AddHostedService<PrintCaptureHostedService>();
}

var app = builder.Build();

// M-047 (Task 2): an unhandled exception inside an invoice endpoint is logged (type +
// message + first stack lines) to the Hub operational log and answered with a JSON error
// body carrying a stable code — never ASP.NET's bare 500 with an empty body.
// Scope: /invoices routes only; nothing else changes.
app.UseInvoiceUnhandledExceptionHandler();

// C-87 First-Run Setup: log whether OwnerBootstrapProof is configured so the
// First-Run Setup wizard can confirm owner bootstrap is available. If empty,
// owner sessions return 503 OWNER_BOOTSTRAP_UNAVAILABLE until the First-Run
// Setup configures it via the Hub__OwnerBootstrapProof environment variable.
var bootstrapProof = builder.Configuration["Hub:OwnerBootstrapProof"];
if (string.IsNullOrWhiteSpace(bootstrapProof))
{
    Console.WriteLine("WARN: Hub:OwnerBootstrapProof is not configured. Owner bootstrap is unavailable until First-Run Setup configures it.");
}
else
{
    Console.WriteLine("INFO: Hub:OwnerBootstrapProof is configured. Owner bootstrap is available.");
}

// Order 15 demo profile (C-80): seed realistic demo data into the Hub store when
// demo mode is enabled, so both Windows and Android demo clients read the same
// LAN authority data.
if (app.Services.GetRequiredService<DemoHubOptions>().Mode)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var seeder = new DemoDataSeeder(
        services.GetRequiredService<SqliteHubStore>(),
        services.GetRequiredService<HubProductCatalogService>(),
        DemoStoreId,
        DemoDeviceId,
        services.GetRequiredService<IClock>());
    seeder.Seed();
}

app.UseSwagger(options => options.RouteTemplate = "openapi/{documentName}.json");
app.MapHubHostLocalPages();
app.MapHubApiFirstEndpoints();

app.MapGet("/health", () => Results.Json(new { status = "ok" }, HubJson.Options));

app.MapPost("/v1/stores/{store_id}/owner-sessions", (
    Guid store_id,
    OwnerSessionRequest? request,
    IConfiguration configuration,
    IHubAccessStore access,
    IClock clock) =>
{
    var configuredProof = configuration["Hub:OwnerBootstrapProof"];
    if (string.IsNullOrWhiteSpace(configuredProof))
    {
        return HubHttp.Error(503, "OWNER_BOOTSTRAP_UNAVAILABLE", "Owner bootstrap is not configured.");
    }

    if (request is null || request.HubDeviceId == Guid.Empty || request.OwnerUserId == Guid.Empty ||
        string.IsNullOrWhiteSpace(request.BootstrapProof) ||
        !HubToken.FixedTimeEquals(HubToken.Hash(configuredProof), HubToken.Hash(request.BootstrapProof)))
    {
        return HubHttp.Error(403, "OWNER_BOOTSTRAP_INVALID", "The owner bootstrap proof is invalid.");
    }

    var now = clock.UtcNow;
    HubSessionIssued issued;
    try
    {
        issued = access.IssueOwnerSession(
            store_id, request.HubDeviceId, request.OwnerUserId,
            Guid.NewGuid().ToString("D"), now, now.AddHours(1));
    }
    catch (InvalidOperationException exception) when (exception.Message == "OWNER_HUB_MISMATCH")
    {
        return HubHttp.Error(403, "OWNER_BOOTSTRAP_INVALID", "The requested Hub, owner, and store binding is invalid.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "HUB_ALREADY_ACTIVE")
    {
        return HubHttp.Error(409, "HUB_ALREADY_ACTIVE", "The store already has an active Hub; replacement requires authorized restore.", "REVIEW");
    }

    return Results.Json(new
    {
        status = "SESSION_ACTIVE",
        session = SessionBody(issued.Session),
        session_token = issued.SessionToken
    }, HubJson.Options);
});

app.MapPost("/v1/stores/{store_id}/pairing-grants", (
    Guid store_id,
    PairingGrantRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubPairingGrantDisplay display) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth))
    {
        return HubHttp.Error(403, "OWNER_REQUIRED", "An active owner session is required.");
    }

    if (request is null || request.HubDeviceId == Guid.Empty ||
        request.HubDeviceId != auth.Session!.DeviceId ||
        !string.Equals(request.RequestedDeviceRole, "COMPANION", StringComparison.Ordinal) ||
        !HubOperatorLevel.IsSupported(request.RequestedLevel ?? HubOperatorLevel.Operator) ||
        !Uri.TryCreate(request.HubEndpoint, UriKind.Absolute, out var endpoint) ||
        endpoint.Scheme != Uri.UriSchemeHttps || endpoint.IsLoopback)
    {
        return HubHttp.Error(400, "PAIRING_INVALID", "A companion-only grant requires the current Hub and a LAN HTTPS endpoint.");
    }

    var operatorName = string.IsNullOrWhiteSpace(request.OperatorName) ? null : request.OperatorName.Trim();
    var hasOperatorContact = !string.IsNullOrWhiteSpace(operatorName) || !string.IsNullOrWhiteSpace(request.OperatorMobile);
    var operatorMobile = CustomerPhoneFormat.Normalize(request.OperatorMobile);
    if (hasOperatorContact &&
        (string.IsNullOrWhiteSpace(operatorName) || operatorName.Length < 2 || operatorName.Length > 40 || operatorMobile is null))
    {
        return HubHttp.Error(400, "OPERATOR_CONTACT_INVALID", "A valid operator name and Iranian mobile number are required together.");
    }

    var now = clock.UtcNow;
    var nonce = HubToken.NewToken(16);
    var displayCode = PairingDisplayCode.Format(nonce);
    var grant = access.CreatePairingGrant(
        store_id, request.HubDeviceId, auth.Session.OwnerUserId!.Value,
        request.HubEndpoint!, $"pair-{Guid.NewGuid():N}", HubToken.Hash(nonce), now, now.AddMinutes(5),
        request.RequestedLevel ?? HubOperatorLevel.Operator, displayCode, operatorName, operatorMobile);
    var qr = HubJson.Element(new
    {
        protocol_version = "0",
        pairing_id = grant.PairingId,
        store_id = grant.StoreId,
        hub_device_id = grant.HubDeviceId,
        device_role = "COMPANION",
        operator_level = grant.OperatorLevel,
        hub_endpoint = grant.HubEndpoint,
        nonce,
        issued_at = grant.IssuedAt,
        expires_at = grant.ExpiresAt,
        single_use = true
    });
    display.Publish(qr);
    return Results.Json(new
    {
        status = "PAIRING_QR_ISSUED",
        qr
    }, HubJson.Options);
});

app.MapPost("/v1/pairing-grants/consume", (
    PairingConsumeRequest? request,
    IHubAccessStore access,
    IClock clock) =>
{
    if (request is null || request.DeviceId == Guid.Empty || string.IsNullOrWhiteSpace(request.PairingId) ||
        string.IsNullOrWhiteSpace(request.Nonce) || string.IsNullOrWhiteSpace(request.Label) ||
        string.IsNullOrWhiteSpace(request.Platform) || string.IsNullOrWhiteSpace(request.DevicePublicKey))
    {
        return HubHttp.Error(400, "PAIRING_INVALID", "Pairing identity, proof, label, platform, and public key are required.");
    }

    var now = clock.UtcNow;
    var result = access.ConsumePairingGrant(
        request.PairingId, request.Nonce, request.DeviceId, request.Label,
        request.Platform, request.DevicePublicKey, HubToken.NewToken(),
        Guid.NewGuid().ToString("D"), now, now.AddHours(1));
    if (result.Code != "DEVICE_PAIRED")
    {
        return result.Code switch
        {
            "PAIRING_EXPIRED" => HubHttp.Error(410, result.Code, "The pairing grant has expired.", "REQUEST_NEW_GRANT"),
            "PAIRING_REPLAY_REJECTED" => HubHttp.Error(409, result.Code, "The pairing grant was already consumed."),
            "DEVICE_ALREADY_PAIRED" => HubHttp.Error(409, result.Code, "The device is already paired."),
            _ => HubHttp.Error(400, result.Code, "The pairing grant or proof is invalid.")
        };
    }

    return Results.Json(new
    {
        status = result.Code,
        device = DeviceBody(result.Device!),
        session = SessionBody(result.Session!.Session),
        session_token = result.Session.SessionToken,
        device_credential = result.DeviceCredential,
        qr_consumed = true,
        hub_role_granted = false
    }, HubJson.Options);
});

// M-049 (Task 2): resolve the printed short code to its grant. Unauthenticated, like
// consume — the phone has no credentials yet — and grants only what the code proves: the
// grant descriptor. The full nonce is never returned; consuming stays single use.
app.MapPost("/v1/pairing-grants/resolve", (
    PairingResolveRequest? request,
    IHubAccessStore access,
    IClock clock) =>
{
    var normalized = PairingDisplayCode.Normalize(request?.Code);
    if (normalized.Length < 4)
    {
        return HubHttp.Error(400, "PAIRING_INVALID", "A pairing code is required.");
    }

    var now = clock.UtcNow;
    var resolution = access.ResolvePairingGrantByDisplayCode(normalized, now);
    if (resolution.Code != "RESOLVED")
    {
        return resolution.Code switch
        {
            "PAIRING_EXPIRED" => HubHttp.Error(410, resolution.Code, "The pairing code has expired.", "REQUEST_NEW_GRANT"),
            "PAIRING_REPLAY_REJECTED" => HubHttp.Error(409, resolution.Code, "The pairing code was already used."),
            _ => HubHttp.Error(400, "PAIRING_INVALID", "The pairing code is invalid.")
        };
    }

    var grant = resolution.Grant!;
    return Results.Json(new
    {
        status = "PAIRING_GRANT_RESOLVED",
        pairing_id = grant.PairingId,
        store_id = grant.StoreId,
        hub_device_id = grant.HubDeviceId,
        hub_endpoint = grant.HubEndpoint,
        device_role = "COMPANION",
        operator_level = grant.OperatorLevel,
        issued_at = grant.IssuedAt,
        expires_at = grant.ExpiresAt,
        single_use = true
    }, HubJson.Options);
});

app.MapPost("/v1/stores/{store_id}/products", (
    Guid store_id,
    HubProductRegistrationRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (request is null || string.IsNullOrWhiteSpace(request.OperationId))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id and the required product fields are required.");
    }

    if (!string.IsNullOrWhiteSpace(request.Type) && !string.IsNullOrWhiteSpace(request.Category) &&
        !string.Equals(request.Type.Trim(), request.Category.Trim(), StringComparison.Ordinal))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "type and legacy category cannot disagree.");
    }

    // M-024 §5 (PRODUCT-LOGIC §4): a product may only be created inside a group this store owns,
    // so a stale client group cannot leave an orphan reference behind.
    if (!string.IsNullOrWhiteSpace(request.GroupId) &&
        catalog.GetProductGroup(store_id, request.GroupId.Trim()) is null)
    {
        return HubHttp.Error(409, "UNKNOWN_GROUP", "The product group does not exist in this store.");
    }

    HubProductRegistrationResult result;
    ProductRegistrationInput input;
    try
    {
        input = new ProductRegistrationInput(
                request.Name,
                request.UnitPriceRials,
                request.InitialStockMillis,
                request.ProductId,
                request.AcknowledgedCandidateId,
                !string.IsNullOrWhiteSpace(request.Type) ? request.Type : request.Category,
                request.Color,
                request.Size,
                request.Material,
                request.Brand,
                request.Barcode,
                request.Specification,
                request.ProductTagNumber,
                request.OperatorFields,
                request.PurchasePriceRials,
                request.GroupId).Validate();
        result = catalog.Register(store_id, auth.Session!.DeviceId, request.OperationId, input);
    }
    catch (ArgumentException)
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "Name, a non-negative Rial price, and non-negative initial stock are required.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "OPERATION_ID_CONFLICT")
    {
        return HubHttp.Error(409, "OPERATION_ID_CONFLICT", "The operation ID was already used for different content.");
    }

    var status = result.Status switch
    {
        ProductRegistrationStatus.Created => "CREATED",
        ProductRegistrationStatus.DuplicateProductId => "DUPLICATE_PRODUCT_ID",
        ProductRegistrationStatus.ExactDuplicate => "EXACT_DUPLICATE",
        ProductRegistrationStatus.NearDuplicateWarning => "NEAR_DUPLICATE_WARNING",
        ProductRegistrationStatus.DuplicateProductTag => "DUPLICATE_PRODUCT_TAG",
        ProductRegistrationStatus.DuplicateProductBarcode => "DUPLICATE_BARCODE",
        _ => "REVIEW"
    };
    var httpStatus = result.Status == ProductRegistrationStatus.Created ? 200 : 409;
    return Results.Json(new
    {
        status,
        product = result.Product is null ? null : HubApiFirstEndpoints.ProductBody(result.Product),
        stock_millis = result.StockMillis,
        candidate_product_id = result.CandidateProductId,
        operator_fields = input.OperatorFields ?? Array.Empty<ProductOperatorField>(),
        operation_seq = result.OperationSeq,
        idempotent_replay = result.IdempotentReplay
    }, HubJson.Options, statusCode: httpStatus);
});

app.MapPost("/v1/stores/{store_id}/product-groups", (
    Guid store_id,
    HubProductGroupRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (request is null || string.IsNullOrWhiteSpace(request.OperationId) ||
        string.IsNullOrWhiteSpace(request.GroupId) || string.IsNullOrWhiteSpace(request.Name))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id, group_id, and name are required.");
    }

    string result;
    try
    {
        result = catalog.CreateProductGroup(
            store_id, auth.Session!.DeviceId, request.OperationId, request.GroupId,
            request.ParentGroupId, request.Name);
    }
    catch (ArgumentException)
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "Invalid group_id, parent_group_id, or name.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "OPERATION_ID_CONFLICT")
    {
        return HubHttp.Error(409, "OPERATION_ID_CONFLICT", "The operation ID was already used for different content.");
    }

    return result switch
    {
        "CREATED" => Results.Json(new
        {
            status = "CREATED",
            group_id = request.GroupId,
            parent_group_id = request.ParentGroupId,
            name = request.Name
        }, HubJson.Options, statusCode: 200),
        "DUPLICATE_GROUP_ID" => HubHttp.Error(409, "DUPLICATE_GROUP_ID", "The group ID already exists in this store."),
        "UNKNOWN_PARENT_GROUP" => HubHttp.Error(409, "UNKNOWN_PARENT_GROUP", "The parent group does not exist in this store."),
        _ => HubHttp.Error(500, "REVIEW", "The group could not be created.")
    };
});

app.MapGet("/v1/stores/{store_id}/product-groups", (
    Guid store_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    return Results.Json(new
    {
        status = "OK",
        // M-028 §8: the management screen shows how many products sit in each group.
        groups = catalog.GetProductGroupViews(store_id).Select(view => new
        {
            group_id = view.Group.GroupId,
            parent_group_id = view.Group.ParentGroupId,
            name = view.Group.Name,
            is_active = view.Group.IsActive,
            created_at = view.Group.CreatedAt,
            product_count = view.ProductCount
        }).ToArray()
    }, HubJson.Options);
});

app.MapGet("/v1/stores/{store_id}/product-groups/{group_id}", (
    Guid store_id,
    string group_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    var group = catalog.GetProductGroup(store_id, group_id);
    return group is null
        ? HubHttp.Error(404, "UNKNOWN_GROUP", "The product group does not exist in this store.")
        : Results.Json(new
        {
            status = "OK",
            group_id = group.GroupId,
            parent_group_id = group.ParentGroupId,
            name = group.Name,
            is_active = group.IsActive,
            created_at = group.CreatedAt
        }, HubJson.Options);
});

app.MapPost("/v1/stores/{store_id}/products/{product_id}/group", (
    Guid store_id,
    string product_id,
    HubProductGroupAssignRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (request is null || string.IsNullOrWhiteSpace(request.OperationId))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id is required.");
    }

    string result;
    try
    {
        result = catalog.AssignProductToGroup(store_id, auth.Session!.DeviceId, request.OperationId,
            product_id, request.GroupId);
    }
    catch (ArgumentException)
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "Invalid product or group.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "OPERATION_ID_CONFLICT")
    {
        return HubHttp.Error(409, "OPERATION_ID_CONFLICT", "The operation ID was already used for different content.");
    }

    return result switch
    {
        "ASSIGNED" or "UNASSIGNED" => Results.Json(new
        {
            status = result,
            product_id = product_id,
            group_id = request.GroupId
        }, HubJson.Options, statusCode: 200),
        "UNKNOWN_PRODUCT" => HubHttp.Error(404, "UNKNOWN_PRODUCT", "The product does not exist in this store."),
        "UNKNOWN_GROUP" => HubHttp.Error(404, "UNKNOWN_GROUP", "The group does not exist in this store."),
        _ => HubHttp.Error(500, "REVIEW", "The product group could not be changed.")
    };
});

// M-028 §8: rename a group or subgroup (operator and manager only).
app.MapPatch("/v1/stores/{store_id}/product-groups/{group_id}", (
    Guid store_id,
    string group_id,
    HubProductGroupRenameRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (IsSeller(auth))
    {
        return HubHttp.Error(403, "INSUFFICIENT_LEVEL", "This level may not change product groups.");
    }

    if (request is null || string.IsNullOrWhiteSpace(request.OperationId) || string.IsNullOrWhiteSpace(request.Name))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id and name are required.");
    }

    string result;
    try
    {
        result = catalog.RenameProductGroup(store_id, auth.Session!.DeviceId, request.OperationId, group_id, request.Name);
    }
    catch (ArgumentException)
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "Invalid group or name.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "OPERATION_ID_CONFLICT")
    {
        return HubHttp.Error(409, "OPERATION_ID_CONFLICT", "The operation ID was already used for different content.");
    }

    return result switch
    {
        "RENAMED" => Results.Json(new { status = "RENAMED", group_id, name = request.Name.Trim() }, HubJson.Options),
        "UNKNOWN_GROUP" => HubHttp.Error(404, "UNKNOWN_GROUP", "The group does not exist in this store."),
        "DUPLICATE_GROUP_NAME" => HubHttp.Error(409, "DUPLICATE_GROUP_NAME", "A group with this name already exists at this level."),
        _ => HubHttp.Error(500, "REVIEW", "The group could not be renamed.")
    };
});

// M-028 §8: delete a group or subgroup; the answer carries the affected product count.
app.MapPost("/v1/stores/{store_id}/product-groups/{group_id}/delete", (
    Guid store_id,
    string group_id,
    HubProductGroupDeleteRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (IsSeller(auth))
    {
        return HubHttp.Error(403, "INSUFFICIENT_LEVEL", "This level may not change product groups.");
    }

    if (request is null || string.IsNullOrWhiteSpace(request.OperationId))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id is required.");
    }

    HubProductGroupDeleteResult result;
    try
    {
        result = catalog.DeleteProductGroup(store_id, auth.Session!.DeviceId, request.OperationId, group_id);
    }
    catch (ArgumentException)
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "Invalid group.");
    }
    catch (InvalidOperationException exception) when (exception.Message == "OPERATION_ID_CONFLICT")
    {
        return HubHttp.Error(409, "OPERATION_ID_CONFLICT", "The operation ID was already used for different content.");
    }

    return result.Code switch
    {
        "DELETED" => Results.Json(new
        {
            status = "DELETED",
            group_id,
            affected_products = result.AffectedProducts,
            deleted_group_ids = result.DeletedGroupIds
        }, HubJson.Options),
        "UNKNOWN_GROUP" => HubHttp.Error(404, "UNKNOWN_GROUP", "The group does not exist in this store."),
        _ => HubHttp.Error(500, "REVIEW", "The group could not be deleted.")
    };
});

// M-028 §5: soft delete. The row stays for old invoices and stock events, it leaves the list and
// stops being offered on new invoices. Operator and manager only.
app.MapPost("/v1/stores/{store_id}/products/{product_id}/retire", (
    Guid store_id,
    string product_id,
    HubProductRetireRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubProductCatalogService catalog) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (IsSeller(auth))
    {
        return HubHttp.Error(403, "INSUFFICIENT_LEVEL", "This level may not delete a product.");
    }

    if (request is null || string.IsNullOrWhiteSpace(request.OperationId) || request.BaseVersion is null)
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id and base_version are required.");
    }

    HubProductRetirementResult result;
    try
    {
        result = catalog.Retire(store_id, auth.Session!.DeviceId, request.OperationId, product_id, request.BaseVersion.Value);
    }
    catch (InvalidOperationException exception) when (exception.Message == "OPERATION_ID_CONFLICT")
    {
        return HubHttp.Error(409, "OPERATION_ID_CONFLICT", "The operation ID was already used for different content.");
    }

    return result.Status switch
    {
        ProductUpdateStatus.Updated => Results.Json(new
        {
            status = "RETIRED",
            product = result.Product is null ? null : HubApiFirstEndpoints.ProductBody(result.Product),
            version = result.CurrentVersion,
            operation_seq = result.OperationSeq,
            idempotent_replay = result.IdempotentReplay
        }, HubJson.Options),
        ProductUpdateStatus.NotFound => HubHttp.Error(404, "PRODUCT_NOT_FOUND", "The product does not exist in this store."),
        ProductUpdateStatus.VersionConflict => HubHttp.Error(409, "VERSION_CONFLICT", "The product changed; reload it and try again."),
        _ => HubHttp.Error(500, "REVIEW", "The product could not be deleted.")
    };
});

app.MapPost("/v1/stores/{store_id}/devices/{device_id}/sessions", (
    Guid store_id,
    Guid device_id,
    SessionResumeRequest? request,
    IHubAccessStore access,
    IClock clock) =>
{
    if (request is null || string.IsNullOrWhiteSpace(request.DeviceCredential))
    {
        return HubHttp.Error(400, "DEVICE_CREDENTIAL_INVALID", "A device credential is required.");
    }

    var now = clock.UtcNow;
    var result = access.ResumeSession(
        store_id, device_id, request.DeviceCredential, Guid.NewGuid().ToString("D"), now, now.AddHours(1));
    return result.Code == "SESSION_ACTIVE"
        ? Results.Json(new
        {
            status = result.Code,
            session = SessionBody(result.Session!.Session),
            session_token = result.Session.SessionToken,
            operation_id_namespace_unchanged = true
        }, HubJson.Options)
        : HubHttp.Error(result.Code == "DEVICE_REVOKED" ? 403 : 401, result.Code, "The device session cannot be resumed.");
});

app.MapPost("/v1/stores/{store_id}/devices/{device_id}/server-key", (
    Guid store_id,
    Guid device_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth))
    {
        return HubHttp.Error(403, "OWNER_REQUIRED", "An active owner session is required.");
    }

    var device = access.GetDevices(store_id).FirstOrDefault(d => d.DeviceId == device_id);
    if (device is null)
    {
        return HubHttp.Error(404, "DEVICE_NOT_PAIRED", "The device is not registered in this store.");
    }

    if (device.PairingStatus == HubPairingStatus.Revoked)
    {
        return HubHttp.Error(409, "DEVICE_REVOKED", "A revoked device cannot receive a server key.");
    }

    var issued = access.GenerateDeviceServerKey(store_id, device_id, auth.Session!.OwnerUserId!.Value, clock.UtcNow);
    if (issued is null)
    {
        return HubHttp.Error(404, "DEVICE_NOT_PAIRED", "The device is not registered in this store.");
    }

    return Results.Json(new
    {
        status = "DEVICE_SERVER_KEY_ISSUED",
        device_id = device_id,
        device_server_key = issued,
        issued_at = clock.UtcNow
    }, HubJson.Options);
});

app.MapPost("/v1/stores/{store_id}/devices/{device_id}/verify-server-key", (
    Guid store_id,
    Guid device_id,
    VerifyDeviceServerKeyRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth) && auth.Session!.DeviceId != device_id)
    {
        return HubHttp.Error(403, "STORE_ACCESS_DENIED", "Only the device owner or the device itself can verify the server key.");
    }

    var device = access.GetDevices(store_id).FirstOrDefault(d => d.DeviceId == device_id);
    if (device is null)
    {
        return HubHttp.Error(404, "DEVICE_NOT_PAIRED", "The device is not registered in this store.");
    }

    if (device.PairingStatus == HubPairingStatus.Revoked)
    {
        return HubHttp.Error(403, "DEVICE_REVOKED", "A revoked device cannot verify a server key.");
    }

    if (request is null || string.IsNullOrWhiteSpace(request.DeviceServerKey))
    {
        return HubHttp.Error(400, "DEVICE_SERVER_KEY_INVALID", "A device server key is required.");
    }

    var result = access.VerifyDeviceServerKey(store_id, device_id, request.DeviceServerKey, clock.UtcNow);
    return result.Code switch
    {
        "DEVICE_SERVER_KEY_VERIFIED" => Results.Json(new { status = result.Code, verified = true }, HubJson.Options),
        "DEVICE_REVOKED" => HubHttp.Error(403, result.Code, "The device is revoked."),
        _ => HubHttp.Error(400, result.Code, "The device server key is invalid.")
    };
});

app.MapGet("/v1/stores/{store_id}/devices", (
    Guid store_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    return !IsOwner(auth)
        ? HubHttp.Error(403, "OWNER_REQUIRED", "An active owner session is required.")
        : Results.Json(access.GetDevices(store_id).Select(DeviceBody), HubJson.Options);
});

app.MapGet("/v1/stores/{store_id}/device-history", (
    Guid store_id,
    int? limit,
    HttpContext context,
    IHubAccessStore access,
    IClock clock) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth))
    {
        return HubHttp.Error(403, "OWNER_REQUIRED", "An active owner session is required.");
    }

    var items = access.GetDeviceHistory(store_id, limit ?? 50).Select(entry => new
    {
        device_id = entry.DeviceId,
        event_type = entry.EventType,
        occurred_at = entry.OccurredAt,
        label = entry.Label,
        operator_name = entry.OperatorName,
        operator_mobile = entry.OperatorMobile,
        platform = entry.Platform
    });
    return Results.Json(new { items }, HubJson.Options);
});

app.MapPatch("/v1/stores/{store_id}/devices/{device_id}/level", (
    Guid store_id,
    Guid device_id,
    HubDeviceLevelRequest? request,
    HttpContext context,
    IHubAccessStore access,
    IClock clock) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth))
    {
        return HubHttp.Error(403, "OWNER_REQUIRED", "An active owner session is required.");
    }

    if (device_id == Guid.Empty || !HubOperatorLevel.IsSupported(request?.OperatorLevel))
    {
        return HubHttp.Error(400, "DEVICE_LEVEL_INVALID", "Operator level must be SELLER, OPERATOR, or MANAGER.");
    }

    var result = access.ChangeDeviceLevel(
        store_id, device_id, auth.Session!.OwnerUserId!.Value, request!.OperatorLevel!, clock.UtcNow);
    return result.Code switch
    {
        "DEVICE_LEVEL_CHANGED" => Results.Json(
            new { status = result.Code, device = DeviceBody(result.Device!) }, HubJson.Options),
        "DEVICE_REVOKED" => HubHttp.Error(409, result.Code, "A revoked device cannot change level."),
        "DEVICE_LEVEL_NOT_APPLICABLE" => HubHttp.Error(409, result.Code, "Operator levels apply only to companion devices."),
        _ => HubHttp.Error(404, "DEVICE_NOT_PAIRED", "The companion device is not registered.")
    };
});

app.MapPost("/v1/stores/{store_id}/devices/{device_id}/revoke", (
    Guid store_id,
    Guid device_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubOperationService operations) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth))
    {
        return HubHttp.Error(403, "OWNER_REQUIRED", "An active owner session is required.");
    }

    return operations.Revoke(store_id, device_id, auth.Session!.OwnerUserId!.Value)
        ? Results.Json(new { status = "DEVICE_REVOKED" }, HubJson.Options)
        : HubHttp.Error(404, "DEVICE_NOT_PAIRED", "The companion device is not registered.");
});

app.MapPost("/v1/stores/{store_id}/devices/{device_id}/disconnect", (
    Guid store_id,
    Guid device_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubOperationService operations) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (!IsOwner(auth) && auth.Session!.DeviceId != device_id)
    {
        return HubHttp.Error(403, "STORE_ACCESS_DENIED", "A companion can disconnect only its own session.");
    }

    var released = operations.Disconnect(store_id, device_id);
    return Results.Json(new { status = "DISCONNECTED", locks_released = released }, HubJson.Options);
});

app.MapGet("/v1/stores/{store_id}/draft-locks", (
    Guid store_id,
    string? customer_phone,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubOperationService operations) =>
{
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    if (string.IsNullOrWhiteSpace(customer_phone))
    {
        return HubHttp.Error(400, "VALIDATION_ERROR", "customer_phone is required.");
    }

    var current = operations.GetLock(store_id, customer_phone);
    return current is null
        ? HubHttp.Error(404, "LOCK_NOT_FOUND", "No lock exists for this store and phone.")
        : Results.Json(LockBody(current), HubJson.Options);
});

app.MapPost("/v1/stores/{store_id}/operations", async (
    Guid store_id,
    HttpContext context,
    IHubAccessStore access,
    IClock clock,
    HubOperationService operations) =>
{
    // Authenticate before parsing or validating the mutation so revoked devices
    // cannot produce domain effects even for a late or malformed write.
    var auth = Authenticate(context, store_id, access, clock);
    if (!auth.IsAuthenticated)
    {
        return AuthError(auth.Code);
    }

    HubOperationRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<HubOperationRequest>(context.Request.Body, HubJson.Options);
    }
    catch (Exception exception) when (exception is JsonException or NotSupportedException or FormatException)
    {
        request = null;
    }

    if (request is null)
    {
        return Results.Json(new HubOperationReply(
            "VALIDATION_ERROR", "REJECTED", null, null, false, HubJson.Element(new { })),
            HubJson.Options, statusCode: 400);
    }

    var result = operations.Submit(store_id, auth.Session!, request);
    return Results.Json(result.Body, HubJson.Options, statusCode: result.HttpStatus);
});

app.Lifetime.ApplicationStarted.Register(() => operationalLog.Write("HOST_STARTED"));
app.Lifetime.ApplicationStopping.Register(() =>
{
    operationalLog.Write("HOST_STOPPING");
    Console.WriteLine("Kandoo Hub is stopping; waiting for in-flight requests and SQLite disposal.");
});
app.Lifetime.ApplicationStopped.Register(() =>
{
    operationalLog.Write("HOST_STOPPED");
    hubStore.Dispose();
});

app.Run();

static HubAuthenticationResult Authenticate(HttpContext context, Guid storeId, IHubAccessStore access, IClock clock)
{
    var token = HubHttp.BearerToken(context);
    var auth = access.Authenticate(token ?? string.Empty, clock.UtcNow);
    if (auth.IsAuthenticated && auth.Session!.StoreId != storeId)
    {
        return new HubAuthenticationResult("STORE_ACCESS_DENIED");
    }

    return auth;
}

// M-028 §5/§8: deleting a product or changing a group is operator/manager work. A device paired at
// the SELLER level is refused; the Hub's own owner device carries no seller level.
static bool IsSeller(HubAuthenticationResult auth) =>
    string.Equals(auth.Device?.OperatorLevel, HubOperatorLevel.Seller, StringComparison.OrdinalIgnoreCase);

static bool IsOwner(HubAuthenticationResult auth) =>
    auth.Session?.DeviceRole == HubDeviceRole.Hub && auth.Session.OwnerUserId is not null;

static IResult AuthError(string code) => code switch
{
    "DEVICE_REVOKED" or "DEVICE_NOT_PAIRED" or "SESSION_REVOKED" or "STORE_ACCESS_DENIED" =>
        HubHttp.Error(403, code, "The device or session is not authorized."),
    "SESSION_EXPIRED" => HubHttp.Error(401, code, "The session has expired.", "RESUME_SESSION"),
    _ => HubHttp.Error(401, "SESSION_INVALID", "A valid session token is required.")
};

static object SessionBody(HubSession session) => new
{
    session_id = session.SessionId,
    store_id = session.StoreId,
    device_id = session.DeviceId,
    device_role = session.DeviceRole.ToString().ToUpperInvariant(),
    owner_user_id = session.OwnerUserId,
    issued_at = session.IssuedAt,
    expires_at = session.ExpiresAt,
    status = session.Status.ToString().ToUpperInvariant()
};

static object DeviceBody(HubDevice device) => new
{
    store_id = device.StoreId,
    device_id = device.DeviceId,
    device_role = device.DeviceRole.ToString().ToUpperInvariant(),
    operator_level = device.OperatorLevel,
    pairing_status = device.PairingStatus.ToString().ToUpperInvariant(),
    owner_user_id = device.OwnerUserId,
    label = device.Label,
    operator_name = device.OperatorName,
    operator_mobile = device.OperatorMobile,
    platform = device.Platform,
    device_public_key = device.DevicePublicKey
};

static object LockBody(DraftLock current) => new
{
    lock_id = current.LockId,
    store_id = current.StoreId,
    customer_phone = current.CustomerPhone,
    invoice_id = current.InvoiceId,
    device_id = current.DeviceId,
    acquired_at = current.AcquiredAt,
    last_activity_at = current.LastActivityAt,
    timeout_seconds = current.TimeoutSeconds,
    expires_at = current.ExpiresAt,
    state = current.State.ToString().ToUpperInvariant(),
    release_reason = current.ReleaseReason?.ToString().ToUpperInvariant(),
    released_at = current.ReleasedAt
};

public partial class Program
{
    internal static readonly Guid DemoStoreId =
        Guid.Parse("01010101-0101-0101-0101-010101010101");
    internal static readonly Guid DemoDeviceId =
        Guid.Parse("02020202-0202-0202-0202-020202020202");
}
