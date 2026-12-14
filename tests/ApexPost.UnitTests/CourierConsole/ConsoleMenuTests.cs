using System.Net;
using System.Net.Sockets;
using System.Text;
using ApexPost.Courier.Console.Models;
using ApexPost.Courier.Console.Services;
using ApexPost.Courier.Console.UI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace ApexPost.UnitTests.CourierConsole;

/// <summary>
/// Drives the courier console menu with scripted keyboard input. Console.In/Out are process-wide, so these tests
/// share one collection and run one after another. Input ends with end-of-file, which the menu treats as "exit".
/// </summary>
[Collection("Console redirection")]
public sealed class ConsoleMenuTests
{
    private readonly Mock<ITokenStorage> _tokens = new();
    private readonly Mock<ISyncService> _sync = new();
    private readonly Mock<ICourierDatabase> _db = new();
    private readonly Mock<IApiEndpointResolver> _endpoint = new();

    public ConsoleMenuTests()
    {
        _endpoint.SetupGet(e => e.BaseAddress).Returns(new Uri("http://localhost:1"));
        _sync.SetupGet(s => s.CurrentStatus).Returns(SyncState.Idle);
        _db.Setup(d => d.GetPendingScansAsync()).ReturnsAsync(new List<LocalScanDocument>());
        _db.Setup(d => d.ListAllScansAsync()).ReturnsAsync(new List<LocalScanDocument>());
    }

    private static LocalScanDocument Scan(string tracking = "APX-20250101") =>
        LocalScanDocument.Create(tracking, ScanType.Pickup, "COURIER-001", "Depot A", DateTimeOffset.UtcNow, "note");

    private static string Jwt(string payloadJson)
    {
        static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{B64("{\"alg\":\"none\"}")}.{B64(payloadJson)}.sig";
    }

    private ConsoleMenu CreateMenu() => new(
        Mock.Of<IServiceProvider>(), NullLogger<ConsoleMenu>.Instance, _tokens.Object, _endpoint.Object,
        _sync.Object, _db.Object, Options.Create(new CourierOptions { AutoSyncIntervalSeconds = 3600 }))
    {
        // The scripted input answers "press any key" with a line; never wait on the real console (it would hang in a terminal).
        PressAnyKey = () => System.Console.ReadLine()
    };

    private void SignedInAs(string courierId = "COURIER-001")
    {
        _tokens.Setup(t => t.HasValidTokenAsync()).ReturnsAsync(true);
        _tokens.Setup(t => t.GetTokenAsync()).ReturnsAsync(new TokenData { CourierId = courierId, Role = "Courier", AccessToken = "x" });
    }

    private async Task<string> RunAsync(string input)
    {
        var oldIn = System.Console.In;
        var oldOut = System.Console.Out;
        var output = new StringWriter();
        try
        {
            System.Console.SetIn(new StringReader(input));
            System.Console.SetOut(output);
            await CreateMenu().RunAsync();
        }
        finally
        {
            System.Console.SetIn(oldIn);
            System.Console.SetOut(oldOut);
        }
        return output.ToString();
    }

    [Fact]
    public async Task Logged_out_menu_rejects_bad_input_without_storing_a_token()
    {
        // invalid option, login with empty id, login with invalid role, empty paste, paste that is not a JWT, exit
        var output = await RunAsync("9\n1\n\n1\nCOURIER-001\nBoss\n2\n\n2\nnot-a-jwt\n\n3\n");

        Assert.Contains("Invalid option", output);
        Assert.Contains("Courier ID is required", output);
        Assert.Contains("Role must be", output);
        Assert.Contains("No token provided", output);
        Assert.Contains("Invalid JWT format", output);
        _tokens.Verify(t => t.StoreTokenAsync(It.IsAny<TokenData>()), Times.Never);
    }

