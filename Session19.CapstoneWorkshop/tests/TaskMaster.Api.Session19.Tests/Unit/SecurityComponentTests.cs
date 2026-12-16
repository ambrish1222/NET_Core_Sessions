using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Moq;
using TaskMaster.Api.Application.Interfaces;
using TaskMaster.Api.Domain.Constants;
using TaskMaster.Api.Domain.Entities;
using TaskMaster.Api.Domain.Enums;
using TaskMaster.Api.Infrastructure.Security;
using TaskMaster.Api.Security;

namespace TaskMaster.Api.Tests.Unit;

/// <summary>
/// More unit tests, with NO mocks at all (slide 11: "do not mock everything automatically"). These classes have no
/// external dependencies, so the real object is the simplest useful test double.
/// </summary>
[Trait("Category", "Unit")]
public class SecurityComponentTests
{
    // ------------------------------------------------------------ ConfigPermissionCatalog (Session 14)

    [Fact]
    public void GetPermissions_ReturnsTheConfiguredPermissions_ForARole()
    {
        var catalog = new ConfigPermissionCatalog(new Dictionary<string, string[]>
        {
            ["Admin"] = new[] { "tasks.delete", "users.manage" }
        });

        Assert.Equal(new[] { "tasks.delete", "users.manage" }, catalog.GetPermissions(UserRole.Admin));
    }

    [Fact]
    public void GetPermissions_IsCaseInsensitive_ForRoleNames()
    {
        var catalog = new ConfigPermissionCatalog(new Dictionary<string, string[]> { ["manager"] = new[] { "tasks.update.any" } });

        Assert.Contains("tasks.update.any", catalog.GetPermissions(UserRole.Manager));
    }

    [Fact]
    public void GetPermissions_ReturnsNothing_ForARoleThatIsNotConfigured()
    {
        var catalog = new ConfigPermissionCatalog(new Dictionary<string, string[]> { ["Admin"] = new[] { "tasks.delete" } });

        Assert.Empty(catalog.GetPermissions(UserRole.User));
    }

    [Fact]
    public void GetPermissions_ReturnsNothing_WhenNothingIsConfigured()
    {
        Assert.Empty(new ConfigPermissionCatalog(null).GetPermissions(UserRole.Admin));
    }

    [Fact]
    public void GetPermissions_IgnoresBlankAndDuplicateEntries()
    {
        var catalog = new ConfigPermissionCatalog(new Dictionary<string, string[]>
        {
            ["Admin"] = new[] { "tasks.delete", "", "  ", "tasks.delete" }
        });

        Assert.Equal(new[] { "tasks.delete" }, catalog.GetPermissions(UserRole.Admin));
    }

    // ------------------------------------------------------------ JwtTokenService (Session 13 + 14)

    private static JwtTokenService CreateTokenService(IPermissionCatalog? catalog = null) => new(
        new JwtSettings
        {
            Issuer = "unit-test-issuer",
            Audience = "unit-test-audience",
            Key = "unit-test-signing-key-that-is-long-enough-0123456789",
            ExpiresMinutes = 15
        },
        catalog ?? new ConfigPermissionCatalog(new Dictionary<string, string[]>
        {
            ["Admin"] = new[] { "tasks.delete", "tasks.update.any" }
        }));

    [Fact]
    public void CreateAccessToken_PutsIdentityRoleAndPermissionsIntoTheToken()
    {
        var service = CreateTokenService();
        var user = new User { Id = 42, Name = "Asha Verma", Role = UserRole.Admin };

        var token = service.CreateAccessToken(user);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.Value);
        Assert.Equal("42", jwt.Claims.First(c => c.Type == "sub").Value);
        Assert.Equal("Admin", jwt.Claims.First(c => c.Type == "role").Value);
        Assert.Equal("unit-test-issuer", jwt.Issuer);
        Assert.Contains("unit-test-audience", jwt.Audiences);

