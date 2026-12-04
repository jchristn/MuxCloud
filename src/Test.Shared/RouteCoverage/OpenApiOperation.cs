namespace Test.Shared.RouteCoverage
{
    using System;

    /// <summary>
    /// One operation in the server's OpenAPI document.
    /// Thread safety: immutable after construction.
    /// </summary>
    public sealed class OpenApiOperation
    {
        #region Public-Members

        /// <summary>
        /// HTTP method, upper case. Never null.
        /// </summary>
        public string Method { get; }

        /// <summary>
        /// Path template, with {name} parameters. Never null.
        /// </summary>
        public string Path { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="method">HTTP method; stored upper case.</param>
        /// <param name="path">Path template.</param>
        /// <exception cref="ArgumentNullException">method or path is null.</exception>
        public OpenApiOperation(string method, string path)
        {
            ArgumentNullException.ThrowIfNull(method);
            ArgumentNullException.ThrowIfNull(path);
            Method = method.ToUpperInvariant();
            Path = path;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string ToString()
        {
            return Method + " " + Path;
        }

        #endregion
    }
}
