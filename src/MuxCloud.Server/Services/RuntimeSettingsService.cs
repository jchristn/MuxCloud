namespace MuxCloud.Server.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Settings;
    using MuxCloud.Server.Handlers;

    /// <summary>
    /// Runtime settings management: validated updates that are written to the settings file, applied at once to the
    /// running server for live fields, and held for a restart otherwise; field metadata; and the restart request.
    /// Thread safety: updates are serialized; reads are safe concurrently.
    /// </summary>
    public class RuntimeSettingsService
    {
        #region Public-Members

        /// <summary>
        /// Process exit code the host uses after a requested restart, so a supervisor (Docker restart policy, systemd
        /// Restart=on-failure) starts the server again. Value 75.
        /// </summary>
        public const int RestartExitCode = 75;

        /// <summary>
        /// Settings file that updates are written to, or null when the server was built without one (updates then answer
        /// 409 SettingsNotWritable).
        /// </summary>
        public string? FilePath { get; set; } = null;

        /// <summary>
        /// Raised shortly after POST /v3.0/api/admin/restart is accepted. The host stops the server and exits with
        /// <see cref="RestartExitCode"/>. When nothing is subscribed, restart requests answer 409 RestartUnavailable.
        /// </summary>
        public event EventHandler? RestartRequested;

        /// <summary>
        /// Whether a host has subscribed to <see cref="RestartRequested"/>.
        /// </summary>
        public bool RestartAvailable
        {
            get { return RestartRequested != null; }
        }

        #endregion

        #region Private-Members

        private readonly MuxCloudSettings _Running;
        private readonly MuxCloudSettings _Saved;
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private readonly object _StateLock = new object();
        private int _RestartRequested = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="running">The running server's settings, which live changes modify in place.</param>
        /// <exception cref="ArgumentNullException">running is null.</exception>
        public RuntimeSettingsService(MuxCloudSettings running)
        {
            _Running = running ?? throw new ArgumentNullException(nameof(running));
            _Saved = Clone(running);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Field metadata for every setting.
        /// </summary>
        /// <returns>Fields in display order.</returns>
        public List<SettingsFieldInfo> Fields()
        {
            lock (_StateLock)
            {
                return BuildFields();
            }
        }

        /// <summary>
        /// The saved settings with secrets masked, field metadata, and status.
        /// </summary>
        /// <returns>Response.</returns>
        public AdminSettingsResponse Snapshot()
        {
            MuxCloudSettings copy;
            List<SettingsFieldInfo> fields;
            lock (_StateLock)
            {
                copy = Clone(_Saved);
                CopyLive(_Running, copy);
                fields = BuildFields();
            }

            foreach (SettingsField field in SettingsCatalog.All.Where(f => f.Secret))
            {
                string value = (string?)field.Read(copy) ?? String.Empty;
                field.Write(copy, value.Length == 0 ? SettingsField.SecretNotSetMask : SettingsField.SecretSetMask);
            }

            return new AdminSettingsResponse
            {
                Settings = copy,
                EnvironmentOverrides = _Running.EnvironmentOverrides.ToList(),
                Fields = fields,
                PendingRestart = fields.Where(f => f.PendingRestart).Select(f => f.Path).ToList(),
                Writable = SettingsUpdater.IsWritable(FilePath),
                RestartAvailable = RestartAvailable
            };
        }

        /// <summary>
        /// Validate and apply an update: write it to the settings file, apply live fields to the running server, and
        /// hold restart fields until the next start. Nothing changes when any field is invalid.
        /// </summary>
        /// <param name="body">Update body in the shape of the settings object.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The validated update; check <see cref="SettingsUpdate.IsValid"/>.</returns>
        /// <exception cref="ConflictException">409 SettingsNotWritable when the file is missing or read only.</exception>
        public async Task<SettingsUpdate> UpdateAsync(JsonElement body, CancellationToken token)
        {
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                SettingsUpdate update;
                lock (_StateLock)
                {
                    CopyLive(_Running, _Saved);
                    update = SettingsUpdater.Prepare(body, _Saved, _Running);
                }

                if (!update.IsValid || update.Changes.Count == 0) return update;
                if (String.IsNullOrWhiteSpace(FilePath)) throw new ConflictException(ErrorCodes.SettingsNotWritable, "This server was started without a settings file, so settings cannot be saved.");
                try
                {
                    SettingsUpdater.Persist(FilePath, update);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
                {
                    throw new ConflictException(ErrorCodes.SettingsNotWritable, "The settings file could not be written (" + e.Message + "). Mount it read-write to change settings here.");
                }

                lock (_StateLock)
                {
                    SettingsUpdater.Apply(_Saved, update, false);
                    SettingsUpdater.Apply(_Running, update, true);
                }

                return update;
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <summary>
        /// Ask the host to restart the server. The request is raised once, after a short delay so the response can be
        /// sent first; later calls return true without raising it again.
        /// </summary>
        /// <returns>True when the request was raised or already pending; false when no host can restart the server.</returns>
        public bool RequestRestart()
        {
            if (!RestartAvailable) return false;
            if (Interlocked.Exchange(ref _RestartRequested, 1) == 1) return true;
            _ = Task.Run(async () =>
            {
                await Task.Delay(250, CancellationToken.None).ConfigureAwait(false);
                RestartRequested?.Invoke(this, EventArgs.Empty);
            }, CancellationToken.None);
            return true;
        }

        #endregion

        #region Private-Methods

        private List<SettingsFieldInfo> BuildFields()
        {
            MuxCloudSettings defaults = new MuxCloudSettings();
            List<SettingsFieldInfo> fields = new List<SettingsFieldInfo>();
            foreach (SettingsField field in SettingsCatalog.All)
            {
                fields.Add(new SettingsFieldInfo
                {
                    Path = field.Path,
                    Section = field.Section,
                    Type = field.Type,
                    ApplyMode = field.ApplyMode,
                    Secret = field.Secret,
                    Minimum = field.Minimum,
                    Maximum = field.Maximum,
                    Default = field.Secret ? null : field.Read(defaults),
                    AllowedValues = field.AllowedValues.ToList(),
                    Format = field.Format,
                    EnvironmentVariable = field.EnvironmentVariable,
                    EnvironmentOverridden = SettingsCatalog.IsEnvironmentOverridden(_Running, field),
                    PendingRestart = IsPending(field),
                    Description = field.Description
                });
            }

            return fields;
        }

        private bool IsPending(SettingsField field)
        {
            return field.ApplyMode == SettingsApplyModeEnum.Restart && !SettingsField.ValuesEqual(field.Read(_Saved), field.Read(_Running));
        }

        private static void CopyLive(MuxCloudSettings from, MuxCloudSettings to)
        {
            // Live fields always hold the running value, including values a host set directly on the running settings.
            foreach (SettingsField field in SettingsCatalog.All.Where(f => f.ApplyMode == SettingsApplyModeEnum.Live)) field.Write(to, field.Read(from));
        }

        private static MuxCloudSettings Clone(MuxCloudSettings settings)
        {
            return JsonSerializer.Deserialize<MuxCloudSettings>(JsonSerializer.Serialize(settings, SettingsLoader.JsonOptions), SettingsLoader.JsonOptions) ?? new MuxCloudSettings();
        }

        #endregion
    }
}
