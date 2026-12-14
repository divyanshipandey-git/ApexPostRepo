using System.IdentityModel.Tokens.Jwt;
using ApexPost.Api.DTOs;
using ApexPost.Api.Extensions;
using ApexPost.Api.Services;
using ApexPost.Application.Abstractions.Repositories;
using ApexPost.Application.Services.Staff;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;
using ApexPost.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApexPost.Api.Tests;

/// <summary>POST /auth/login: only an active Administrator with the right password gets a token, and every failure looks the same.</summary>
public sealed class StaffLoginEndpointTests
{
    private const string Password = "Correct-Horse-Battery-1!";
    private static readonly Pbkdf2StaffPasswordHasher Hasher = new();

    private sealed class Staffs(params Staff[] items) : IStaffRepository
    {
        public Task<Staff?> GetByIdAsync(string id, CancellationToken ct = default) => Task.FromResult(items.FirstOrDefault(s => s.Id == id));
        public Task<IReadOnlyList<Staff>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Staff>>(items);
        public Task<IReadOnlyList<Staff>> GetByBranchAsync(string b, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Staff>>(items);
        public Task AddAsync(Staff s, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateAsync(Staff s, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class Credentials(string hash) : IStaffCredentialRepository
    {
        public Task AddPasswordHashAsync(string id, string h, CancellationToken ct = default) => Task.CompletedTask;
        public Task<string?> GetPasswordHashAsync(string id, CancellationToken ct = default) => Task.FromResult<string?>(hash);
    }

    private sealed class CapturingLogger : ILogger<StaffLoginRequest>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private static Staff Person(StaffRole role, bool active = true, string email = "admin@example.test")
    {
        var s = new Staff("STAFF-1", "Test Person", email, role, new BranchCode("AP001"));
        if (!active) s.Deactivate();
        return s;
    }

    private static Task<IResult> Login(
        Staff staff, string email, string password, CapturingLogger? log = null, LoginLockout? lockout = null, HttpResponse? response = null)
    {
        var auth = new StaffAuthenticationService(new Staffs(staff), new Credentials(Hasher.HashPassword(Password)), Hasher);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "unit-test-signing-key-that-is-long-enough-1234567890"
        }).Build();
        return StaffLoginEndpoint.LoginAsync(new StaffLoginRequest { Email = email, Password = password }, auth,
            new JwtTokenService(config), lockout ?? new LoginLockout(TimeProvider.System), response ?? new DefaultHttpContext().Response,
            log ?? (ILogger<StaffLoginRequest>)NullLogger<StaffLoginRequest>.Instance, CancellationToken.None);
    }

    [Fact]
    public async Task Correct_credentials_of_an_administrator_return_an_admin_token_for_that_staff_id()
    {
        var result = await Login(Person(StaffRole.Administrator), "admin@example.test", Password);

        var ok = Assert.IsType<Ok<TokenResponse>>(result).Value!;
        Assert.Equal(StaffLoginEndpoint.TokenLifetimeSeconds, ok.ExpiresIn);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(ok.AccessToken);
        Assert.Equal("STAFF-1", jwt.Subject);
        Assert.Contains(jwt.Claims, c => c.Type.EndsWith("role") && c.Value == "Admin");
    }

    [Theory]
    [InlineData("admin@example.test", "wrong-password")]
    [InlineData("nobody@example.test", Password)]
    public async Task Wrong_password_or_unknown_email_gives_the_same_401(string email, string password)
    {
        var result = await Login(Person(StaffRole.Administrator), email, password);

        AssertGeneric401(result);
    }

    private static void AssertGeneric401(IResult result)
    {
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, problem.StatusCode);
        Assert.Equal("Invalid e-mail or password.", problem.ProblemDetails.Detail);
    }

    [Theory]
    [InlineData(StaffRole.CounterClerk)]
    [InlineData(StaffRole.BranchManager)]
    [InlineData(StaffRole.Auditor)]
    public async Task A_valid_login_of_a_non_administrator_is_refused_with_the_same_401(StaffRole role)
    {
        var result = await Login(Person(role), "admin@example.test", Password);

        AssertGeneric401(result);
    }

    [Fact]
    public async Task An_inactive_administrator_is_refused()
    {
        var result = await Login(Person(StaffRole.Administrator, active: false), "admin@example.test", Password);

        AssertGeneric401(result);
    }

