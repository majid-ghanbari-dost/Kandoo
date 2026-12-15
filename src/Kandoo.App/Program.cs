using System.Diagnostics;
using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>Application entry point. Handles --self-check before any UI is created.</summary>
public static class Program
{
    /// <summary>Runs the headless self-check: resolves Hub, starts it, performs owner-session call.</summary>
    /// <param name="args">--self-check [resultFile]. If resultFile is given, the result line is
    /// also written to that file.</param>
    /// <returns>0 on success, 1 on failure.</returns>
#if WINDOWS
    [global::System.STAThreadAttribute]
#endif
    public static int Main(string[] args)
    {
#if WINDOWS
        WindowsStartupDiagnostics.Register();
        WindowsStartupDiagnostics.Write("program.main.entered");
#endif
        // HOTFIX-1 / M-007: the headless smoke runs BEFORE any MAUI or WinUI object exists, so
        // `Kandoo.App.exe --self-check <file>` works on a fresh install with no UI thread.
        // Capture mode (dispatch 2026-12-01, C-AND-CUST; issue #120): the CI-only env var
        // KANDOO_CAPTURE_SCREENS=1|invoices|detail|banner|empty|login|locked places the first
        // window on the requested customer screen so scripts/Capture-CustomerScreens.ps1 can
        // screenshot the REAL app
        // (same harness pattern as KANDOO_FORCE_SETUP / KANDOO_THEME from PR #100). Role
        // policy is untouched — Windows stays Store-only.
        var captureMode = Environment.GetEnvironmentVariable("KANDOO_CAPTURE_SCREENS");
        if (!string.IsNullOrEmpty(captureMode))
        {
            var placement = captureMode.ToLowerInvariant() switch
            {
                "detail" => CustomerCaptureScreen.Detail,
                "banner" => CustomerCaptureScreen.InvoicesBanner,
                "empty" => CustomerCaptureScreen.InvoicesEmpty,
                "login" => CustomerCaptureScreen.Login,
                "locked" => CustomerCaptureScreen.Locked,
                _ => CustomerCaptureScreen.Invoices
            };
            CustomerScreenCaptureContext.Activate(placement);
        }

        if (args.Length >= 1 && args[0] == "--self-check")
        {
            return RunSelfCheck(args.Length >= 2 ? args[1] : null);
        }

#if WINDOWS
        // Normal Windows startup. DISABLE_XAML_GENERATED_MAIN (Kandoo.App.csproj) removes the
        // SDK-generated Main, so this method must start the WinUI application itself, exactly as
        // the generated one did — otherwise the host is built and the process exits with no
        // message loop, and the installed app would never show a window.
        try
        {
            WindowsStartupDiagnostics.Write("winrt.comwrappers.initialize.begin");
            global::WinRT.ComWrappersSupport.InitializeComWrappers();
            WindowsStartupDiagnostics.Write("winrt.comwrappers.initialize.completed");
            global::Microsoft.UI.Xaml.Application.Start(callbackParams =>
            {
                try
                {
                    _ = callbackParams; // unused, but required by the callback signature
                    WindowsStartupDiagnostics.Write("winui.application.start.callback.entered");
                    var context = new global::Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                        global::Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread());
                    global::System.Threading.SynchronizationContext.SetSynchronizationContext(context);
                    _ = new Kandoo.App.WinUI.App();
                    WindowsStartupDiagnostics.Write("winui.app.constructed");
                }
                catch (Exception exception)
                {
                    WindowsStartupDiagnostics.Write("winui.application.start.callback.failed", exception);
                    throw;
                }
            });
            WindowsStartupDiagnostics.Write("winui.application.start.returned");
            return 0;
        }
        catch (Exception exception)
        {
            WindowsStartupDiagnostics.Write("program.windows.startup.failed", exception);
            return 1;
        }
#else
        // Android keeps the SDK-generated entry point (the define is Windows-only), so this
        // branch is not the real startup path there.
        _ = MauiProgram.CreateMauiApp();
        return 0;
#endif
    }

    private static int RunSelfCheck(string? resultFile)
    {
        string? scratchDirectory = null;
        try
        {
            // Resolve Hub path using HubLocator.
            var appFolder = Path.GetDirectoryName(Environment.ProcessPath) ?? string.Empty;
            var hubExe = HubLocator.ResolveHubExe(appFolder);
            var hubDir = Path.GetDirectoryName(hubExe) ?? string.Empty;

            // Generate bootstrap proof and pick a free port.
            var bootstrapProof = Guid.NewGuid().ToString("D");
            var hubPort = GetFreePort();
            var hubBaseUrl = $"http://localhost:{hubPort}";

            // Start Hub.exe.
            var startInfo = new ProcessStartInfo
            {
                FileName = hubExe,
                WorkingDirectory = hubDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            // Never let the diagnostic write to the installed Hub directory or the owner's DB.
            scratchDirectory = Path.Combine(Path.GetTempPath(), "kandoo-selfcheck-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratchDirectory);
            startInfo.EnvironmentVariables["ConnectionStrings__HubSqlite"] =
                SetupHubDataPath.ConnectionString(Path.Combine(scratchDirectory, "hub.db"));
            startInfo.EnvironmentVariables["Hub__Backup__Enabled"] = "false";
            startInfo.EnvironmentVariables["Hub__OwnerBootstrapProof"] = bootstrapProof;
            startInfo.EnvironmentVariables["ASPNETCORE_URLS"] = hubBaseUrl;

            using var hubProcess = Process.Start(startInfo);
            if (hubProcess is null)
            {
                var fail = "KANDOO_SETUP_FAIL Kandoo.Hub.exe را راه‌اندازی نکرد.";
                WriteResult(resultFile, fail);
                Console.WriteLine(fail);
                return 1;
            }

            try
            {
                // Wait for Hub to become available.
                using var httpClient = new System.Net.Http.HttpClient
                {
                    BaseAddress = new System.Uri(hubBaseUrl + "/")
                };
                var deadline = DateTimeOffset.UtcNow.Add(TimeSpan.FromSeconds(30));
                var hubHealthy = false;
                while (DateTimeOffset.UtcNow < deadline)
                {
                    if (hubProcess.HasExited)
                    {
                        var fail = $"KANDOO_SETUP_FAIL Kandoo.Hub.exe exited with code {hubProcess.ExitCode} before becoming healthy.";
                        WriteResult(resultFile, fail);
                        Console.WriteLine(fail);
                        return 1;
                    }

                    try
                    {
                        using var health = httpClient.GetAsync("/health").GetAwaiter().GetResult();
                        if (health.IsSuccessStatusCode)
                        {
                            hubHealthy = true;
                            break;
                        }
                    }
                    catch { /* Hub not yet available; keep waiting. */ }
                    Thread.Sleep(500);
                }

                if (!hubHealthy)
                {
                    var fail = $"KANDOO_SETUP_FAIL Hub did not answer /health on {hubBaseUrl} within 30 s.";
                    WriteResult(resultFile, fail);
                    Console.WriteLine(fail);
                    return 1;
                }

                // Perform owner-session call.
                var storeId = Guid.NewGuid();
                var hubDeviceId = Guid.NewGuid();
                var ownerUserId = Guid.NewGuid();

                var ownerSessionBody = new
                {
                    hub_device_id = hubDeviceId,
                    owner_user_id = ownerUserId,
                    bootstrap_proof = bootstrapProof
                };
                using var request = new System.Net.Http.HttpRequestMessage(
                    System.Net.Http.HttpMethod.Post, $"/v1/stores/{storeId}/owner-sessions");
                request.Content = new System.Net.Http.StringContent(
                    System.Text.Json.JsonSerializer.Serialize(ownerSessionBody),
                    System.Text.Encoding.UTF8,
                    "application/json");

                using var response = httpClient.SendAsync(request).GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                {
                    var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var fail = $"KANDOO_SETUP_FAIL نشست مالک ایجاد نشد (HTTP {(int)response.StatusCode}): {body}";
                    WriteResult(resultFile, fail);
                    Console.WriteLine(fail);
                    return 1;
                }

            }
            finally
            {
                // M-007 §4: never leave a Hub behind, including on every failure path above.
                StopHub(hubProcess);
            }

            var ok = $"KANDOO_SETUP_OK port={hubPort}";
            WriteResult(resultFile, ok);
            Console.WriteLine(ok);
            return 0;
        }
        catch (Exception exception)
        {
            var fail = $"KANDOO_SETUP_FAIL {exception.Message}";
            WriteResult(resultFile, fail);
            Console.WriteLine(fail);
            return 1;
        }
        finally
        {
            if (scratchDirectory is not null)
            {
                try { Directory.Delete(scratchDirectory, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Stops the Hub process tree started by the self-check. Best-effort by design.</summary>
    private static void StopHub(Process hubProcess)
    {
        try
        {
            if (!hubProcess.HasExited)
            {
                hubProcess.Kill(entireProcessTree: true);
                hubProcess.WaitForExit(10_000);
            }
        }
        catch
        {
            // Best-effort: the caller's smoke script also sweeps stray Kandoo.Hub processes.
        }
    }

    private static void WriteResult(string? resultFile, string line)
    {
        Console.WriteLine(line);
        if (!string.IsNullOrEmpty(resultFile))
        {
            try
            {
                File.WriteAllText(resultFile, line);
            }
            catch
            {
                // Best-effort; stdout is the primary channel.
            }
        }
    }

    private static int GetFreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(
            System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
