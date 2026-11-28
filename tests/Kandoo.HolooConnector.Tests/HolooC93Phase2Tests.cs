using Kandoo.Core;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kandoo.HolooConnector.Tests;

public sealed class HolooC93Phase2Tests
{
    private static readonly Guid SampleStoreId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid SampleDeviceId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    [Fact]
    public void HolooDateUtil_Orders_Mixed_Gregorian_And_Jalali_Dates_Chronologically()
    {
        // "5/11/2024" (May 11, 2024) sorts lexicographically > "2026-11-01" by Ordinal ('5' > '2'),
        // so chronological comparison must place 2026-11-01 AFTER 5/11/2024.
        Assert.True(HolooDateUtil.CompareTimestamps("2026-11-01T10:00:00Z", "5/11/2024 12:00:00") > 0);

        // Jalali 1405/08/10 corresponds to 2026-11-01; 1405/08/11 is one day newer.
        Assert.True(HolooDateUtil.CompareTimestamps("1405/08/11", "2026-11-01T09:00:00Z") > 0);
        Assert.True(HolooDateUtil.CompareTimestamps("۱۴۰۵/۰۸/۱۲", "1405/08/11") > 0);

        var max = HolooDateUtil.MaxTimestamp(new[]
        {
            "5/11/2024 12:00:00",
            "2026-11-01T09:00:00Z",
            "1405/08/11",
        });
        Assert.Equal("1405/08/11", max);
    }

