using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Repositories;
using MediatR;

namespace Kickstarter.Application.Features.Messages;

public sealed record GetCustomerMessagesQuery(int Page, int PageSize) : IRequest<CustomerMessagePage>;

public sealed class GetCustomerMessagesHandler(ICustomerMessageRepository repository)
    : IRequestHandler<GetCustomerMessagesQuery, CustomerMessagePage>
{
    public async Task<CustomerMessagePage> Handle(GetCustomerMessagesQuery request, CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var page = Math.Clamp(request.Page, 1, int.MaxValue / pageSize);
        var (items, totalCount) = await repository.ListAsync((page - 1) * pageSize, pageSize, cancellationToken);

        return new CustomerMessagePage(
            items.Select(message => message.ToResponse()).ToArray(),
            page,
            pageSize,
            totalCount
        );
    }
}
