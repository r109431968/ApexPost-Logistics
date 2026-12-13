using System.Security.Claims;
using ApexPost.Observability;

namespace ApexPost.UnitTests.Observability;

/// <summary>
/// The request log's UserRole comes from each identity's own role claim. The first version looked only for ClaimTypes.Role,
/// so every courier and admin (JWT with a claim named "role") was logged as "anonymous".
/// </summary>
public class RequestLogRoleTests
{
    [Fact]
    public void A_jwt_identity_whose_role_claim_is_named_role_gives_that_role()
    {
        var identity = new ClaimsIdentity([new Claim("sub", "courier007"), new Claim("role", "Courier")], "Bearer", "sub", "role");

        Assert.Equal("Courier", ObservabilityExtensions.RoleOf(new ClaimsPrincipal(identity)));
    }

    [Fact]
    public void The_api_key_identity_with_ClaimTypes_Role_gives_its_role()
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "partner"), new Claim(ClaimTypes.Role, "Partner")], "ApiKey");

        Assert.Equal("Partner", ObservabilityExtensions.RoleOf(new ClaimsPrincipal(identity)));
    }

    [Fact]
    public void Nobody_signed_in_is_anonymous()
    {
        Assert.Equal("anonymous", ObservabilityExtensions.RoleOf(new ClaimsPrincipal(new ClaimsIdentity())));
    }
}