    [Fact]
    public async Task Neither_the_password_nor_the_email_is_written_to_the_log()
    {
        var log = new CapturingLogger();
        await Login(Person(StaffRole.Administrator), "admin@example.test", "wrong-password-xyz", log);
        await Login(Person(StaffRole.Administrator), "admin@example.test", Password, log);

        Assert.NotEmpty(log.Messages);
        Assert.DoesNotContain(log.Messages, m => m.Contains("wrong-password-xyz") || m.Contains(Password) || m.Contains("admin@example.test"));
    }
    private sealed class FakeClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static async Task FailFiveTimes(Staff staff, LoginLockout lockout)
    {
        for (var i = 0; i < LoginLockout.MaxFailures; i++)
        {
            AssertGeneric401(await Login(staff, "admin@example.test", "wrong-password", lockout: lockout));
        }
    }

    [Fact]
    public async Task Five_failed_sign_ins_lock_the_email_and_even_the_correct_password_gets_429_with_Retry_After()
    {
        var lockout = new LoginLockout(TimeProvider.System);
        var staff = Person(StaffRole.Administrator);
        await FailFiveTimes(staff, lockout);
        var response = new DefaultHttpContext().Response;

        var result = await Login(staff, "admin@example.test", Password, lockout: lockout, response: response);

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, problem.StatusCode);
        Assert.True(int.Parse(response.Headers.RetryAfter.ToString()) > 0);
    }

    [Fact]
    public async Task Four_failures_do_not_lock_and_a_success_resets_the_counter()
    {
        var lockout = new LoginLockout(TimeProvider.System);
        var staff = Person(StaffRole.Administrator);
        for (var i = 0; i < LoginLockout.MaxFailures - 1; i++)
        {
            AssertGeneric401(await Login(staff, "admin@example.test", "wrong-password", lockout: lockout));
        }

        Assert.IsType<Ok<TokenResponse>>(await Login(staff, "admin@example.test", Password, lockout: lockout));
        for (var i = 0; i < LoginLockout.MaxFailures - 1; i++)
        {
            AssertGeneric401(await Login(staff, "admin@example.test", "wrong-password", lockout: lockout));
        }

        Assert.IsType<Ok<TokenResponse>>(await Login(staff, "admin@example.test", Password, lockout: lockout));
    }

    [Fact]
    public async Task The_lock_ends_after_fifteen_minutes()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
        var lockout = new LoginLockout(clock);
        var staff = Person(StaffRole.Administrator);
        await FailFiveTimes(staff, lockout);
        Assert.NotNull(lockout.RemainingLock("admin@example.test"));

        clock.Advance(LoginLockout.LockDuration + TimeSpan.FromSeconds(1));

        Assert.Null(lockout.RemainingLock("admin@example.test"));
        Assert.IsType<Ok<TokenResponse>>(await Login(staff, "admin@example.test", Password, lockout: lockout));
    }

    [Fact]
    public async Task An_unknown_email_is_counted_and_locked_in_the_same_way_so_the_lock_does_not_reveal_accounts()
    {
        var lockout = new LoginLockout(TimeProvider.System);
        var staff = Person(StaffRole.Administrator);
        for (var i = 0; i < LoginLockout.MaxFailures; i++)
        {
            AssertGeneric401(await Login(staff, "nobody@example.test", Password, lockout: lockout));
        }

        var result = await Login(staff, "nobody@example.test", Password, lockout: lockout);

        Assert.Equal(StatusCodes.Status429TooManyRequests, Assert.IsType<ProblemHttpResult>(result).StatusCode);
    }

    [Fact]
    public async Task Failures_older_than_the_window_do_not_add_up()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
        var lockout = new LoginLockout(clock);
        for (var i = 0; i < LoginLockout.MaxFailures - 1; i++)
        {
            lockout.RecordFailure("admin@example.test");
        }

        clock.Advance(LoginLockout.FailureWindow + TimeSpan.FromSeconds(1));
        lockout.RecordFailure("admin@example.test");

        Assert.Null(lockout.RemainingLock("admin@example.test"));
    }

    [Fact]
    public void Finished_entries_are_cleaned_up_when_the_table_is_full()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));
        var lockout = new LoginLockout(clock);
        for (var i = 0; i < LoginLockout.MaxFailures; i++)
        {
            lockout.RecordFailure("locked@example.test");
        }

        for (var i = 0; i < 10_000; i++)
        {
            lockout.RecordFailure($"user{i}@example.test");
        }

        clock.Advance(LoginLockout.FailureWindow - TimeSpan.FromMinutes(1));
        lockout.RecordFailure("trigger-1@example.test");
        clock.Advance(TimeSpan.FromMinutes(2));
        lockout.RecordFailure("trigger-2@example.test"); // the table is still full, so finished entries are purged

        Assert.Null(lockout.RemainingLock("locked@example.test")); // its lock ended 15 minutes after the fifth failure
        Assert.Null(lockout.RemainingLock("user1@example.test"));
    }
}