    [Fact]
    public async Task Pasting_a_valid_token_signs_the_courier_in()
    {
        var jwt = Jwt("{\"courierId\":\"COURIER-002\",\"role\":\"Admin\"}");
        var output = await RunAsync($"2\n{jwt}\n\n");

        Assert.Contains("Token stored for COURIER-002 (Admin)", output);
        _tokens.Verify(t => t.StoreTokenAsync(It.Is<TokenData>(d => d.CourierId == "COURIER-002" && d.Role == "Admin")), Times.Once);
    }

    [Fact]
    public async Task Pasting_a_token_with_a_broken_payload_reports_the_error()
    {
        var output = await RunAsync("2\naaa.%%%.ccc\n\n");

        Assert.Contains("Error parsing token", output);
        _tokens.Verify(t => t.StoreTokenAsync(It.IsAny<TokenData>()), Times.Never);
    }

    [Fact]
    public async Task Login_stores_the_token_returned_by_the_api()
    {
        using var server = LocalServer.Start(HttpStatusCode.OK, "{\"access_token\":\"abc.def.ghi\",\"token_type\":\"Bearer\",\"expires_in\":3600}");
        _endpoint.SetupGet(e => e.BaseAddress).Returns(server.BaseAddress);

        var output = await RunAsync("1\nCOURIER-001\nCourier\n\n");

        Assert.Contains("Token obtained and stored for COURIER-001", output);
        _tokens.Verify(t => t.StoreTokenAsync(It.Is<TokenData>(d => d.AccessToken == "abc.def.ghi" && d.ExpiresIn == 3600)), Times.Once);
    }

    [Fact]
    public async Task Login_shows_the_status_when_the_api_refuses()
    {
        using var server = LocalServer.Start(HttpStatusCode.Unauthorized, "denied");
        _endpoint.SetupGet(e => e.BaseAddress).Returns(server.BaseAddress);

        var output = await RunAsync("1\nCOURIER-001\n\n");

        Assert.Contains("Failed to obtain token: Unauthorized", output);
        _tokens.Verify(t => t.StoreTokenAsync(It.IsAny<TokenData>()), Times.Never);
    }

    [Fact]
    public async Task Login_reports_an_error_when_the_api_cannot_be_reached()
    {
        var dead = LocalServer.FreePort();
        _endpoint.SetupGet(e => e.BaseAddress).Returns(new Uri($"http://localhost:{dead}"));

        var output = await RunAsync("1\nCOURIER-001\nCourier\n\n");

        Assert.Contains("Error:", output);
        _tokens.Verify(t => t.StoreTokenAsync(It.IsAny<TokenData>()), Times.Never);
    }

    [Fact]
    public async Task Signed_in_menu_validates_scan_input_and_saves_a_good_scan()
    {
        SignedInAs();
        // invalid option; scan without tracking; scan without location; good scan; pending; sync status; list all; exit
        var output = await RunAsync("9\n1\n\n1\nAPX-20250101\n1\nCOURIER-001\n\n1\nAPX-20250102\n3\n\nDepot B\nleft at door\n2\n3\n5\n7\n");

        Assert.Contains("Loaded existing token for COURIER-001", output);
        Assert.Contains("Invalid option", output);
        Assert.Contains("Tracking number is required", output);
        Assert.Contains("Location is required", output);
        Assert.Contains("Scan saved locally", output);
        _db.Verify(d => d.AddScanAsync(It.Is<LocalScanDocument>(s => s.TrackingNumber == "APX-20250102" && s.ScanType == ScanType.Delivered)), Times.Once);
    }

    [Fact]
    public async Task A_scan_with_a_bad_tracking_number_is_reported_not_saved()
    {
        SignedInAs();
        var output = await RunAsync("1\nBAD-1\n1\n\nDepot A\n\n7\n");

        Assert.Contains("Error:", output);
        _db.Verify(d => d.AddScanAsync(It.IsAny<LocalScanDocument>()), Times.Never);
    }

    [Fact]
    public async Task Pending_and_all_scans_are_listed()
    {
        SignedInAs();
        var scan = Scan();
        _db.Setup(d => d.GetPendingScansAsync()).ReturnsAsync(new List<LocalScanDocument> { scan });
        _db.Setup(d => d.ListAllScansAsync()).ReturnsAsync(new List<LocalScanDocument> { scan });

        var output = await RunAsync("2\n\n5\n\n7\n");

        Assert.Contains("Total: 1 pending scan(s)", output);
        Assert.Contains("Total: 1 scan(s)", output);
    }

