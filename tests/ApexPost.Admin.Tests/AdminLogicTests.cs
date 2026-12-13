using System.Text;
using ApexPost.Admin.Auth;
using ApexPost.Admin.Services;
using ApexPost.Client;
using FluentAssertions;
using Xunit;

namespace ApexPost.Admin.Tests;

public class AdminLogicTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static string Jwt(string payloadJson)
    {
        static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{B64("{\"alg\":\"none\"}")}.{B64(payloadJson)}.sig";
    }

    [Fact]
    public void JwtInfo_reads_subject_role_and_expiry()
    {
        var jwt = Jwt("{\"sub\":\"ADMIN-001\",\"http://schemas.microsoft.com/ws/2008/06/identity/claims/role\":\"Admin\",\"exp\":2000000000}");
        var info = JwtInfo.TryRead(jwt);
        info.Should().NotBeNull();
        info!.Subject.Should().Be("ADMIN-001");
        info.Role.Should().Be("Admin");
        info.ExpiresAt.Should().Be(DateTimeOffset.FromUnixTimeSeconds(2000000000));
    }

    [Fact]
    public void JwtInfo_detects_expiry_against_the_clock()
    {
        var info = JwtInfo.TryRead(Jwt("{\"sub\":\"a\",\"role\":\"Admin\",\"exp\":1000}"))!;
        info.IsExpired(new FixedClock(DateTimeOffset.FromUnixTimeSeconds(1001))).Should().BeTrue();
        info.IsExpired(new FixedClock(DateTimeOffset.FromUnixTimeSeconds(999))).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-jwt")]
    [InlineData("a.b.c")]
    public void JwtInfo_rejects_malformed_tokens(string? token) => JwtInfo.TryRead(token).Should().BeNull();

    [Theory]
    [InlineData("/shipments?city=X", "/shipments?city=X")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example", "/")]
    [InlineData(null, "/")]
    public void SafeReturnUrl_only_allows_local_paths(string? input, string expected) =>
        AuthEndpoints.SafeReturnUrl(input).Should().Be(expected);

    [Fact]
    public void ParseProblem_reads_validation_errors()
    {
        var p = AdminApi.ParseProblem(400, "{\"title\":\"One or more validation errors occurred\",\"errors\":{\"WeightKg\":[\"too heavy\"]}}");
        p.IsValidation.Should().BeTrue();
        p.FieldErrors["WeightKg"].Should().ContainSingle().Which.Should().Be("too heavy");
    }

    [Theory]
    [InlineData(401, true, false, false, false)]
    [InlineData(403, false, true, false, false)]
    [InlineData(404, false, false, true, false)]
    [InlineData(409, false, false, false, true)]
    public void ParseProblem_classifies_status_codes_even_with_empty_body(int status, bool unauthorized, bool forbidden, bool notFound, bool conflict)
    {
        var p = AdminApi.ParseProblem(status, null);
        (p.IsUnauthorized, p.IsForbidden, p.IsNotFound, p.IsConflict).Should().Be((unauthorized, forbidden, notFound, conflict));
    }

    [Fact]
    public void ParseProblem_survives_non_json_bodies() =>
        AdminApi.ParseProblem(502, "<html>Bad gateway</html>").Status.Should().Be(502);

    [Fact]
    public void FromException_uses_typed_validation_result()
    {
        var result = new ValidationProblemDetails { Title = "Invalid", Errors = new Dictionary<string, ICollection<string>> { ["City"] = ["required"] } };
        var ex = new ApiException<ValidationProblemDetails>("Bad Request", 400, null,
            new Dictionary<string, IEnumerable<string>>(), result, null);
        var p = AdminApi.FromException(ex);
        p.IsValidation.Should().BeTrue();
        p.FieldErrors["City"].Should().Equal("required");
    }

    [Fact]
    public void FromException_uses_typed_problem_result_for_conflict()
    {
        var ex = new ApiException<ProblemDetails>("Conflict", 409, null,
            new Dictionary<string, IEnumerable<string>>(), new ProblemDetails { Title = "Conflict", Detail = "Duplicate tracking number" }, null);
        var p = AdminApi.FromException(ex);
        p.IsConflict.Should().BeTrue();
        p.Detail.Should().Be("Duplicate tracking number");
    }
}
