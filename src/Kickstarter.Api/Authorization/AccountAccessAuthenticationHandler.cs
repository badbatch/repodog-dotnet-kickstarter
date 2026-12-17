using System.Text.Encodings.Web;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Kickstarter.Api.Authorization;

public sealed class AccountAccessAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SignInManager<ApplicationUser> signInManager
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AccountAccess";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var result = await Context.AuthenticateAsync(IdentityConstants.BearerScheme);

        if (!result.Succeeded)
        {
            return result;
        }

        // Identity checks the ticket lifetime but does not revalidate the stamp on every request.
        var user = await signInManager.ValidateSecurityStampAsync(result.Principal);

        if (user is null || user.AccessStatus != CustomerAccessStatus.Active)
        {
            return AuthenticateResult.Fail("Invalid account access.");
        }

        return result;
    }
}
