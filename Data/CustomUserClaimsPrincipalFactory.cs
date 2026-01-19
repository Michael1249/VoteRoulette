using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MoviePickerApp.Models;
using System.Security.Claims;

namespace MoviePickerApp.Data;

public class CustomUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    public CustomUserClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor)
        : base(userManager, roleManager, optionsAccessor)
    {
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        
        // Add DisplayName as a claim
        identity.AddClaim(new Claim("DisplayName", user.DisplayName));
        
        return identity;
    }
}