    [Fact]
    public async Task IncrementalSync_Persists_Phase2_Tables_PerEntityMarkers_And_SchemaHistory()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-phase2-{Guid.NewGuid():N}.db");
        try
        {
            await using var holooConn = new SqliteConnection("Data Source=:memory:");
            await holooConn.OpenAsync();
            SqliteSyntheticHolooSource.CreateRealH16Schema(holooConn);
            await ExecuteNonQueryAsync(holooConn, """
                INSERT INTO UNIT (Unit_Code, Unit_Name, Endeditdate) VALUES ('1', 'عدد', '2026-11-01T08:00:00Z');
                INSERT INTO M_GROUP (M_groupcode, M_groupname, Type_Anbar_C, Endeditdate) VALUES ('01', 'پمپ صنعتی', '1', '2026-11-01T08:00:00Z');
                INSERT INTO S_GROUP (M_groupcode, S_groupcode, S_groupname, Endeditdate) VALUES ('01', '02', 'پمپ آب', '2026-11-01T08:00:00Z');
                INSERT INTO TYPE_ANB (Type_Anbar_C, Type_Anbar_N) VALUES ('1', 'انبار مرکزی');
                INSERT INTO ARTICLE (A_Code, A_Name, Buy_Price, Sel_Price, Exist, VahedCode, Endeditdate, IsActive, "Delete")
                VALUES ('0102001', 'پمپ تست مصنوعی', 500000, 750000, 14, '1', '2026-11-02T10:00:00Z', 1, 0);
                INSERT INTO CUSTOMER (C_Code, C_Name, C_AliasName, C_Mobile, Endeditdate, "Delete")
                VALUES ('C100', 'علی', 'نمونه', '09123456789', '2026-11-01T12:00:00Z', 0);
                INSERT INTO FACTURE (Fac_Code, Fac_Type, Fac_Date, C_Code, Sum_Price, Takhfif, "Delete")
                VALUES ('F9001', 1, '2026-11-01T15:00:00Z', 'C100', 750000, 0, 0);
                INSERT INTO FACTART (Fac_Code, A_Index, A_Code, Few_Article, Sel_Price, Buy_Price)
                VALUES ('F9001', 1, '0102001', 1, 750000, 500000);
                """);

            using var store = SqliteHolooShadowStore.OpenFile(dbPath);
            var source = new SqliteSyntheticHolooSource(holooConn);
            var sync = new HolooIncrementalSync(new HolooShadowStore());

            var summary = await sync.SyncAsync(source, store, DateTimeOffset.Parse("2026-11-02T12:00:00Z"));
            Assert.Equal(HolooSyncMode.Full, summary.SyncMode);
            Assert.Equal("H1-6", summary.SchemaVersion);

            Assert.Single(store.ListUnits());
            Assert.Equal("عدد", store.ListUnits()[0].UnitName);
            Assert.Equal(2, store.ListProductGroups().Count);
            Assert.Single(store.ListWarehouseTypes());
            Assert.Equal("انبار مرکزی", store.ListWarehouseTypes()[0].TypeName);

            var history = store.ListSchemaHistory();
            Assert.Single(history);
            Assert.Equal("H1-6", history[0].SchemaVersion);
            Assert.True(history[0].IsCompatible);

            var checkpoint = store.GetLatestCheckpoint("sqlite_synthetic");
            Assert.NotNull(checkpoint);
            Assert.Equal("2026-11-02T10:00:00Z", checkpoint!.ProductsMarker);
            Assert.Equal("2026-11-01T12:00:00Z", checkpoint.CustomersMarker);
            Assert.Equal("2026-11-01T15:00:00Z", checkpoint.InvoicesMarker);

            var exported = store.ExportToMemoryStore();
            Assert.Single(exported.Units);
            Assert.Equal(2, exported.ProductGroups.Count);
            Assert.Single(exported.WarehouseTypes);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task SqliteShadowStore_Migrates_Legacy_Checkpoints_Table_On_Open()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-legacy-{Guid.NewGuid():N}.db");
        try
        {
            await using (var raw = new SqliteConnection($"Data Source={dbPath}"))
            {
                await raw.OpenAsync();
                await ExecuteNonQueryAsync(raw, """
                    CREATE TABLE holoo_sync_checkpoints (
                        checkpoint_id INTEGER PRIMARY KEY AUTOINCREMENT,
                        source_kind TEXT NOT NULL,
                        schema_version TEXT NOT NULL,
                        schema_fingerprint TEXT NOT NULL,
                        last_sync_marker TEXT NOT NULL,
                        sync_mode TEXT NOT NULL,
                        synced_at TEXT NOT NULL,
                        products_imported INTEGER NOT NULL,
                        customers_imported INTEGER NOT NULL,
                        invoices_imported INTEGER NOT NULL
                    );
                    INSERT INTO holoo_sync_checkpoints (
                        source_kind, schema_version, schema_fingerprint, last_sync_marker,
                        sync_mode, synced_at, products_imported, customers_imported, invoices_imported
                    )
                    VALUES ('csv_bundle', 'H1-6', 'abc123', '2026-10-01T00:00:00Z', 'full', '2026-10-01T00:00:00Z', 5, 2, 1);
                    """);
            }

            using var store = SqliteHolooShadowStore.OpenFile(dbPath);
            var latest = store.GetLatestCheckpoint();
            Assert.NotNull(latest);
            Assert.Equal(5, latest!.ProductsImported);
            Assert.Null(latest.ProductsMarker);

            var next = store.SaveCheckpoint(
                "csv_bundle", "H1-6", "abc123", "2026-11-02T00:00:00Z", "delta",
                DateTimeOffset.Parse("2026-11-02T00:00:00Z"), 2, 0, 1,
                productsMarker: "2026-11-02T00:00:00Z",
                invoicesMarker: "2026-11-01T12:00:00Z");
            Assert.Equal("2026-11-02T00:00:00Z", next.ProductsMarker);
            Assert.Equal("2026-11-01T12:00:00Z", next.InvoicesMarker);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task SchemaDetection_Recognizes_H17_And_H18_And_Triggers_Full_Reread_On_Version_Change()
    {
        await using var holooConn = new SqliteConnection("Data Source=:memory:");
        await holooConn.OpenAsync();
        SqliteSyntheticHolooSource.CreateRealH16Schema(holooConn);
        await ExecuteNonQueryAsync(holooConn, """
            CREATE TABLE HOLOO_VERSION (HolooVersion TEXT NOT NULL);
            INSERT INTO HOLOO_VERSION (HolooVersion) VALUES ('H1-7');
            INSERT INTO ARTICLE (A_Code, A_Name, Buy_Price, Sel_Price, Exist, Endeditdate, IsActive, "Delete")
            VALUES ('A-1', 'کالای تست', 100000, 150000, 5, '2026-11-01T09:00:00Z', 1, 0);
            """);

        var source = new SqliteSyntheticHolooSource(holooConn);
        var sync = new HolooIncrementalSync(new HolooShadowStore());

        var run1 = await sync.SyncAsync(source, null, DateTimeOffset.Parse("2026-11-01T10:00:00Z"));
        Assert.Equal("H1-7", run1.SchemaVersion);
        Assert.Equal(HolooSyncMode.Full, run1.SyncMode);

        // Upgrade version marker to H1-8 -> version drift forces clean full re-read
        await ExecuteNonQueryAsync(holooConn, "PRAGMA query_only = OFF; DELETE FROM HOLOO_VERSION; INSERT INTO HOLOO_VERSION (HolooVersion) VALUES ('H1-8');");
        var run2 = await sync.SyncAsync(source, null, DateTimeOffset.Parse("2026-11-02T10:00:00Z"));
        Assert.Equal("H1-8", run2.SchemaVersion);
        Assert.Equal(HolooSyncMode.Full, run2.SyncMode);
        Assert.Equal(1, run2.ProductsImported);
    }

    [Fact]
    public async Task CsvBundleHolooSource_Filters_All_Entities_By_SinceMarker_And_Chronological_Date()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"kandoo-csv-inc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "structure.csv"), "schema_version,H1-7\n");
            await File.WriteAllTextAsync(Path.Combine(dir, "ARTICLE.csv"), """
                A_Code,A_Name,Sel_Price,Endeditdate,Delete
                P1,قدیمی,100000,5/11/2024 10:00:00,0
                P2,بدون تاریخ,120000,,0
                P3,جدید,250000,2026-11-05T10:00:00Z,0
                """);
            await File.WriteAllTextAsync(Path.Combine(dir, "CUSTOMER.csv"), """
                C_Code,C_Name,C_Mobile,Endeditdate,Delete
                C1,قدیمی,09121111111,2026-10-01T00:00:00Z,0
                C2,جدید,09122222222,2026-11-05T11:00:00Z,0
                """);
            await File.WriteAllTextAsync(Path.Combine(dir, "FACTURE.csv"), """
                Fac_Code,Fac_Type,Fac_Date,C_Code,Sum_Price,Delete
                F1,1,2026-10-01T00:00:00Z,C1,100000,0
                F2,1,2026-11-05T12:00:00Z,C2,250000,0
                """);
            await File.WriteAllTextAsync(Path.Combine(dir, "FACTART.csv"), """
                Fac_Code,A_Index,A_Code,Few_Article,Sel_Price
                F1,1,P1,1,100000
                F2,1,P3,1,250000
                """);

            var source = new CsvBundleHolooSource(dir, dir);
            var schema = await source.InspectSchemaAsync();
            Assert.Equal("H1-7", schema.Version.Value);

            var delta = await source.ReadDatasetAsync(schema, "2026-11-01T00:00:00Z");
            Assert.Single(delta.Products);
            Assert.Equal("P3", delta.Products[0].ProductCode);
            Assert.Single(delta.Customers);
            Assert.Equal("C2", delta.Customers[0].CustomerCode);
            Assert.Single(delta.Invoices);
            Assert.Equal("F2", delta.Invoices[0].InvoiceCode);
            Assert.Single(delta.InvoiceItems);
            Assert.Equal("F2", delta.InvoiceItems[0].InvoiceCode);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void HolooInvoiceReviewImporter_Imports_Recent_Sale_Invoices_With_Provenance_And_Idempotency()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-rev-{Guid.NewGuid():N}.db");
        try
        {
            using var durable = SqliteHolooShadowStore.OpenFile(dbPath);
            var memory = new HolooShadowStore { SchemaVersion = "H1-6" };
            var now = DateTimeOffset.Parse("2026-11-27T09:00:00Z");

            memory.UpsertProduct(new ShadowProduct
            {
                ProductCode = "P100",
                ProductName = "دریل شارژی مصنوعی",
                ExplicitSalePrice = 4_500_000m,
                BuyPrice = 3_200_000m,
                HolooVisibleStock = 12m,
                SchemaVersion = "H1-6",
                ImportedAt = now,
            });
            memory.UpsertCustomer(new ShadowCustomer
            {
                CustomerCode = "C100",
                CustomerName = "رضا",
                CustomerFamily = "تستی",
                Mobile = "۰۹۱۲۳۴۵۶۷۸۹",
                SchemaVersion = "H1-6",
                ImportedAt = now,
            });

            // Deleted -> skipped
            memory.UpsertInvoice(new ShadowInvoice
            {
                InvoiceCode = "INV-DEL",
                InvoiceType = "1",
                InvoiceDate = "2026-11-26T10:00:00Z",
                CustomerCode = "C100",
                IsDeleted = true,
                Items = new[] { new ShadowInvoiceItem { LineIndex = 1, ProductCode = "P100", Quantity = 1m, UnitPrice = 4_500_000m } },
                SchemaVersion = "H1-6",
                ImportedAt = now,
            });

            // Purchase (Fac_Type=2) -> skipped
            memory.UpsertInvoice(new ShadowInvoice
            {
                InvoiceCode = "INV-BUY",
                InvoiceType = "2",
                InvoiceDate = "2026-11-26T11:00:00Z",
                CustomerCode = "C100",
                Items = new[] { new ShadowInvoiceItem { LineIndex = 1, ProductCode = "P100", Quantity = 5m, UnitPrice = 3_200_000m } },
                SchemaVersion = "H1-6",
                ImportedAt = now,
            });

            // Valid older sale (Jalali date)
            memory.UpsertInvoice(new ShadowInvoice
            {
                InvoiceCode = "INV-OLD",
                InvoiceType = "1",
                InvoiceDate = "1405/08/10",
                CustomerCode = null,
                TotalAmount = 4_500_000m,
                Items = new[] { new ShadowInvoiceItem { LineIndex = 1, ProductCode = "P100", Quantity = 1m, UnitPrice = 4_500_000m } },
                SchemaVersion = "H1-6",
                ImportedAt = now,
            });

            // Valid newest sale with discount
            memory.UpsertInvoice(new ShadowInvoice
            {
                InvoiceCode = "INV-NEW",
                InvoiceType = "1",
                InvoiceDate = "2026-11-26T14:00:00Z",
                CustomerCode = "C100",
                TotalAmount = 8_500_000m,
                DiscountAmount = 500_000m,
                Items = new[]
                {
                    new ShadowInvoiceItem { LineIndex = 1, ProductCode = "P100", Quantity = 2m, UnitPrice = 4_500_000m },
                },
                SchemaVersion = "H1-6",
                ImportedAt = now,
            });

            var options = new HolooReviewImportOptions(SampleStoreId, SampleDeviceId, MaxRecentInvoices: 10);
            var batch1 = HolooInvoiceReviewImporter.PrepareRecentInvoicesForReview(memory, options, durable, now);

            Assert.Equal(1, batch1.SkippedDeletedCount);
            Assert.Equal(1, batch1.SkippedNonSaleCount);
            Assert.Equal(2, batch1.ImportedInvoices.Count);

            // Newest invoice must appear first
            var first = batch1.ImportedInvoices[0];
            Assert.Equal("INV-NEW", first.InvoiceCode);
            Assert.Equal("REVIEW", first.ConsumedReview.QueueStatus);
            Assert.Equal("EXTRACTED", first.ConsumedReview.SourceState);
            Assert.Null(first.ConsumedReview.DisplayNumber);
            Assert.Equal(8_500_000L, first.ConsumedReview.PayableRials);
            Assert.Equal("ورود از هلو", first.Provenance.OriginBadgeFa);
            Assert.Equal("+989123456789", first.Provenance.CustomerPhoneResolved);
            Assert.True(first.Provenance.IsImportedReadOnly);
            Assert.Contains(first.AttentionSummaries, static a => a.Contains("HOLOO_PAYABLE_SUBTOTAL_DIFF"));

            // Re-validate raw JSON independently via Core CanonicalInvoiceConsumer
            var reconsumed = CanonicalInvoiceConsumer.ConsumeForReview(first.CanonicalInvoiceJson);
            Assert.Equal(first.ReviewId, CanonicalJson.Sha256Hex(reconsumed.Source));

            // Older invoice with missing customer falls back safely to +980000000000 + OPERATOR_PHONE_REQUIRED
            var second = batch1.ImportedInvoices[1];
            Assert.Equal("INV-OLD", second.InvoiceCode);
            Assert.Null(second.Provenance.CustomerPhoneResolved);
            Assert.Contains(second.AttentionSummaries, static a => a.Contains("OPERATOR_PHONE_REQUIRED"));

            // Record idempotency and verify re-run skips already imported invoices
            HolooInvoiceReviewImporter.MarkImported(durable, SampleStoreId, batch1.ImportedInvoices);
            Assert.True(durable.HasInvoiceReviewImport(SampleStoreId, "INV-NEW"));
            Assert.Equal(2, durable.ListInvoiceReviewImports(SampleStoreId).Count);

            var batch2 = HolooInvoiceReviewImporter.PrepareRecentInvoicesForReview(memory, options, durable, now);
            Assert.Empty(batch2.ImportedInvoices);
            Assert.Equal(2, batch2.SkippedAlreadyImportedCount);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    [Fact]
    public void HolooProductCatalogExporter_Marks_Unverified_Stock_And_Never_Promotes_BuyPrice()
    {
        var memory = new HolooShadowStore { SchemaVersion = "H1-6" };
        var now = DateTimeOffset.Parse("2026-11-27T09:00:00Z");

        // Product 1: visible Holoo stock = 25, BuyPrice = 400k, no sale price -> StockUnverified=true, InitialStock=0, UnitPrice=0
        memory.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P-BUYONLY",
            ProductName = "شیر برقی آزمایشی",
            BuyPrice = 400_000m,
            ExplicitSalePrice = null,
            LastSoldPrice = null,
            HolooVisibleStock = 25m,
            MainGroupCode = "01",
            MainGroupName = "تجهیزات",
            UnitName = "عدد",
            StockUnverified = true,
            SchemaVersion = "H1-6",
            ImportedAt = now,
        });

        // Product 2: physically verified -> StockUnverified=false, InitialStock=18000, no UNCONFIRMED_STOCK
        memory.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P-VERIFIED",
            ProductName = "پمپ تأییدشده",
            BuyPrice = 1_000_000m,
            ExplicitSalePrice = 1_350_000m,
            HolooVisibleStock = 30m,
            StockUnverified = false,
            VerifiedStock = 18m,
            StockVerifiedAt = now,
            StockVerifiedBy = "مجید",
            SchemaVersion = "H1-6",
            ImportedAt = now,
        });

