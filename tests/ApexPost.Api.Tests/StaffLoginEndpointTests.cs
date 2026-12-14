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

    private static Task<IResult> Login(Staff staff, string email, string password, CapturingLogger? log = null)
    {
        var auth = new StaffAuthenticationService(new Staffs(staff), new Credentials(Hasher.HashPassword(Password)), Hasher);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = "unit-test-signing-key-that-is-long-enough-1234567890"
        }).Build();
        return StaffLoginEndpoint.LoginAsync(new StaffLoginRequest { Email = email, Password = password }, auth,
            new JwtTokenService(config), log ?? (ILogger<StaffLoginRequest>)NullLogger<StaffLoginRequest>.Instance, CancellationToken.None);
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
}
