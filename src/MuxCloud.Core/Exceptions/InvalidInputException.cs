namespace MuxCloud.Core.Exceptions
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Models;

    /// <summary>
    /// A request value is missing or invalid. Maps to 400 BadRequest.
    /// </summary>
    public class InvalidInputException : MuxCloudException
    {
        #region Public-Members

        /// <summary>
        /// Per-field errors, or null when the failure is not about specific fields.
        /// </summary>
        public IReadOnlyList<FieldError>? Errors { get; init; } = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">What was invalid.</param>
        public InvalidInputException(string message) : base(ErrorCodes.BadRequest, message)
        {
        }

        /// <summary>
        /// Instantiate with a specific 400 code, for example ValidationFailed for a form with several invalid fields.
        /// </summary>
        /// <param name="errorCode">Stable error code.</param>
        /// <param name="message">What was invalid.</param>
        public InvalidInputException(string errorCode, string message) : base(errorCode, message)
        {
        }

        /// <summary>
        /// One invalid field: sets <see cref="MuxCloudException.Field"/>, <see cref="MuxCloudException.DetailCode"/>,
        /// <see cref="MuxCloudException.Args"/>, and a single-entry <see cref="Errors"/> list.
        /// </summary>
        /// <param name="field">Field name.</param>
        /// <param name="detailCode">Stable detail code, for example Required, TooLong, or Invalid.</param>
        /// <param name="message">English message.</param>
        /// <param name="args">Interpolation values, or null.</param>
        /// <returns>Exception.</returns>
        public static InvalidInputException ForField(string field, string detailCode, string message, IReadOnlyDictionary<string, string>? args = null)
        {
            FieldError error = new FieldError { Field = field, Code = detailCode, Message = message, Args = args };
            return new InvalidInputException(message) { Field = field, DetailCode = detailCode, Args = args, Errors = new List<FieldError> { error } };
        }

        #endregion
    }
}
