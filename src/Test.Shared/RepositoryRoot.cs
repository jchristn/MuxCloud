namespace Test.Shared
{
    using System;
    using System.IO;

    /// <summary>
    /// Locates the MuxCloud repository checkout that the running tests were built from, for suites that read
    /// repository files (version manifests, docs, source guardrails).
    /// Thread safety: stateless apart from a cached path; safe to call concurrently.
    /// </summary>
    public static class RepositoryRoot
    {
        #region Private-Members

        private static readonly Lazy<string> _Path = new Lazy<string>(Find);

        #endregion

        #region Public-Members

        /// <summary>
        /// Absolute path of the repository root, the directory that holds <c>src/MuxCloud.sln</c>.
        /// </summary>
        /// <exception cref="DirectoryNotFoundException">No ancestor of the test binaries holds <c>src/MuxCloud.sln</c>.</exception>
        public static string Path
        {
            get { return _Path.Value; }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Combine repository-relative segments into an absolute path.
        /// </summary>
        /// <param name="segments">Path segments below the repository root, using forward slashes or separate items.</param>
        /// <returns>Absolute path. The file need not exist.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="segments"/> is null.</exception>
        public static string Combine(params string[] segments)
        {
            ArgumentNullException.ThrowIfNull(segments);
            string result = Path;
            foreach (string segment in segments)
            {
                foreach (string part in segment.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    result = System.IO.Path.Combine(result, part);
                }
            }

            return result;
        }

        /// <summary>
        /// Read a repository file as text.
        /// </summary>
        /// <param name="relativePath">Path below the repository root, with forward slashes.</param>
        /// <returns>File contents.</returns>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        public static string ReadText(string relativePath)
        {
            string path = Combine(relativePath);
            if (!File.Exists(path)) throw new FileNotFoundException("Repository file " + relativePath + " was not found under " + Path + ".", path);
            return File.ReadAllText(path);
        }

        #endregion

        #region Private-Methods

        private static string Find()
        {
            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(System.IO.Path.Combine(dir.FullName, "src", "MuxCloud.sln"))) return dir.FullName;
                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException("No ancestor of " + AppContext.BaseDirectory + " contains src/MuxCloud.sln; run the tests from a repository checkout.");
        }

        #endregion
    }
}
