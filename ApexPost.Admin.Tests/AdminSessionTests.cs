using ApexPost.Admin.Auth;

namespace ApexPost.Admin.Tests;

/// <summary>What the panel reads from the API token, and when it considers the session over.</summary>
public class AdminSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Read_ReturnsNameRoleAndCourier()
    {
        var token = TestTokens.With(new { sub = "courier007", role = "Courier", courierId = "courier-007", exp = Now.AddMinutes(15).ToUnixTimeSeconds() });

        var claims = AccessTokenReader.Read(token);

        Assert.NotNull(claims);
        Assert.Equal("courier007", claims.UserName);
        Assert.Equal("Courier", claims.Role);
        Assert.Equal("courier-007", claims.CourierId);
        Assert.Equal(Now.AddMinutes(15), claims.ExpiresAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("a.b")]
    [InlineData("a.%%%.c")]
    public void Read_ReturnsNullForSomethingThatIsNotAToken(string? token)
    {
        Assert.Null(AccessTokenReader.Read(token));
    }

    [Fact]
    public void Read_ReturnsNullWithoutARole()
    {
        Assert.Null(AccessTokenReader.Read(TestTokens.With(new { sub = "someone" })));
    }

    [Fact]
    public void FromToken_EndsTheSessionALittleBeforeTheTokenExpires()
    {
        var token = TestTokens.With(new { sub = "admin", role = "Admin", exp = Now.AddMinutes(15).ToUnixTimeSeconds() });

        var stored = AdminSession.FromToken(token, expiresInSeconds: 900, Now);

        Assert.NotNull(stored);
        Assert.Equal(Now.AddMinutes(15) - AdminSession.ExpirySafetyMargin, stored.ExpiresAtUtc);
    }

    [Fact]
    public void Session_IsActiveUntilItsEnd_ThenNotAnyMore()
    {
        var session = new AdminSession();
        var token = TestTokens.With(new { sub = "admin", role = "Admin" });
        session.Start(AdminSession.FromToken(token, expiresInSeconds: 900, Now)!);

        Assert.True(session.IsAdmin);
        Assert.True(session.IsActiveAt(Now.AddMinutes(14)));
        Assert.False(session.IsActiveAt(Now.AddMinutes(15)));
    }

    [Fact]
    public void Principal_HasNameAndRole_ButNeverTheToken()
    {
        var session = new AdminSession();
        var token = TestTokens.With(new { sub = "admin", role = "Admin" });
        session.Start(AdminSession.FromToken(token, 900, Now)!);

        var principal = session.ToPrincipal();

        Assert.Equal("admin", principal.Identity?.Name);
        Assert.True(principal.IsInRole(AdminRoles.Admin));
        Assert.DoesNotContain(principal.Claims, claim => claim.Value.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    public void Clear_SignsOut()
    {
        var session = new AdminSession();
        session.Start(AdminSession.FromToken(TestTokens.With(new { sub = "admin", role = "Admin" }), 900, Now)!);

        session.Clear();

        Assert.Null(session.AccessToken);
        Assert.False(session.IsActiveAt(Now));
    }
}
