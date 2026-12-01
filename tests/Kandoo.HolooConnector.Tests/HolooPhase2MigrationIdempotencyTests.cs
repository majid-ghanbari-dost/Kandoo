using Microsoft.Data.Sqlite;
using Xunit;

namespace Kandoo.HolooConnector.Tests;

/// <summary>
/// Migration/version and idempotency coverage for C-93 Phase 2
/// (incremental sync + shadow-store persistence) that was not exercised by the
/// existing Phase 2 / follow-up suites.
///
/// Gaps closed here (C-HOLOO, dispatch 2026-12-01 round 1):
///  1. A fresh <see cref="HolooIncrementalSync"/> resuming purely from the durable
///     <see cref="SqliteHolooShadowStore"/> checkpoint after a process restart
///     (the "restart resume" branch of SyncAsync), with zero duplicated rows.
///  2. Re-running sync after a restart with newly-arrived rows imports ONLY the
///     delta, leaving operator-verified stock on untouched rows intact.
///  3. An empty delta run is a no-op: marker stays monotonic, marker-filtered rows
///     (products/customers/invoices) are not rewritten, checkpoint records the run
///     honestly; dimension tables (units/groups/warehouse types) are full-re-read by
///     design and re-upsert by key without duplicating.
///  4. A same-version structural (fingerprint) drift forces a full re-read even
///     though the Holoo schema version marker is unchanged.
///  5. Opening a legacy pre-Phase-2 database creates the newer shadow tables
///     (schema history, invoice review imports, consent/connection settings).
///
/// All fixtures are synthetic SQLite snapshots that mirror the real Holoo H1-6
/// table shapes. No connection to a real Holoo installation is ever made and
/// nothing in this file writes to Holoo.
/// </summary>
public sealed class HolooPhase2MigrationIdempotencyTests
{
    private static readonly Guid SampleStoreId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static readonly DateTimeOffset T0 = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);

    private const string SeedSql = """
        INSERT INTO UNIT (Unit_Code, Unit_Name, Endeditdate) VALUES ('1', 'عدد', '2026-11-01T08:00:00Z');
        INSERT INTO M_GROUP (M_groupcode, M_groupname, Type_Anbar_C, Endeditdate) VALUES ('01', 'پمپ', '1', '2026-11-01T08:00:00Z');
        INSERT INTO S_GROUP (M_groupcode, S_groupcode, S_groupname, Endeditdate) VALUES ('01', '02', 'پمپ آب', '2026-11-01T08:00:00Z');
        INSERT INTO TYPE_ANB (Type_Anbar_C, Type_Anbar_N) VALUES ('1', 'انبار مرکزی');
        INSERT INTO ARTICLE (A_Code, A_Name, Buy_Price, Sel_Price, Exist, VahedCode, Endeditdate, IsActive, "Delete")
        VALUES ('0102001', 'پمپ تست مصنوعی', 500000, 750000, 14, '1', '2026-11-04T10:00:00Z', 1, 0);
        INSERT INTO CUSTOMER (C_Code, C_Name, C_Mobile, Endeditdate, "Delete")
        VALUES ('C100', 'علی', '09123456789', '2026-11-01T12:00:00Z', 0);
        INSERT INTO FACTURE (Fac_Code, Fac_Type, Fac_Date, C_Code, Sum_Price, Takhfif, "Delete")
        VALUES ('F9001', 1, '2026-11-01T15:00:00Z', 'C100', 750000, 0, 0);
        INSERT INTO FACTART (Fac_Code, A_Index, A_Code, Few_Article, Sel_Price, Buy_Price)
        VALUES ('F9001', 1, '0102001', 1, 750000, 500000);
        """;

    [Fact]
    public async Task FreshSyncInstance_Resumes_From_Durable_Checkpoint_After_Restart_With_No_Duplicates()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-phase2-resume-{Guid.NewGuid():N}.db");
        try
        {
            await using var holooConn = new SqliteConnection("Data Source=:memory:");
            await holooConn.OpenAsync();
            SqliteSyntheticHolooSource.CreateRealH16Schema(holooConn);
            await ExecuteNonQueryAsync(holooConn, SeedSql);
            var source = new SqliteSyntheticHolooSource(holooConn);

            using (var durable = SqliteHolooShadowStore.OpenFile(dbPath))
            {
                var sync1 = new HolooIncrementalSync(new HolooShadowStore());
                var run1 = await sync1.SyncAsync(source, durable, T0);
                Assert.Equal(HolooSyncMode.Full, run1.SyncMode);
                Assert.Equal("H1-6", run1.SchemaVersion);
                Assert.Equal(1, run1.ProductsImported);
                Assert.Equal("2026-11-04T10:00:00Z", run1.NextSyncMarker);
            }

            // Simulate a full process restart: a brand-new sync instance with an empty
            // in-memory store. Only the durable file is allowed to carry state.
            using (var durable2 = SqliteHolooShadowStore.OpenFile(dbPath))
            {
                var sync2 = new HolooIncrementalSync(new HolooShadowStore());
                var run2 = await sync2.SyncAsync(source, durable2, T0.AddMinutes(30));

                Assert.Equal(HolooSyncMode.Delta, run2.SyncMode);
                Assert.Equal(0, run2.ProductsImported);
                Assert.Equal(0, run2.CustomersImported);
                Assert.Equal(0, run2.InvoicesImported);
                Assert.Equal("2026-11-04T10:00:00Z", run2.PreviousSyncMarker);
                Assert.Equal("2026-11-04T10:00:00Z", run2.NextSyncMarker);

                Assert.Single(durable2.ListProducts());
                Assert.Equal(T0, durable2.ListProducts()[0].ImportedAt); // untouched rows are not rewritten
                Assert.Single(durable2.ListCustomers());
                Assert.Single(durable2.ListInvoices());
                Assert.Single(durable2.ListInvoices()[0].Items);
                Assert.Single(durable2.ListUnits());
                Assert.Equal(2, durable2.ListProductGroups().Count);
                Assert.Single(durable2.ListWarehouseTypes());

                // Append-only audit tables grow by exactly one row per inspection/run.
                Assert.Equal(2, durable2.ListSchemaHistory().Count);
            }

            SqliteConnection.ClearAllPools();
            await using var raw = new SqliteConnection($"Data Source={dbPath}");
            await raw.OpenAsync();
            Assert.Equal(1L, await CountRowsAsync(raw, "holoo_shadow_products"));
            Assert.Equal(1L, await CountRowsAsync(raw, "holoo_shadow_customers"));
            Assert.Equal(1L, await CountRowsAsync(raw, "holoo_shadow_invoices"));
            Assert.Equal(1L, await CountRowsAsync(raw, "holoo_shadow_invoice_items"));
            Assert.Equal(1L, await CountRowsAsync(raw, "holoo_shadow_units"));
            Assert.Equal(2L, await CountRowsAsync(raw, "holoo_shadow_product_groups"));
            Assert.Equal(1L, await CountRowsAsync(raw, "holoo_shadow_warehouse_types"));
            Assert.Equal(2L, await CountRowsAsync(raw, "holoo_schema_history"));
            Assert.Equal(2L, await CountRowsAsync(raw, "holoo_sync_checkpoints"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task ReRun_After_Restart_With_New_Rows_Imports_Only_Delta_And_Keeps_Verified_Stock()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-phase2-delta-restart-{Guid.NewGuid():N}.db");
        try
        {
            await using var holooConn = new SqliteConnection("Data Source=:memory:");
            await holooConn.OpenAsync();
            SqliteSyntheticHolooSource.CreateRealH16Schema(holooConn);
            await ExecuteNonQueryAsync(holooConn, SeedSql);
            var source = new SqliteSyntheticHolooSource(holooConn);

            using (var durable = SqliteHolooShadowStore.OpenFile(dbPath))
            {
                var sync1 = new HolooIncrementalSync(new HolooShadowStore());
                var run1 = await sync1.SyncAsync(source, durable, T0);
                Assert.Equal(HolooSyncMode.Full, run1.SyncMode);
                durable.ConfirmProductStock("0102001", 6m, "مدیر", T0.AddMinutes(1));
            }

            // New Holoo activity lands between restarts: one new product, nothing else.
            await ExecuteNonQueryAsync(holooConn, "PRAGMA query_only = OFF;");
            await ExecuteNonQueryAsync(holooConn, """
                INSERT INTO ARTICLE (A_Code, A_Name, Buy_Price, Sel_Price, Exist, VahedCode, Endeditdate, IsActive, "Delete")
                VALUES ('A9001', 'کالای جدید مصنوعی', 100000, 150000, 3, '1', '2026-11-06T09:00:00Z', 1, 0);
                """);
            await ExecuteNonQueryAsync(holooConn, "PRAGMA query_only = ON;");

            var t1 = T0.AddDays(2);
            using (var durable2 = SqliteHolooShadowStore.OpenFile(dbPath))
            {
                var sync2 = new HolooIncrementalSync(new HolooShadowStore());
                var run2 = await sync2.SyncAsync(source, durable2, t1);

                Assert.Equal(HolooSyncMode.Delta, run2.SyncMode);
                Assert.Equal(1, run2.ProductsImported);
                Assert.Equal(0, run2.CustomersImported);
                Assert.Equal(0, run2.InvoicesImported);
                Assert.Equal("2026-11-06T09:00:00Z", run2.NextSyncMarker);

                Assert.Equal(2, durable2.ListProducts().Count);

                var untouched = Assert.Single(durable2.ListProducts(), p => p.ProductCode == "0102001");
                Assert.False(untouched.StockUnverified); // operator verification survived the restart + delta
                Assert.Equal(6m, untouched.VerifiedStock);
                Assert.Equal("مدیر", untouched.StockVerifiedBy);

                var added = Assert.Single(durable2.ListProducts(), p => p.ProductCode == "A9001");
                Assert.True(added.StockUnverified); // fail-closed: new Holoo data is never trusted
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
                File.Delete(dbPath);
        }
    }

    [Fact]
    public async Task Delta_With_No_Changes_Is_A_NoOp_Marker_Stays_Monotonic()
    {
        await using var holooConn = new SqliteConnection("Data Source=:memory:");
        await holooConn.OpenAsync();
        SqliteSyntheticHolooSource.CreateRealH16Schema(holooConn);
        await ExecuteNonQueryAsync(holooConn, SeedSql);
        var source = new SqliteSyntheticHolooSource(holooConn);

        using var durable = SqliteHolooShadowStore.OpenInMemory();
        var sync = new HolooIncrementalSync(new HolooShadowStore());

        var run1 = await sync.SyncAsync(source, durable, T0);
        var run2 = await sync.SyncAsync(source, durable, T0.AddMinutes(10));

        Assert.Equal(HolooSyncMode.Delta, run2.SyncMode);
        Assert.Equal(0, run2.ProductsImported);
        Assert.Equal(0, run2.CustomersImported);
        Assert.Equal(0, run2.InvoicesImported);
        Assert.Equal(run1.NextSyncMarker, run2.NextSyncMarker);
        Assert.Equal(run1.NextSyncMarker, run2.PreviousSyncMarker);
        Assert.Equal(run1.SchemaFingerprint, run2.SchemaFingerprint);

        var checkpoint = durable.GetLatestCheckpoint("sqlite_synthetic");
        Assert.NotNull(checkpoint);
        Assert.Equal("delta", checkpoint!.SyncMode);
        Assert.Equal(0, checkpoint.ProductsImported);
        Assert.Equal(0, checkpoint.CustomersImported);
        Assert.Equal(0, checkpoint.InvoicesImported);

        // Dimension tables (units/groups/warehouse types) are full-re-read on every sync by
        // design and re-upserted by key: cardinality stays stable, no duplicates appear.
        Assert.Single(durable.ListUnits());
        Assert.Equal("عدد", durable.ListUnits()[0].UnitName);
        Assert.Equal(2, durable.ListProductGroups().Count);
        Assert.Single(durable.ListWarehouseTypes());
    }

    [Fact]
    public async Task Fingerprint_Drift_With_Unchanged_Version_Forces_Full_Reread()
    {
        await using var holooConn = new SqliteConnection("Data Source=:memory:");
        await holooConn.OpenAsync();
        SqliteSyntheticHolooSource.CreateRealH16Schema(holooConn);
        await ExecuteNonQueryAsync(holooConn, SeedSql);
        var source = new SqliteSyntheticHolooSource(holooConn);

        using var durable = SqliteHolooShadowStore.OpenInMemory();
        var sync = new HolooIncrementalSync(new HolooShadowStore());

        var run1 = await sync.SyncAsync(source, durable, T0);
        Assert.Equal(HolooSyncMode.Full, run1.SyncMode);
        var fingerprint1 = run1.SchemaFingerprint;

        // Same Holoo version (H1-6 still detectable via markers/required columns) but the
        // structural fingerprint changes -> delta must be refused, full re-read forced.
        await ExecuteNonQueryAsync(holooConn, "PRAGMA query_only = OFF;");
        await ExecuteNonQueryAsync(holooConn, "ALTER TABLE ARTICLE ADD COLUMN \"SyntheticExtra\" TEXT NULL;");
        await ExecuteNonQueryAsync(holooConn, "PRAGMA query_only = ON;");

        var run2 = await sync.SyncAsync(source, durable, T0.AddDays(1));

        Assert.Equal(HolooSyncMode.Full, run2.SyncMode);
        Assert.Equal("H1-6", run2.SchemaVersion);
        Assert.NotEqual(fingerprint1, run2.SchemaFingerprint);
        Assert.Equal(1, run2.ProductsImported); // full re-read, not a delta (delta would see nothing new)

        var checkpoint = durable.GetLatestCheckpoint("sqlite_synthetic");
        Assert.NotNull(checkpoint);
        Assert.Equal("full", checkpoint!.SyncMode);
        Assert.Equal(run2.SchemaFingerprint, checkpoint.SchemaFingerprint);
    }

    [Fact]
    public void Legacy_PrePhase2_Database_Open_Creates_Missing_Shadow_Tables()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"kandoo-phase2-legacy-{Guid.NewGuid():N}.db");
        try
        {
            using (var raw = new SqliteConnection($"Data Source={dbPath}"))
            {
                raw.Open();
                using var cmd = raw.CreateCommand();
                cmd.CommandText = """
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
                    """;
                cmd.ExecuteNonQuery();
            }

            using var store = SqliteHolooShadowStore.OpenFile(dbPath);

            // Pre-existing rows and migrated columns survive the open.
            var latest = store.GetLatestCheckpoint("csv_bundle");
            Assert.NotNull(latest);
            Assert.Equal(5, latest!.ProductsImported);
            Assert.Null(latest.ProductsMarker);

            // Tables introduced by later phases are created on open and are usable.
            Assert.Empty(store.ListSchemaHistory());
            Assert.Empty(store.ListInvoiceReviewImports(SampleStoreId));
            Assert.Null(store.GetConnectionSettings());
            Assert.Empty(store.ListConsents());

            var inspection = new HolooSchemaInspection(
                HolooSchemaVersion.Known("H1-6")!,
                "synthetic-fingerprint",
                TableCount: 10,
                ColumnCount: 40,
                MissingRequiredColumns: Array.Empty<string>(),
                IsCompatible: true,
                DetectionSource: "synthetic_test");
            store.RecordSchemaInspection("sqlite_synthetic", inspection, T0);

            var entry = Assert.Single(store.ListSchemaHistory());
            Assert.Equal("H1-6", entry.SchemaVersion);
            Assert.Equal("synthetic-fingerprint", entry.SchemaFingerprint);
            Assert.True(entry.IsCompatible);
            Assert.Equal("synthetic_test", entry.DetectionSource);

            var exported = store.ExportToMemoryStore();
            Assert.Equal("H1-6", exported.SchemaVersion);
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

    private static async Task<long> CountRowsAsync(SqliteConnection conn, string tableName)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        var result = await cmd.ExecuteScalarAsync();
        return Convert.ToInt64(result, System.Globalization.CultureInfo.InvariantCulture);
    }
}