        var exported = HolooProductCatalogExporter.ExportProducts(memory);
        Assert.Equal(2, exported.Count);

        var buyOnly = exported.Single(static e => e.SourceProductCode == "P-BUYONLY");
        Assert.True(buyOnly.StockUnverified);
        Assert.Equal("موجودی تأییدنشده", buyOnly.StockBadgeFa);
        Assert.Equal("ورود از هلو", buyOnly.OriginBadgeFa);
        Assert.Equal(0L, buyOnly.RegistrationInput.UnitPriceRials); // Never promotes BuyPrice
        Assert.Equal(400_000L, buyOnly.RegistrationInput.PurchasePriceRials);
        Assert.Equal(0L, buyOnly.RegistrationInput.InitialStockMillis); // Never trusts Holoo stock before verification
        Assert.Contains("UNCONFIRMED_STOCK", buyOnly.RegistrationInput.Specification ?? string.Empty);
        Assert.Contains(buyOnly.RegistrationInput.OperatorFields!, static f => f.Key == "stock_status" && f.Value == "unconfirmed");
        Assert.Contains(buyOnly.RegistrationInput.OperatorFields!, static f => f.Key == "holoo_visible_stock" && f.Value == "25");

        var verified = exported.Single(static e => e.SourceProductCode == "P-VERIFIED");
        Assert.False(verified.StockUnverified);
        Assert.Equal(1_350_000L, verified.RegistrationInput.UnitPriceRials);
        Assert.Equal(18_000L, verified.RegistrationInput.InitialStockMillis);
        Assert.DoesNotContain("UNCONFIRMED_STOCK", verified.RegistrationInput.Specification ?? string.Empty);
        Assert.Contains(verified.RegistrationInput.OperatorFields!, static f => f.Key == "stock_status" && f.Value == "confirmed");
    }

    [Fact]
    public void HolooConsentUiPolicy_Enforces_ReadOnly_Connection_Settings_And_Revocation()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-consent-{Guid.NewGuid():N}.db");
        try
        {
            var screen = HolooConsentUiPolicy.GetScreenModel();
            Assert.Equal("Q-C93-01", screen.Placement.QuestionId);
            Assert.Equal(HolooConsentPlacementMode.PendingPmResolution, screen.Placement.PlacementMode);
            Assert.Equal(4, screen.GuaranteesFa.Count);
            Assert.Contains(screen.TierOptionsFa, static t => t.Tier == HolooAccessTier.Tier1WindowsAdminProvisioning && t.IsRecommended);

            using var store = SqliteHolooShadowStore.OpenFile(dbPath);
            var settings = HolooConsentUiPolicy.CreateValidatedSettings(
                managerName: "علی مدیر",
                sqlInstanceName: @"LOCALHOST\HOLOO",
                databaseName: "HolooCopy",
                preferredTier: HolooAccessTier.Tier1WindowsAdminProvisioning,
                consentGranted: true,
                readOnlyConfirmed: true,
                now: DateTimeOffset.Parse("2026-11-27T10:00:00Z"));

            HolooConsentUiPolicy.SaveAndRecordConsent(store, settings);

            var loaded = store.GetConnectionSettings();
            Assert.NotNull(loaded);
            Assert.True(loaded!.ConsentGranted);
            Assert.True(loaded.ReadOnlyConfirmed);
            Assert.Equal("HolooCopy", loaded.DatabaseName);

            var cs = loaded.ToReadOnlyConnectionString();
            var parsedCs = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(cs);
            Assert.Equal(Microsoft.Data.SqlClient.ApplicationIntent.ReadOnly, parsedCs.ApplicationIntent);
            Assert.False(parsedCs.PersistSecurityInfo);
            Assert.Contains("Application Intent=ReadOnly", cs, StringComparison.OrdinalIgnoreCase);
            Assert.Single(store.ListConsents());

            var unconfirmed = loaded with { ReadOnlyConfirmed = false };
            Assert.Throws<HolooConsentRequiredException>(() => unconfirmed.ToReadOnlyConnectionString());

            var revoked = HolooConsentUiPolicy.RevokeSettings(store, DateTimeOffset.Parse("2026-11-27T11:00:00Z"));
            Assert.False(revoked.ConsentGranted);
            Assert.Throws<HolooConsentRequiredException>(() => revoked.ToReadOnlyConnectionString());
            Assert.All(store.ListConsents(), static c => Assert.True(c.Revoked));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    private static async Task ExecuteNonQueryAsync(SqliteConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }
}
