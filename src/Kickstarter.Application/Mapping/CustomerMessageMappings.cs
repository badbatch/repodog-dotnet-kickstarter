using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Mapping;

public static class CustomerMessageMappings
{
    extension(CustomerMessage message)
    {
        public CustomerMessageResponse ToResponse()
        {
            return new CustomerMessageResponse(
                message.Id,
                message.CustomerId,
                message.Kind,
                message.Email,
                message.Subject,
                message.Body,
                message.ReceivedAtUtc,
                message.RequestId is null && message.CorrelationId is null
                    ? null
                    : new CustomerMessageMetadata(message.RequestId, message.CorrelationId)
            );
        }
    }

    extension(SubmitCustomerMessageRequest request)
    {
        public CustomerMessage ToEntity(CustomerMessageKind kind, Guid? customerId, DateTimeOffset receivedAtUtc)
        {
            return new CustomerMessage
            {
                Kind = kind,
                CustomerId = customerId,
                Email = request.Email.Trim(),
                Subject = request.Subject.Trim(),
                Body = request.Body.Trim(),
                RequestId = request.Metadata?.RequestId,
                CorrelationId = request.Metadata?.CorrelationId,
                ReceivedAtUtc = receivedAtUtc,
            };
        }
    }
}
