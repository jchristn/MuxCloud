namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Suites;
    using Touchstone.Core;

    /// <summary>
    /// The suites that exercise only MuxCloud.Protocol, the AOT-compatible library. Test.Aot runs exactly these as a
    /// native binary; <c>MuxCloudSuites.All</c> in Test.Shared lists them too, so every JIT host runs them as well.
    /// </summary>
    public static class MuxCloudProtocolSuites
    {
        #region Public-Members

        /// <summary>
        /// The protocol suites, in run order.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                return new List<TestSuiteDescriptor>
                {
                    ProtocolSuites.Envelope(),
                    ProtocolSuites.Proof(),
                    ProtocolSuites.Policy()
                };
            }
        }

        #endregion
    }
}
