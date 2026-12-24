namespace MuxCloud.Server.Http
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;

    /// <summary>
    /// Maps Core domain exceptions to HTTP status codes and error bodies. HTTP status codes live here, not in Core.
    /// Thread safety: stateless.
    /// </summary>
    public static class ErrorMapper
    {
        #region Public-Methods

        /// <summary>
        /// The HTTP status for a domain exception.
        /// </summary>
        /// <param name="exception">Exception.</param>
        /// <returns>Status code between 400 and 599.</returns>
        /// <exception cref="ArgumentNullException">exception is null.</exception>
        public static int StatusCode(MuxCloudException exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            switch (exception)
            {
                case InvalidInputException:
                case InvalidTokenException:
                    return 400;
                case AuthenticationRequiredException:
                    return 401;
                case EntitlementExceededException:
                    return 402;
                case AccessDeniedException:
                    return 403;
                case ResourceNotFoundException:
                    return 404;
                case ConflictException:
                    return 409;
                case PayloadTooLargeException:
                    return 413;
                case ClientUpgradeRequiredException:
                    return 426;
                case RateLimitedException:
                case InvitationLimitException:
                    return 429;
                case FeatureNotConfiguredException:
                    return 501;
                case ServiceUnavailableException:
                    return 503;
                default:
                    return 500;
            }
        }

        /// <summary>
        /// The error body for a domain exception.
        /// </summary>
        /// <param name="exception">Exception.</param>
        /// <param name="requestId">Request identifier, or null.</param>
        /// <returns>Body.</returns>
        /// <exception cref="ArgumentNullException">exception is null.</exception>
        public static ErrorResponse ToResponse(MuxCloudException exception, string? requestId)
        {
            ArgumentNullException.ThrowIfNull(exception);
            ErrorResponse response = new ErrorResponse
            {
                Code = exception.ErrorCode,
                Message = exception.Message,
                RequestId = requestId,
                Field = exception.Field,
                DetailCode = exception.DetailCode,
                Args = exception.Args,
                RetryAfterSeconds = exception.RetryAfterSeconds
            };

            if (exception is InvalidInputException invalid && invalid.Errors != null && invalid.Errors.Count > 0)
            {
                response.Errors = new List<FieldError>(invalid.Errors);
            }

            if (exception is AccessDeniedException denied)
            {
                response.Reason = denied.Reason ?? denied.Message;
                response.RequiredScope = denied.RequiredScope;
                response.RequiredPermission = denied.RequiredPermission;
                response.RequestType = denied.RequestType;
                response.TenantId = denied.TenantId;
                response.ResourceId = denied.ResourceId;
            }

            return response;
        }

        #endregion
    }
}
