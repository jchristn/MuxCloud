namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using Touchstone.Core;

    /// <summary>
    /// Suite registration (ENDPOINT_SYNC_PLAN.md P5.2): every suite factory is listed in <see cref="MuxCloudSuites.All"/>,
    /// so every runner runs it; identifiers are unique and use letters, digits, underscore, and hyphen; and the suites
    /// Test.Aot runs are a subset of the ones the JIT hosts run.
    /// </summary>
    public static class SuiteRegistrationSuites
    {
        #region Private-Members

        private static readonly Regex _Identifier = new Regex("^[A-Za-z0-9_-]+$");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Suite registration suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor SuiteRegistration()
        {
            const string suite = "SuiteRegistration";
            return new TestSuiteDescriptor(suite, "Every suite is registered with every runner", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "EveryFactoryRegistered", "Every public suite factory in Test.Shared and Test.Shared.Protocol is listed in MuxCloudSuites.All", () =>
                {
                    HashSet<string> registered = new HashSet<string>(MuxCloudSuites.All.Select(s => s.SuiteId), StringComparer.Ordinal);
                    List<string> factories = new List<string>();
                    foreach (Assembly assembly in new[] { typeof(MuxCloudSuites).Assembly, typeof(MuxCloudProtocolSuites).Assembly })
                    {
                        foreach (Type type in assembly.GetTypes().Where(t => t.IsPublic && t.IsAbstract && t.IsSealed))
                        {
                            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.ReturnType == typeof(TestSuiteDescriptor) && m.GetParameters().Length == 0))
                            {
                                TestSuiteDescriptor descriptor = (TestSuiteDescriptor)method.Invoke(null, null)!;
                                factories.Add(descriptor.SuiteId);
                                TestAssert.True(registered.Contains(descriptor.SuiteId), type.Name + "." + method.Name + " (" + descriptor.SuiteId + ") is in MuxCloudSuites.All");
                            }
                        }
                    }

                    TestAssert.Equal(registered.Count, factories.Distinct(StringComparer.Ordinal).Count(), "every registered suite comes from a factory");
                }),
                Cases.Sync(suite, "IdentifiersUnique", "Suite and case identifiers are unique and use letters, digits, underscore, and hyphen", () =>
                {
                    HashSet<string> suites = new HashSet<string>(StringComparer.Ordinal);
                    foreach (TestSuiteDescriptor descriptor in MuxCloudSuites.All)
                    {
                        TestAssert.True(_Identifier.IsMatch(descriptor.SuiteId), "suite id " + descriptor.SuiteId);
                        TestAssert.True(suites.Add(descriptor.SuiteId), "suite id " + descriptor.SuiteId + " is unique");
                        HashSet<string> cases = new HashSet<string>(StringComparer.Ordinal);
                        foreach (TestCaseDescriptor testCase in descriptor.Cases)
                        {
                            TestAssert.True(_Identifier.IsMatch(testCase.CaseId), "case id " + descriptor.SuiteId + "." + testCase.CaseId);
                            TestAssert.True(cases.Add(testCase.CaseId), "case id " + descriptor.SuiteId + "." + testCase.CaseId + " is unique");
                        }
                    }
                }),
                Cases.Sync(suite, "AotSuitesRegistered", "The suites Test.Aot runs are also in MuxCloudSuites.All, with the same cases", () =>
                {
                    Dictionary<string, TestSuiteDescriptor> all = MuxCloudSuites.All.ToDictionary(s => s.SuiteId, StringComparer.Ordinal);
                    TestAssert.True(MuxCloudProtocolSuites.All.Count > 0, "Test.Aot runs at least one suite");
                    foreach (TestSuiteDescriptor aot in MuxCloudProtocolSuites.All)
                    {
                        TestAssert.True(all.ContainsKey(aot.SuiteId), aot.SuiteId + " runs on the JIT hosts too");
                        TestAssert.Equal(String.Join(",", aot.Cases.Select(c => c.CaseId)), String.Join(",", all[aot.SuiteId].Cases.Select(c => c.CaseId)), aot.SuiteId + " cases");
                    }
                })
            });
        }

        #endregion
    }
}
