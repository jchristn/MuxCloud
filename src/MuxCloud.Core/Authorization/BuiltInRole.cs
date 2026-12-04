namespace MuxCloud.Core.Authorization
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Definition of a built-in role, seeded into the roles and role_permissions tables and protected there.
    /// Thread safety: immutable after construction.
    /// </summary>
    public class BuiltInRole
    {
        #region Public-Members

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Display name.
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// Description.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// tenant or system.
        /// </summary>
        public string Scope { get; }

        /// <summary>
        /// Permissions the role allows.
        /// </summary>
        public IReadOnlyList<string> Allow { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="displayName">Display name.</param>
        /// <param name="description">Description.</param>
        /// <param name="scope">tenant or system.</param>
        /// <param name="allow">Permissions allowed.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public BuiltInRole(string name, string displayName, string description, string scope, IReadOnlyList<string> allow)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Description = description ?? throw new ArgumentNullException(nameof(description));
            Scope = scope ?? throw new ArgumentNullException(nameof(scope));
            Allow = allow ?? throw new ArgumentNullException(nameof(allow));
        }

        #endregion
    }
}
