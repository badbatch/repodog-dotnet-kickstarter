using Kickstarter.Application.Features.Health.Queries;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using MediatR;

namespace Kickstarter.Application.Features.Health.Handlers;

public sealed class CheckDatabaseHealthHandler(IApplicationUnitOfWork unitOfWork)
    : IRequestHandler<CheckDatabaseHealthQuery, ApplicationResult<string>>
{
    public async Task<ApplicationResult<string>> Handle(
        CheckDatabaseHealthQuery request,
        CancellationToken cancellationToken
    )
    {
        return await unitOfWork.CanConnectAsync(cancellationToken)
            ? ApplicationResult<string>.Success("connected")
            : ApplicationResult<string>.Unavailable("Database is unavailable.");
    }
}
