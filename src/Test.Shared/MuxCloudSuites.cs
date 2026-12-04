namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Suites;
    using Touchstone.Core;

    /// <summary>
    /// Every shared suite, run by Test.Automated, Test.Xunit3, and Test.Nunit.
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
                return new List<TestSuiteDescriptor>
                {
                    ProtocolSuites.Envelope(),
                    ProtocolSuites.Proof(),
                    ProtocolSuites.Policy(),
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
                    EmailSuites.Email(),
                    LocalizationSuites.Localization(),
                    TelemetrySuites.Telemetry(),
                    HttpSuites.Http(),
                    PipelineSuites.RoutePipeline(),
                    PipelineSuites.ClientVersion(),
                    PipelineSuites.LegacyClients(),
                    ListSuites.ListConventions(),
                    SettingsAdminSuites.SettingsAdmin(),
                    TunnelSuites.Tunnel(),
                    TunnelProtocolSuites.TunnelProtocol3(),
                    DeviceSuites.Devices(),
                    ContractSuites.Dashboard(),
                    VersionSuites.VersionConsistency(),
                    GuardrailSuites.SourceGuardrails()
                };
            }
        }

        #endregion
    }
}
