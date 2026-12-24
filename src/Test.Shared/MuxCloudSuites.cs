namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Suites;
    using Touchstone.Core;

    /// <summary>
    /// Every shared suite, run by Test.Automated, Test.Xunit3, and Test.Nunit. It starts with
    /// <see cref="MuxCloudProtocolSuites.All"/>, the suites Test.Aot also runs as a native binary.
    /// </summary>
    public static class MuxCloudSuites
    {
        #region Public-Members

        /// <summary>
        /// All suites, in run order.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                List<TestSuiteDescriptor> all = new List<TestSuiteDescriptor>(MuxCloudProtocolSuites.All);
                all.AddRange(new List<TestSuiteDescriptor>
                {
                    DatabaseSuites.Database(),
                    SchemaSuites.Schema(),
                    CascadeSuites.Cascade(),
                    SessionSecuritySuites.SessionSecurity(),
                    AuditHttpSuites.AuditHttp(),
                    TenancySuites.Tenancy(),
                    TenancyScopeSuites.TenancyScope(),
                    AuthorizationSuites.Authorization(),
                    CredentialSuites.Credential(),
                    MfaSuites.Mfa(),
                    AccountSuites.Accounts(),
                    SignupAbuseSuites.SignupAbuse(),
                    SignupCaptchaSuites.SignupCaptcha(),
                    EmailSuites.Email(),
                    LocalizationSuites.Localization(),
                    TelemetrySuites.Telemetry(),
                    HttpSuites.Http(),
                    PipelineSuites.RoutePipeline(),
                    RouteCoverageSuites.RouteCoverage(),
                    ProviderContractSuites.ProviderContract(),
                    PipelineSuites.ClientVersion(),
                    PipelineSuites.LegacyClients(),
                    ListSuites.ListConventions(),
                    OpenApiSuites.OpenApi(),
                    DocsParitySuites.DocsParity(),
                    SettingsAdminSuites.SettingsAdmin(),
                    TunnelSuites.Tunnel(),
                    TunnelProtocolSuites.TunnelProtocol3(),
                    DeviceSuites.Devices(),
                    ContractSuites.Dashboard(),
                    VersionSuites.VersionConsistency(),
                    GuardrailSuites.SourceGuardrails(),
                    VendoredSdkSuites.VendoredMuxSdk(),
                    SuiteRegistrationSuites.SuiteRegistration()
                });
                return all;
            }
        }

        #endregion
    }
}
