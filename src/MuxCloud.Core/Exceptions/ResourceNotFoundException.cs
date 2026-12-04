namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// The resource does not exist, or belongs to another account (which reads the same). Maps to 404 NotFound.
    /// </summary>
    public class ResourceNotFoundException : MuxCloudException
    {
        #region Public-Members

        /// <summary>
        /// What was not found, for example Machine. Never null.
        /// </summary>
        public string ResourceType { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="resourceType">What was not found, for example Machine.</param>
        public ResourceNotFoundException(string resourceType) : base(ErrorCodes.NotFound, (String.IsNullOrWhiteSpace(resourceType) ? "The resource" : resourceType) + " was not found.")
        {
            ResourceType = String.IsNullOrWhiteSpace(resourceType) ? "Resource" : resourceType;
            DetailCode = ResourceType.Replace(" ", String.Empty, StringComparison.Ordinal) + "NotFound";
        }

        #endregion
    }
}
