namespace MuxCloud.Core.Settings
{
    using System;
    using System.IO;
    using System.Text.Json;

    /// <summary>
    /// Validates settings update bodies against <see cref="SettingsCatalog"/> and applies changes to settings objects
    /// and the settings file. An update body has the shape of the settings object returned by
    /// GET /v3.0/api/admin/settings, with any subset of sections and fields; property names match ignoring case.
    /// Secrets sent back as "(set)" or "(not set)" are left unchanged, and fields overridden by environment variables
    /// may only be sent with their current value.
    /// Thread safety: stateless; callers serialize updates to the same settings objects.
    /// </summary>
    public static class SettingsUpdater
    {
        #region Public-Methods

        /// <summary>
        /// Validate an update body.
        /// </summary>
        /// <param name="body">JSON object.</param>
        /// <param name="saved">Saved settings (the running settings plus changes waiting for a restart); unchanged values are skipped.</param>
        /// <param name="running">Running settings, which carry the environment overrides.</param>
        /// <returns>Errors or changes.</returns>
        /// <exception cref="ArgumentNullException">saved or running is null.</exception>
        public static SettingsUpdate Prepare(JsonElement body, MuxCloudSettings saved, MuxCloudSettings running)
        {
            ArgumentNullException.ThrowIfNull(saved);
            ArgumentNullException.ThrowIfNull(running);
            SettingsUpdate update = new SettingsUpdate();
            if (body.ValueKind != JsonValueKind.Object)
            {
                update.Errors.Add(new SettingsFieldError(String.Empty, "InvalidType", "The body must be a settings object."));
                return update;
            }

            Walk(body, String.Empty, saved, running, update);
            return update;
        }

        /// <summary>
        /// Write changes to a settings object.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="update">Validated update.</param>
        /// <param name="liveOnly">Only write fields that apply live.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Apply(MuxCloudSettings settings, SettingsUpdate update, bool liveOnly)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(update);
            foreach (SettingsChange change in update.Changes)
            {
                if (liveOnly && change.Field.ApplyMode != Enums.SettingsApplyModeEnum.Live) continue;
                change.Field.Write(settings, change.Value);
            }
        }

        /// <summary>
        /// Write changes to the settings file in place, leaving every other value in the file as it is. Environment
        /// values are never written because environment-overridden fields cannot change. The file is rewritten in place
        /// rather than replaced, so a single-file Docker bind mount keeps working.
        /// </summary>
        /// <param name="path">Settings file path.</param>
        /// <param name="update">Validated update.</param>
        /// <exception cref="ArgumentException">path is blank.</exception>
        /// <exception cref="ArgumentNullException">update is null.</exception>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        /// <exception cref="IOException">The file cannot be read or written.</exception>
        /// <exception cref="UnauthorizedAccessException">The file is read only.</exception>
        /// <exception cref="InvalidDataException">The file is not valid settings JSON.</exception>
        public static void Persist(string path, SettingsUpdate update)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new ArgumentException("A settings file path is required.", nameof(path));
            ArgumentNullException.ThrowIfNull(update);
            if (!File.Exists(path)) throw new FileNotFoundException("Settings file '" + path + "' does not exist.", path);
            MuxCloudSettings file;
            try
            {
                file = JsonSerializer.Deserialize<MuxCloudSettings>(File.ReadAllText(path), SettingsLoader.JsonOptions) ?? new MuxCloudSettings();
            }
            catch (JsonException e)
            {
                throw new InvalidDataException("Settings file '" + path + "' is not valid JSON: " + e.Message, e);
            }

            Apply(file, update, false);
            SettingsLoader.Save(file, path);
        }

        /// <summary>
        /// Whether a settings file exists and can be opened for writing.
        /// </summary>
        /// <param name="path">Path, or null.</param>
        /// <returns>True when writable.</returns>
        public static bool IsWritable(string? path)
        {
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                {
                    return stream.CanWrite;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        #endregion

        #region Private-Methods

        private static void Walk(JsonElement element, string prefix, MuxCloudSettings saved, MuxCloudSettings running, SettingsUpdate update)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                string path = prefix.Length == 0 ? property.Name : prefix + "." + property.Name;
                SettingsField? field = SettingsCatalog.Find(path);
                if (field != null)
                {
                    Consider(field, property.Value, saved, running, update);
                }
                else if (SettingsCatalog.IsGroup(path))
                {
                    if (property.Value.ValueKind == JsonValueKind.Object) Walk(property.Value, path, saved, running, update);
                    else if (property.Value.ValueKind != JsonValueKind.Null) update.Errors.Add(new SettingsFieldError(path, "InvalidType", path + " must be an object."));
                }
                else if (prefix.Length == 0 && String.Equals(property.Name, "createdUtc", StringComparison.OrdinalIgnoreCase))
                {
                    // Read only; sent back unchanged by clients that round-trip the GET body.
                }
                else
                {
                    update.Errors.Add(new SettingsFieldError(path, "UnknownSetting", path + " is not a setting."));
                }
            }
        }

        private static void Consider(SettingsField field, JsonElement value, MuxCloudSettings saved, MuxCloudSettings running, SettingsUpdate update)
        {
            if (field.Secret && (SettingsField.IsMask(value) || value.ValueKind == JsonValueKind.Null)) return;
            SettingsFieldError? error = field.Parse(value, out object? parsed);
            if (error != null)
            {
                update.Errors.Add(error);
                return;
            }

            if (SettingsCatalog.IsEnvironmentOverridden(running, field))
            {
                if (!SettingsField.ValuesEqual(parsed, field.Read(running)))
                {
                    string source = field.EnvironmentVariable ?? "an environment variable";
                    update.Errors.Add(new SettingsFieldError(field.Path, "EnvironmentOverridden", field.Path + " is set by " + source + " and cannot be changed here."));
                }

                return;
            }

            if (SettingsField.ValuesEqual(parsed, field.Read(saved))) return;
            update.Changes.RemoveAll(c => c.Field == field);
            update.Changes.Add(new SettingsChange(field, parsed));
        }

        #endregion
    }
}
