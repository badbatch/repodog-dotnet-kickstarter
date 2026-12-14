using Kickstarter.Application.Contracts.Users;
using Kickstarter.Application.Features.Users.Queries;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Results;
using Kickstarter.Application.Users;
using MediatR;

namespace Kickstarter.Application.Features.Users.Handlers;

public sealed class GetCurrentUserHandler(IIdentityRepository identityRepository)
    : IRequestHandler<GetCurrentUserQuery, ApplicationResult<UserResponse>>
{
    public async Task<ApplicationResult<UserResponse>> Handle(
        GetCurrentUserQuery request,
        CancellationToken cancellationToken
    )
    {
        var user = await identityRepository.GetUserAsync(request.Principal);

        return user is null
            ? ApplicationResult<UserResponse>.Unauthorized()
            : ApplicationResult<UserResponse>.Success(user.ToResponse());
    }
}
