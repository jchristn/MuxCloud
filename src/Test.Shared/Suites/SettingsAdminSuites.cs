namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Settings;
    using MuxCloud.Server.Http;
    using Touchstone.Core;

    /// <summary>
    /// Runtime settings management (ENDPOINT_SYNC_PLAN.md P3.11): field metadata matches the settings classes and their
    /// clamps, updates return per-field errors and change nothing when any field is invalid, secrets are never
    /// overwritten by masks, live fields apply at once while restart fields wait, environment-overridden fields are read
    /// only, and the restart route.
    /// </summary>
    public static class SettingsAdminSuites
    {
        #region Public-Methods

        /// <summary>
        /// Settings administration suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor SettingsAdmin()
        {
            const string suite = "SettingsAdmin";
            return new TestSuiteDescriptor(suite, "Settings administration", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "CatalogCoversEverySetting", "Every settings property has field metadata, and every field path exists", () =>
                {
                    JsonObject serialized = JsonSerializer.SerializeToNode(new MuxCloudSettings(), ServerJson.Options)!.AsObject();
                    List<string> leaves = new List<string>();
                    CollectLeaves(serialized, String.Empty, leaves);
                    foreach (string leaf in leaves.Where(l => l != "createdUtc"))
                    {
                        TestAssert.True(SettingsCatalog.Find(leaf) != null, "field metadata for " + leaf);
                    }

                    foreach (SettingsField field in SettingsCatalog.All)
                    {
                        TestAssert.True(leaves.Contains(field.Path), field.Path + " exists in the settings JSON");
                        TestAssert.True(field.Check(field.Read(new MuxCloudSettings())) == null || field.Format == SettingsTextFormatEnum.SigningKey, field.Path + " default is valid");
                    }

                    TestAssert.Equal(SettingsCatalog.All.Count, SettingsCatalog.All.Select(f => f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "paths are unique");
                }),
                Cases.Sync(suite, "RangesMatchClamps", "Each integer field's range is the clamp its settings property applies", () =>
                {
                    foreach (SettingsField field in SettingsCatalog.All.Where(f => f.Type == SettingsFieldTypeEnum.Integer))
                    {
                        TestAssert.True(field.Minimum.HasValue && field.Maximum.HasValue, field.Path + " has a range");
                        TestAssert.Equal(field.Minimum!.Value, Convert.ToInt64(field.Read(FromJson(field.Path, field.Minimum.Value - 1))), field.Path + " clamps below the minimum");
                        TestAssert.Equal(field.Maximum!.Value, Convert.ToInt64(field.Read(FromJson(field.Path, field.Maximum.Value + 1))), field.Path + " clamps above the maximum");
                    }
                }),
                Cases.Async(suite, "FieldMetadata", "The fields route and GET describe type, range, default, secret, and live or restart", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        List<SettingsFieldInfo> fields = await ServerFixture.ReadAsync<List<SettingsFieldInfo>>(await a.GetAsync("/v3.0/api/admin/settings/fields", token).ConfigureAwait(false), token).ConfigureAwait(false);
                        SettingsFieldInfo minutes = fields.Single(x => x.Path == "auth.accessTokenMinutes");
                        TestAssert.True(minutes.Type == SettingsFieldTypeEnum.Integer && minutes.ApplyMode == SettingsApplyModeEnum.Live && minutes.Minimum == 15 && minutes.Maximum == 60 && minutes.Default?.ToString() == "60", "accessTokenMinutes metadata");
                        SettingsFieldInfo key = fields.Single(x => x.Path == "auth.signingKey");
                        TestAssert.True(key.Secret && key.ApplyMode == SettingsApplyModeEnum.Restart && key.Default == null && key.EnvironmentVariable == "MUXCLOUD_AUTH_SIGNING_KEY", "signingKey metadata");
                        SettingsFieldInfo provider = fields.Single(x => x.Path == "email.provider");
                        TestAssert.True(provider.Type == SettingsFieldTypeEnum.Enum && provider.AllowedValues.SequenceEqual(new[] { "disabled", "file", "mailgun" }), "provider values");
                        string raw = await (await a.GetAsync("/v3.0/api/admin/settings", token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        using (JsonDocument doc = JsonDocument.Parse(raw))
                        {
                            TestAssert.Equal(fields.Count, doc.RootElement.GetProperty("fields").GetArrayLength(), "GET embeds the field list");
                            TestAssert.True(!doc.RootElement.GetProperty("writable").GetBoolean() && !doc.RootElement.GetProperty("restartAvailable").GetBoolean(), "no file and no restart host");
                            TestAssert.Equal("(set)", doc.RootElement.GetProperty("settings").GetProperty("auth").GetProperty("signingKey").GetString(), "signing key masked");
                        }

                        TestAssert.True(!raw.Contains(f.Settings.Auth.SigningKey, StringComparison.Ordinal) && !raw.Contains(TestSettings.AdminPassword, StringComparison.Ordinal), "no secret in GET");
                    }
                }),
                Cases.Async(suite, "PerFieldErrors", "An invalid update answers 400 with an error per field and changes nothing", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        string path = WriteFile(f);
                        string before = File.ReadAllText(path);
                        string body = "{\"auth\":{\"accessTokenMinutes\":2,\"minimumPasswordLength\":\"long\",\"refreshTokenDays\":7},\"rest\":{\"port\":70000},\"email\":{\"provider\":\"carrierPigeon\",\"fromAddress\":\"nobody\"},\"server\":{\"publicUrl\":\"ftp://x\"},\"bogus\":{\"a\":1},\"tunnel\":5}";
                        HttpResponseMessage response = await a.PutAsync("/v3.0/api/admin/settings", Body(body), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.BadRequest, response.StatusCode, "invalid update status");
                        using (JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false)))
                        {
                            TestAssert.Equal("ValidationFailed", doc.RootElement.GetProperty("code").GetString(), "error code");
                            TestAssert.True(doc.RootElement.GetProperty("requestId").GetString()!.StartsWith("req_", StringComparison.Ordinal), "request id");
                            Dictionary<string, string> errors = doc.RootElement.GetProperty("errors").EnumerateArray().ToDictionary(e => e.GetProperty("field").GetString()!, e => e.GetProperty("code").GetString()!);
                            TestAssert.Equal("OutOfRange", errors["auth.accessTokenMinutes"], "below minimum");
                            TestAssert.Equal("InvalidType", errors["auth.minimumPasswordLength"], "wrong type");
                            TestAssert.Equal("OutOfRange", errors["rest.port"], "above maximum");
                            TestAssert.Equal("InvalidValue", errors["email.provider"], "unknown enum value");
                            TestAssert.Equal("InvalidValue", errors["email.fromAddress"], "not an email");
                            TestAssert.Equal("InvalidValue", errors["server.publicUrl"], "not http or https");
                            TestAssert.Equal("UnknownSetting", errors["bogus"], "unknown section");
                            TestAssert.Equal("InvalidType", errors["tunnel"], "section that is not an object");
                            TestAssert.True(!errors.ContainsKey("auth.refreshTokenDays"), "valid fields carry no error");
                        }

                        TestAssert.Equal(30, f.Settings.Auth.RefreshTokenDays, "the valid field was not applied");
                        TestAssert.Equal(before, File.ReadAllText(path), "the file is unchanged");
                    }
                }),
                Cases.Async(suite, "SecretsNeverOverwrittenByMasks", "Masks and nulls keep secrets; a new value replaces them and is never returned", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloudSettings s) => s.Email.Mailgun.ApiKey = "key-original-123").ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        string path = WriteFile(f);
                        string get = await (await a.GetAsync("/v3.0/api/admin/settings", token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        JsonObject settings = JsonNode.Parse(get)!["settings"]!.AsObject();
                        settings["email"]!["fromName"] = "Round Trip";
                        settings["push"]!["expoAccessToken"] = null;
                        HttpResponseMessage roundTrip = await a.PutAsync("/v3.0/api/admin/settings", Body(settings.ToJsonString()), token).ConfigureAwait(false);
                        string roundTripBody = await roundTrip.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, roundTrip.StatusCode, "round trip of the GET body: " + roundTripBody);
                        TestAssert.Equal("[\"email.fromName\"]", JsonNode.Parse(roundTripBody)!["changed"]!.ToJsonString(), "only the edited field changed");
                        TestAssert.Equal("key-original-123", f.Settings.Email.Mailgun.ApiKey, "running secret kept");
                        TestAssert.Equal("key-original-123", SettingsLoader.Load(path).Email.Mailgun.ApiKey, "file secret kept");
                        TestAssert.Equal(TestSettings.AdminPassword, ReadFile(path).Admin.Password, "admin password kept");

                        HttpResponseMessage notSet = await a.PutAsync("/v3.0/api/admin/settings", Body("{\"email\":{\"mailgun\":{\"apiKey\":\"(not set)\"}}}"), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, notSet.StatusCode, "mask accepted");
                        TestAssert.Equal("key-original-123", ReadFile(path).Email.Mailgun.ApiKey, "(not set) never clears a secret");

                        HttpResponseMessage replaced = await a.PutAsync("/v3.0/api/admin/settings", Body("{\"email\":{\"mailgun\":{\"apiKey\":\"key-new-456\"}}}"), token).ConfigureAwait(false);
                        string replacedBody = await replaced.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, replaced.StatusCode, "secret replaced");
                        TestAssert.True(!replacedBody.Contains("key-new-456", StringComparison.Ordinal) && replacedBody.Contains("(set)", StringComparison.Ordinal), "new secret not echoed");
                        TestAssert.Equal("key-new-456", ReadFile(path).Email.Mailgun.ApiKey, "file has the new secret");
                        TestAssert.Equal("key-new-456", f.Settings.Email.Mailgun.ApiKey, "live secret applied");

                        HttpResponseMessage shortKey = await a.PutAsync("/v3.0/api/admin/settings", Body("{\"auth\":{\"signingKey\":\"too-short\"}}"), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.BadRequest, shortKey.StatusCode, "a short signing key is refused");
                    }
                }),
                Cases.Async(suite, "LiveAndRestartFields", "Live fields apply at once, restart fields wait and are reported, and changes are audited", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        string path = WriteFile(f);
                        int port = f.Settings.Rest.Port;
                        string body = "{\"Auth\":{\"AccessTokenMinutes\":30},\"requestHistory\":{\"enabled\":false},\"rest\":{\"port\":" + (port == 9000 ? 9001 : 9000) + "},\"logging\":{\"syslogServers\":[{\"hostname\":\"127.0.0.1\",\"port\":5514}]}}";
                        HttpResponseMessage response = await a.PutAsync("/v3.0/api/admin/settings", Body(body), token).ConfigureAwait(false);
                        string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "update: " + text);
                        TestAssert.Equal(30, f.Settings.Auth.AccessTokenMinutes, "live field applied");
                        TestAssert.True(!f.Settings.RequestHistory.Enabled, "live section applied");
                        TestAssert.Equal(port, f.Settings.Rest.Port, "restart field not applied to the running server");
                        TestAssert.True(f.Settings.Logging.SyslogServers.Count == 0, "restart list not applied to the running server");
                        MuxCloudSettings file = ReadFile(path);
                        TestAssert.True(file.Auth.AccessTokenMinutes == 30 && file.Rest.Port != port && file.Logging.SyslogServers.Single().Port == 5514 && !file.RequestHistory.Enabled, "every change written to the file");
                        using (JsonDocument doc = JsonDocument.Parse(text))
                        {
                            List<string> pending = doc.RootElement.GetProperty("pendingRestart").EnumerateArray().Select(e => e.GetString()!).ToList();
                            TestAssert.True(pending.Contains("rest.port") && pending.Contains("logging.syslogServers") && !pending.Contains("auth.accessTokenMinutes"), "pending restart: " + String.Join(",", pending));
                            TestAssert.Equal(port == 9000 ? 9001 : 9000, doc.RootElement.GetProperty("settings").GetProperty("rest").GetProperty("port").GetInt32(), "GET shows the saved value");
                            TestAssert.True(doc.RootElement.GetProperty("writable").GetBoolean(), "writable with a file");
                        }

                        LoginResponse fresh = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        TestAssert.True(fresh.AccessTokenExpiresUtc < DateTime.UtcNow.AddMinutes(31), "new sessions use the live token lifetime");
                        PagedResult<AuditRecord> audit = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "admin.settings.update" }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(audit.Items.Count == 1 && (audit.Items[0].Message ?? String.Empty).Contains("rest.port", StringComparison.Ordinal), "update audited with the changed paths");

                        HttpResponseMessage unchanged = await a.PutAsync("/v3.0/api/admin/settings", Body(body), token).ConfigureAwait(false);
                        TestAssert.Equal("[]", JsonNode.Parse(await unchanged.Content.ReadAsStringAsync(token).ConfigureAwait(false))!["changed"]!.ToJsonString(), "resending saved values changes nothing");
                    }
                }),
                Cases.Async(suite, "EnvironmentOverriddenReadOnly", "A field set by the environment is reported and can only be sent with its current value", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloudSettings s) =>
                    {
                        s.Server.NodeId = "node-env";
                        s.EnvironmentOverrides.Add("Server.NodeId");
                    }).ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        WriteFile(f);
                        List<SettingsFieldInfo> fields = await ServerFixture.ReadAsync<List<SettingsFieldInfo>>(await a.GetAsync("/v3.0/api/admin/settings/fields", token).ConfigureAwait(false), token).ConfigureAwait(false);
                        TestAssert.True(fields.Single(x => x.Path == "server.nodeId").EnvironmentOverridden && !fields.Single(x => x.Path == "server.publicUrl").EnvironmentOverridden, "override reported");
                        HttpResponseMessage changed = await a.PutAsync("/v3.0/api/admin/settings", Body("{\"server\":{\"nodeId\":\"node-2\"}}"), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.BadRequest, changed.StatusCode, "override refused");
                        TestAssert.True((await changed.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("EnvironmentOverridden", StringComparison.Ordinal), "EnvironmentOverridden code");
                        TestAssert.Equal(HttpStatusCode.OK, (await a.PutAsync("/v3.0/api/admin/settings", Body("{\"server\":{\"nodeId\":\"node-env\"}}"), token).ConfigureAwait(false)).StatusCode, "same value accepted");
                    }
                }),
                Cases.Async(suite, "WritableAndAccess", "Without a writable file updates answer 409, and non-admins are refused", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        HttpResponseMessage noFile = await a.PutAsync("/v3.0/api/admin/settings", Body("{\"auth\":{\"accessTokenMinutes\":45}}"), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.Conflict, noFile.StatusCode, "no settings file");
                        TestAssert.True((await noFile.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("SettingsNotWritable", StringComparison.Ordinal), "SettingsNotWritable code");
                        TestAssert.Equal(60, f.Settings.Auth.AccessTokenMinutes, "nothing applied without a file");
                        f.Server.RuntimeSettings.FilePath = Path.Combine(Path.GetTempPath(), "muxcloud-missing-" + Guid.NewGuid().ToString("N") + ".json");
                        TestAssert.Equal(HttpStatusCode.Conflict, (await a.PutAsync("/v3.0/api/admin/settings", Body("{\"auth\":{\"accessTokenMinutes\":45}}"), token).ConfigureAwait(false)).StatusCode, "missing settings file");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await a.PutAsync("/v3.0/api/admin/settings", Body("[1,2]"), token).ConfigureAwait(false)).StatusCode, "a non-object body");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await a.PutAsync("/v3.0/api/admin/settings", Body("{not json"), token).ConfigureAwait(false)).StatusCode, "invalid JSON");

                        await f.CreateVerifiedUserAsync("bob@example.com", "bob password 123", token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync("bob@example.com", "bob password 123", token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/admin/settings/fields", token).ConfigureAwait(false)).StatusCode, "fields need an admin");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.PutAsync("/v3.0/api/admin/settings", Body("{}"), token).ConfigureAwait(false)).StatusCode, "update needs an admin");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.PostAsync("/v3.0/api/admin/restart", null, token).ConfigureAwait(false)).StatusCode, "restart needs an admin");
                        }

                        using (HttpClient anonymous = f.BearerClient(null))
                        {
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync("/v3.0/api/admin/settings", Body("{}"), token).ConfigureAwait(false)).StatusCode, "update needs a user");
                        }
                    }
                }),
                Cases.Async(suite, "RestartRoute", "Restart answers 409 without a host and 202 with one, then raises the request once", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient a = await AdminAsync(f, token).ConfigureAwait(false))
                    {
                        HttpResponseMessage unavailable = await a.PostAsync("/v3.0/api/admin/restart", null, token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.Conflict, unavailable.StatusCode, "no restart host");
                        int raised = 0;
                        f.Server.RuntimeSettings.RestartRequested += (object? sender, EventArgs e) => Interlocked.Increment(ref raised);
                        TestAssert.Equal(HttpStatusCode.Accepted, (await a.PostAsync("/v3.0/api/admin/restart", null, token).ConfigureAwait(false)).StatusCode, "restart accepted");
                        TestAssert.Equal(HttpStatusCode.Accepted, (await a.PostAsync("/v3.0/api/admin/restart", null, token).ConfigureAwait(false)).StatusCode, "a second request is accepted");
                        TestAssert.True(await TestWait.UntilAsync(() => Volatile.Read(ref raised) == 1, token).ConfigureAwait(false), "restart raised");
                        await Task.Delay(400, token).ConfigureAwait(false);
                        TestAssert.Equal(1, Volatile.Read(ref raised), "raised once");
                        PagedResult<AuditRecord> audit = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "admin.restart" }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(audit.Items.Count >= 1, "restart audited");
                    }
                }),
                Cases.Sync(suite, "LoadFailsFast", "Loading a settings file with an invalid value fails with the field named", () =>
                {
                    string path = Path.Combine(Path.GetTempPath(), "muxcloud-settings-" + Guid.NewGuid().ToString("N") + ".json");
                    try
                    {
                        File.WriteAllText(path, "{\"Server\":{\"PublicUrl\":\"not a url\"},\"Auth\":{\"SigningKey\":\"" + new string('k', 40) + "\"}}");
                        InvalidDataException? error = null;
                        try
                        {
                            SettingsLoader.Load(path);
                        }
                        catch (InvalidDataException e)
                        {
                            error = e;
                        }

                        TestAssert.True(error != null && error.Message.Contains("server.publicUrl", StringComparison.Ordinal), "invalid public URL refused at load: " + error?.Message);
                    }
                    finally
                    {
                        File.Delete(path);
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task<HttpClient> AdminAsync(ServerFixture f, CancellationToken token)
        {
            LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
            return f.BearerClient(admin.AccessToken);
        }

        private static string WriteFile(ServerFixture f)
        {
            string path = Path.Combine(Path.GetTempPath(), "muxcloud-settings-" + Guid.NewGuid().ToString("N") + ".json");
            SettingsLoader.Save(f.Settings, path);
            f.Server.RuntimeSettings.FilePath = path;
            return path;
        }

        private static MuxCloudSettings ReadFile(string path)
        {
            return JsonSerializer.Deserialize<MuxCloudSettings>(File.ReadAllText(path), SettingsLoader.JsonOptions)!;
        }

        private static StringContent Body(string json)
        {
            return new StringContent(json, Encoding.UTF8, "application/json");
        }

        private static MuxCloudSettings FromJson(string path, long value)
        {
            string[] segments = path.Split('.');
            JsonNode node = JsonValue.Create(value);
            for (int i = segments.Length - 1; i >= 0; i--) node = new JsonObject { [segments[i]] = node };
            return JsonSerializer.Deserialize<MuxCloudSettings>(node.ToJsonString(), SettingsLoader.JsonOptions)!;
        }

        private static void CollectLeaves(JsonObject node, string prefix, List<string> leaves)
        {
            foreach (KeyValuePair<string, JsonNode?> property in node)
            {
                string path = prefix.Length == 0 ? property.Key : prefix + "." + property.Key;
                if (property.Value is JsonObject child) CollectLeaves(child, path, leaves);
                else leaves.Add(path);
            }
        }

        #endregion
    }
}
