namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Responses;
    using MuxCloud.Protocol;
    using Touchstone.Core;

    /// <summary>
    /// One version number for everything (ENDPOINT_SYNC_PLAN.md section 2.1): every artifact reports the product
    /// version, and the API path version and tunnel protocol version equal its major version.
    /// </summary>
    public static class VersionSuites
    {
        #region Private-Members

        private static readonly TimeSpan _Wait = TimeSpan.FromSeconds(10);

        private static readonly Regex _ApiPath = new Regex(@"\\?/\(?v(\d+)\\?\.(\d+)\\?/(api|events|tunnel|ws)\b", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex _ImagePublish = new Regex(@"docker/login-action|docker\s+(login|push|image\s+push)\b|\bpush:\s*[""']?true|--push\b|imagetools\s+create|type=registry|build-(server|all)\.(sh|bat)", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly string[] _ScannedDirectories = new[]
        {
            "src/MuxCloud.Core",
            "src/MuxCloud.Email",
            "src/MuxCloud.Protocol",
            "src/MuxCloud.Server",
            "src/MuxCloud.Dashboard/src",
            "src/MuxCloud.Dashboard/tests",
            "src/MuxCloud.Mobile/src",
            "src/MuxCloud.Mobile/scripts"
        };

        private static readonly string[] _ScannedFiles = new[]
        {
            "README.md",
            "REST_API.md",
            "WEBSOCKETS_API.md",
            "DOCKERHUB_README.md",
            "EMAIL.md",
            "docker/compose.yaml",
            "assets/postman/MuxCloud.postman_collection.json",
            "src/MuxCloud.Dashboard/vite.config.ts",
            "src/MuxCloud.Mobile/parity.json"
        };

        private static readonly HashSet<string> _ScannedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".cs", ".ts", ".tsx", ".js", ".json", ".md", ".sh", ".yaml" };

        private static readonly HashSet<string> _SkippedDirectoryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "node_modules", "dist", ".expo" };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Version consistency suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor VersionConsistency()
        {
            const string suite = "VersionConsistency";
            return new TestSuiteDescriptor(suite, "Version consistency", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "ProductVersionEverywhere", "Every artifact carries the product version from src/Directory.Build.props", () =>
                {
                    string version = ProductVersion();
                    TestAssert.Equal(version, MuxCloud.Core.Constants.Version, "Constants.Version");
                    TestAssert.Equal(version, InformationalVersion(typeof(MuxCloud.Core.Constants).Assembly), "MuxCloud.Core assembly version");
                    TestAssert.Equal(version, InformationalVersion(typeof(TunnelProtocol).Assembly), "MuxCloud.Protocol assembly version");

                    foreach (string app in new[] { "src/MuxCloud.Dashboard", "src/MuxCloud.Mobile" })
                    {
                        TestAssert.Equal(version, JsonString(app + "/package.json", "version"), app + "/package.json");
                        using (JsonDocument lockFile = JsonDocument.Parse(RepositoryRoot.ReadText(app + "/package-lock.json")))
                        {
                            TestAssert.Equal(version, lockFile.RootElement.GetProperty("version").GetString(), app + "/package-lock.json version");
                            TestAssert.Equal(version, lockFile.RootElement.GetProperty("packages").GetProperty(String.Empty).GetProperty("version").GetString(), app + "/package-lock.json root package");
                        }
                    }

                    TestAssert.Equal(version, Capture("src/MuxCloud.Dashboard/src/appVersion.ts", @"APP_VERSION\s*=\s*'([^']+)'"), "dashboard APP_VERSION");
                    TestAssert.Equal(version, Capture("src/MuxCloud.Mobile/app.config.ts", @"const VERSION\s*=\s*'([^']+)'"), "mobile VERSION");
                    TestAssert.Equal(version, Capture("src/MuxCloud.Mobile/app.config.ts", @"const STORE_VERSION\s*=\s*'([^']+)'"), "mobile STORE_VERSION");
                    TestAssert.Equal(version, Capture("docker/compose.yaml", @"muxcloud-server:v(\d+\.\d+\.\d+)\}"), "compose default server image");
                    TestAssert.Equal(version, Capture("DOCKERHUB_README.md", @"muxcloud-server:v(\d+\.\d+\.\d+)"), "Docker Hub README image");
                    TestAssert.True(RepositoryRoot.ReadText("src/MuxCloud.Protocol/MuxCloud.Protocol.csproj").Contains("<PackageReleaseNotes>" + version + ":", StringComparison.Ordinal), "MuxCloud.Protocol release notes lead with " + version);
                }),

                Cases.Sync(suite, "ProtocolVersionIsMajor", "The tunnel protocol version and its paths equal the product major version", () =>
                {
                    int major = Major(ProductVersion());
                    TestAssert.Equal(major, TunnelProtocol.CurrentVersion, "TunnelProtocol.CurrentVersion");
                    TestAssert.Equal(major, TunnelProtocol.MinimumSupportedVersion, "TunnelProtocol.MinimumSupportedVersion");
                    string prefix = "/v" + major + ".0/";
                    TestAssert.True(TunnelProtocol.TunnelPath.StartsWith(prefix, StringComparison.Ordinal), "TunnelPath " + TunnelProtocol.TunnelPath);
                    TestAssert.True(TunnelProtocol.EnrollPath.StartsWith(prefix, StringComparison.Ordinal), "EnrollPath " + TunnelProtocol.EnrollPath);
                    TestAssert.True(TunnelProtocol.SignOutPath.StartsWith(prefix, StringComparison.Ordinal), "SignOutPath " + TunnelProtocol.SignOutPath);
                    TestAssert.Equal(major, new TunnelHelloPayload().ProtocolVersion, "hello default");
                    TestAssert.Equal(major, new TunnelWelcomePayload().ProtocolVersion, "welcome default");
                }),

                Cases.Sync(suite, "ApiPathsAreMajor", "Every API, events, tunnel, and relayed mux path in source, docs, and Postman uses the major version", () =>
                {
                    string expected = Major(ProductVersion()) + ".0";
                    List<string> offenders = new List<string>();
                    foreach (string file in ScannedFiles())
                    {
                        string[] lines = File.ReadAllLines(file);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            foreach (Match m in _ApiPath.Matches(lines[i]))
                            {
                                string found = m.Groups[1].Value + "." + m.Groups[2].Value;
                                if (found != expected) offenders.Add(System.IO.Path.GetRelativePath(RepositoryRoot.Path, file) + ":" + (i + 1) + " " + m.Value);
                            }
                        }
                    }

                    TestAssert.True(offenders.Count == 0, "paths not on /v" + expected + ": " + String.Join(", ", offenders.Take(20)));
                }),

                Cases.Sync(suite, "WorkflowsNeverPublishImages", "No GitHub workflow signs in to a registry or pushes a Docker image", () =>
                {
                    List<string> offenders = new List<string>();
                    foreach (string file in Directory.EnumerateFiles(RepositoryRoot.Combine(".github"), "*", SearchOption.AllDirectories))
                    {
                        string[] lines = File.ReadAllLines(file);
                        for (int i = 0; i < lines.Length; i++)
                        {
                            string line = lines[i].TrimStart();
                            if (line.StartsWith('#')) continue;
                            if (_ImagePublish.IsMatch(line)) offenders.Add(System.IO.Path.GetRelativePath(RepositoryRoot.Path, file) + ":" + (i + 1) + " " + line);
                        }
                    }

                    TestAssert.True(offenders.Count == 0, "images are published only with build-server: " + String.Join(", ", offenders));
                }),

                Cases.Async(suite, "HealthReportsVersion", "GET /v{major}.0/api/health reports the product version", async (CancellationToken token) =>
                {
                    string version = ProductVersion();
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            HttpResponseMessage response = await client.GetAsync("/v" + Major(version) + ".0/api/health", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "health status");
                            HealthResponse? health = JsonSerializer.Deserialize<HealthResponse>(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                            TestAssert.Equal(version, health?.Version, "health version");
                        }
                    }
                }),

                Cases.Async(suite, "OlderProtocolClosed4426", "A hello below the minimum protocol version is closed with 4426 and never welcomed", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "legacy", token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token, (TunnelHelloPayload h) => h.ProtocolVersion = 1).ConfigureAwait(false);
                            TestAssert.Equal((int?)TunnelCloseCodes.UnsupportedVersion, await machine.WaitClosedAsync(_Wait, token).ConfigureAwait(false), "close code");
                            TestAssert.True(machine.Welcome == null, "no welcome");
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static string ProductVersion()
        {
            return Capture("src/Directory.Build.props", @"<Version>([^<]+)</Version>");
        }

        private static int Major(string version)
        {
            return Int32.Parse(version.Split('.')[0], System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string InformationalVersion(Assembly assembly)
        {
            string value = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? String.Empty;
            int plus = value.IndexOf('+', StringComparison.Ordinal);
            return plus < 0 ? value : value.Substring(0, plus);
        }

        private static string Capture(string relativePath, string pattern)
        {
            Match m = Regex.Match(RepositoryRoot.ReadText(relativePath), pattern, RegexOptions.CultureInvariant);
            if (!m.Success) throw new TestAssertionException(relativePath + " has no match for " + pattern + ".");
            return m.Groups[1].Value;
        }

        private static string? JsonString(string relativePath, string property)
        {
            using (JsonDocument doc = JsonDocument.Parse(RepositoryRoot.ReadText(relativePath)))
            {
                return doc.RootElement.GetProperty(property).GetString();
            }
        }

        private static List<string> ScannedFiles()
        {
            List<string> files = new List<string>();
            foreach (string relative in _ScannedFiles) files.Add(RepositoryRoot.Combine(relative));
            foreach (string relative in _ScannedDirectories) Walk(new DirectoryInfo(RepositoryRoot.Combine(relative)), files);
            return files;
        }

        private static void Walk(DirectoryInfo dir, List<string> files)
        {
            if (!dir.Exists || _SkippedDirectoryNames.Contains(dir.Name)) return;
            foreach (FileInfo file in dir.EnumerateFiles())
            {
                if (_ScannedExtensions.Contains(file.Extension)) files.Add(file.FullName);
            }

            foreach (DirectoryInfo child in dir.EnumerateDirectories()) Walk(child, files);
        }

        #endregion
    }
}
