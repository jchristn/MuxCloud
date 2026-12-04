namespace Test.Aot
{
    using System.Threading.Tasks;
    using global::Test.Shared;
    using Touchstone.Cli;

    /// <summary>
    /// Native AOT runner for <see cref="MuxCloudProtocolSuites.All"/>, with Test.Automated's console format, JSON
    /// results, and exit codes: 0 pass, 1 fail, 2 canceled, 3 bad arguments. The protocol suites use no database, so
    /// there is no --provider option; an unknown option exits 3.
    /// </summary>
    public static class Program
    {
        #region Public-Methods

        /// <summary>
        /// Run the suites.
        /// </summary>
        /// <param name="args">Touchstone runner arguments, such as --results and --suite.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> Main(string[] args)
        {
            return await ConsoleRunner.RunMainAsync(MuxCloudProtocolSuites.All, args).ConfigureAwait(false);
        }

        #endregion
    }
}