        var permissions = jwt.Claims.Where(c => c.Type == Permissions.ClaimType).Select(c => c.Value).ToList();
        Assert.Equal(new[] { "tasks.delete", "tasks.update.any" }, permissions.OrderBy(p => p));
    }

    [Fact]
    public void CreateAccessToken_ExpiresInTheConfiguredTime()
    {
        var token = CreateTokenService().CreateAccessToken(new User { Id = 1, Name = "x", Role = UserRole.User });

        var minutes = (token.ExpiresAtUtc - DateTime.UtcNow).TotalMinutes;
        Assert.InRange(minutes, 14, 15.01);
    }

    [Fact]
    public void CreateAccessToken_GivesARoleWithoutPermissionsNoPermissionClaims()
    {
        var token = CreateTokenService().CreateAccessToken(new User { Id = 1, Name = "x", Role = UserRole.User });

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.Value);
        Assert.DoesNotContain(jwt.Claims, c => c.Type == Permissions.ClaimType);
    }

    [Fact]
    public void CreateAccessToken_ProducesADifferentTokenEveryTime()
    {
        var service = CreateTokenService();
        var user = new User { Id = 1, Name = "x", Role = UserRole.User };

        Assert.NotEqual(service.CreateAccessToken(user).Value, service.CreateAccessToken(user).Value);   // unique jti
    }

    // ------------------------------------------------------------ Pbkdf2PasswordHasher (Session 13)

    [Fact]
    public void Verify_ReturnsTrue_ForTheCorrectPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();

        Assert.True(hasher.Verify("Correct#Horse1", hasher.Hash("Correct#Horse1")));
    }

    [Fact]
    public void Verify_ReturnsFalse_ForAWrongPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();

        Assert.False(hasher.Verify("wrong", hasher.Hash("Correct#Horse1")));
    }

    [Fact]
    public void Hash_ProducesDifferentHashesForTheSamePassword_BecauseOfTheSalt()
    {
        var hasher = new Pbkdf2PasswordHasher();

        Assert.NotEqual(hasher.Hash("same"), hasher.Hash("same"));
    }

    [Fact]
    public void Hash_NeverContainsThePlainPassword()
    {
        Assert.DoesNotContain("Correct#Horse1", new Pbkdf2PasswordHasher().Hash("Correct#Horse1"));
    }

    // ------------------------------------------------------------ CurrentUser (Api layer, needs only a fake HttpContext)

    private static CurrentUser CurrentUserWith(params Claim[] claims)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test", "name", "role")) };
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.SetupGet(a => a.HttpContext).Returns(context);
        return new CurrentUser(accessor.Object);
    }

    [Fact]
    public void UserId_ComesFromTheSubClaim()
    {
        Assert.Equal(42, CurrentUserWith(new Claim("sub", "42")).UserId);
    }

    [Fact]
    public void UserId_IsNull_WhenTheSubClaimIsNotANumber()
    {
        Assert.Null(CurrentUserWith(new Claim("sub", "not-a-number")).UserId);
    }

    [Fact]
    public void HasPermission_ChecksThePermissionClaims()
    {
        var user = CurrentUserWith(new Claim("sub", "1"), new Claim(Permissions.ClaimType, Permissions.TasksDelete));

        Assert.True(user.HasPermission(Permissions.TasksDelete));
        Assert.False(user.HasPermission(Permissions.UsersManage));
    }

    [Fact]
    public void IsInRole_UsesTheRoleClaim()
    {
        var user = CurrentUserWith(new Claim("role", "Manager"));

        Assert.True(user.IsInRole("Manager"));
        Assert.False(user.IsInRole("Admin"));
    }

    [Fact]
    public void CurrentUser_IsAnonymous_WhenThereIsNoHttpContext()
    {
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.SetupGet(a => a.HttpContext).Returns((HttpContext?)null);
        var user = new CurrentUser(accessor.Object);

        Assert.Null(user.UserId);
        Assert.False(user.HasPermission(Permissions.TasksDelete));
    }
}