    [Fact]
    public async Task Sync_status_shows_the_offline_banner()
    {
        SignedInAs();
        _sync.SetupGet(s => s.CurrentStatus).Returns(SyncState.Offline);

        var output = await RunAsync("3\n\n7\n");

        Assert.Contains("working offline (no network connection)", output);
        Assert.Contains("Connectivity: Offline", output);
    }

    [Fact]
    public async Task Manual_sync_reports_success_and_failure()
    {
        SignedInAs();
        _sync.SetupSequence(s => s.SyncPendingScansAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SyncResult { ScansSynced = 2 })
            .ReturnsAsync(new SyncResult { ScansFailed = 1, ErrorMessage = "boom" });

        var output = await RunAsync("4\n\n4\n\n7\n");

        Assert.Contains("Sync completed: 2 synced", output);
        Assert.Contains("Sync failed: boom", output);
        _sync.Verify(s => s.SyncPendingScansAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Logout_clears_the_stored_token()
    {
        SignedInAs();

        var output = await RunAsync("6\n3\n");

        Assert.Contains("Logged out successfully", output);
        _tokens.Verify(t => t.ClearTokenAsync(), Times.Once);
    }

    [Fact]
    public async Task A_rejected_session_sends_the_courier_back_to_the_login_menu()
    {
        _tokens.SetupSequence(t => t.HasValidTokenAsync()).ReturnsAsync(true).ReturnsAsync(false);
        _tokens.Setup(t => t.GetTokenAsync()).ReturnsAsync(new TokenData { CourierId = "COURIER-001", Role = "Courier", AccessToken = "x" });

        var output = await RunAsync("7\n3\n");

        Assert.Contains("Session expired or rejected by the server (401)", output);
        Assert.Contains("Not logged in", output);
    }

    /// <summary>Tiny loopback HTTP server that answers every request with one canned response.</summary>
    private sealed class LocalServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        public Uri BaseAddress { get; }

        private LocalServer(int port, HttpStatusCode status, string body)
        {
            BaseAddress = new Uri($"http://localhost:{port}");
            _listener.Prefixes.Add($"http://localhost:{port}/");
            _listener.Start();
            _ = Task.Run(async () =>
            {
                try
                {
                    while (_listener.IsListening)
                    {
                        var ctx = await _listener.GetContextAsync();
                        var bytes = Encoding.UTF8.GetBytes(body);
                        ctx.Response.StatusCode = (int)status;
                        ctx.Response.ContentType = "application/json";
                        await ctx.Response.OutputStream.WriteAsync(bytes);
                        ctx.Response.Close();
                    }
                }
                catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
                {
                    // listener stopped: test finished
                }
            });
        }

        public static LocalServer Start(HttpStatusCode status, string body) => new(FreePort(), status, body);

        public static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            var port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        public void Dispose() => _listener.Close();
    }
}

public sealed class LocalScanDocumentValidationTests
{
    [Theory]
    [InlineData("APX-123")]
    [InlineData("apx-20250101")]
    [InlineData("APX-202501011")]
    [InlineData("XYZ-20250101")]
    public void Create_rejects_a_tracking_number_in_the_wrong_format(string tracking)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            LocalScanDocument.Create(tracking, ScanType.Pickup, "COURIER-001", "Depot", DateTimeOffset.UtcNow));
        Assert.Contains("APX-NNNNNNNN", ex.Message);
    }

    [Fact]
    public void Create_accepts_a_well_formed_tracking_number_with_surrounding_spaces()
    {
        var scan = LocalScanDocument.Create(" APX-20250101 ", ScanType.Pickup, "COURIER-001", "Depot", DateTimeOffset.UtcNow);
        Assert.Equal("APX-20250101", scan.TrackingNumber);
    }
}
