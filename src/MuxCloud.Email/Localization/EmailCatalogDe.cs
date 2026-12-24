namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// German email strings.
    /// </summary>
    internal static class EmailCatalogDe
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Hallo {firstName}," },
            { "common.greeting_anonymous", "Hallo," },
            { "layout.button_fallback", "Falls die Schaltfläche nicht funktioniert, kopiere diesen Link in deinen Browser:" },
            { "layout.questions", "Fragen?" },
            { "layout.privacy", "Datenschutzerklärung" },
            { "layout.terms", "Nutzungsbedingungen" },
            { "layout.preferences", "E-Mail-Einstellungen" },
            { "verify_email.subject", "Bestätige deine E-Mail-Adresse für Mux Cloud" },
            { "verify_email.preheader", "Ein Klick, und deine Rechner sind nur eine Anmeldung entfernt." },
            { "verify_email.heading", "Bestätige deine E-Mail-Adresse" },
            { "verify_email.intro", "Danke für deine Registrierung bei Mux Cloud. Bestätige diese Adresse, dann kannst du deine Rechner verbinden und mux im Browser oder auf dem Smartphone nutzen." },
            { "verify_email.button", "E-Mail bestätigen" },
            { "verify_email.expiry", "Der Link funktioniert einmal. Konten, die nicht innerhalb von {minutes} Minuten nach der Registrierung bestätigt werden, werden gelöscht. Falls du kein Konto erstellt hast, ignoriere diese E-Mail." },
            { "welcome.subject", "Willkommen bei Mux Cloud" },
            { "welcome.preheader", "Verbinde einen Rechner und setze deine Unterhaltungen überall fort." },
            { "welcome.heading", "Alles bereit" },
            { "welcome.intro", "Deine E-Mail-Adresse ist bestätigt. Um einen Rechner von überall zu erreichen, melde dich auf diesem Rechner in mux bei Mux Cloud an:" },
            { "welcome.step_terminal", "Terminal: führe {command} aus" },
            { "welcome.step_desktop", "Desktop-App oder VS Code: Mux Cloud öffnen und anmelden" },
            { "welcome.step_dashboard", "Lokales Dashboard: Einstellungen, dann Mux Cloud" },
            { "welcome.outro", "Sobald Connected angezeigt wird, öffne Mux Cloud und wähle den Rechner. Du siehst seine Unterhaltungen genau so, als würdest du davor sitzen." },
            { "welcome.button", "Mux Cloud öffnen" },
            { "password_reset.subject", "Setze dein Mux Cloud-Passwort zurück" },
            { "password_reset.preheader", "Wähle ein neues Passwort. Der Link läuft in einer Stunde ab." },
            { "password_reset.heading", "Passwort zurücksetzen" },
            { "password_reset.intro", "Jemand hat angefordert, das Passwort für dieses Mux Cloud-Konto zurückzusetzen. Falls du das warst, wähle unten ein neues Passwort." },
            { "password_reset.button", "Neues Passwort wählen" },
            { "password_reset.notice", "Der Link funktioniert einmal und läuft in 1 Stunde ab. Durch das Zurücksetzen wirst du überall abgemeldet. Falls du das nicht angefordert hast, ignoriere diese E-Mail; dein Passwort bleibt unverändert." },
            { "password_changed.subject", "Dein Mux Cloud-Passwort wurde geändert" },
            { "password_changed.preheader", "Falls du das nicht warst, kontaktiere uns sofort." },
            { "password_changed.heading", "Dein Passwort wurde geändert" },
            { "password_changed.body", "Das Passwort für dein Mux Cloud-Konto wurde am {when} geändert. Andere Sitzungen wurden abgemeldet." },
            { "password_changed.warning", "Falls du diese Änderung nicht vorgenommen hast, setze dein Passwort jetzt zurück und schreibe an {supportAddress}. Wer dein Passwort kennt, kann deine verbundenen Rechner steuern." },
            { "machine_enrolled.subject", "Neuer Rechner mit Mux Cloud verbunden: {machineName}" },
            { "machine_enrolled.preheader", "Gerade wurde ein Rechner mit deinem Konto verbunden." },
            { "machine_enrolled.heading", "Ein neuer Rechner wurde verbunden" },
            { "machine_enrolled.intro", "Ein Rechner wurde mit deinem Mux Cloud-Konto verbunden. Wer bei deinem Konto angemeldet ist, kann jetzt mux darauf nutzen, einschließlich der Freigabe von Werkzeugen." },
            { "machine_enrolled.field_machine", "Rechner" },
            { "machine_enrolled.field_host", "Host" },
            { "machine_enrolled.field_system", "System" },
            { "machine_enrolled.field_ip", "Von IP" },
            { "machine_enrolled.field_when", "Zeitpunkt" },
            { "machine_enrolled.warning", "Das warst nicht du? Widerrufe den Rechner und ändere sofort dein Passwort." },
            { "machine_enrolled.button", "Rechner prüfen" },
            { "machine_revoked.subject", "Rechner aus Mux Cloud entfernt: {machineName}" },
            { "machine_revoked.preheader", "Er kann sich erst wieder verbinden, wenn er erneut angemeldet wird." },
            { "machine_revoked.heading", "Ein Rechner wurde widerrufen" },
            { "machine_revoked.body", "{machineName} wurde widerrufen und von deinem Mux Cloud-Konto getrennt. Um ihn wieder aus der Ferne zu nutzen, melde dich auf diesem Rechner in mux bei Mux Cloud an." },
            { "tenant_invitation.subject", "{invitedBy} hat dich zu {tenantName} auf Mux Cloud eingeladen" },
            { "tenant_invitation.preheader", "Tritt als {role} bei." },
            { "tenant_invitation.heading", "Du bist zu {tenantName} eingeladen" },
            { "tenant_invitation.body", "{invitedBy} hat dich eingeladen, {tenantName} auf Mux Cloud als {role} beizutreten. Melde dich mit dieser E-Mail-Adresse an oder erstelle ein Konto und nimm dann die Einladung an." },
            { "tenant_invitation.button", "Einladung ansehen" },
            { "tenant_invitation.expiry", "Die Einladung läuft in {days} Tagen ab. Falls du sie nicht erwartet hast, kannst du diese E-Mail ignorieren." },
            { "account_deleted.subject", "Dein Mux Cloud-Konto wurde gelöscht" },
            { "account_deleted.preheader", "Deine Rechner wurden getrennt und deine Kontodaten entfernt." },
            { "account_deleted.heading", "Dein Konto wurde gelöscht" },
            { "account_deleted.body", "Dein Mux Cloud-Konto und seine Rechnerliste wurden gelöscht, und alle Rechner wurden getrennt. Unterhaltungen wurden nie von Mux Cloud gespeichert; sie bleiben auf deinen Rechnern." },
            { "account_deleted.support", "Falls du das nicht angefordert hast, schreibe an {supportAddress}." },
            { "admin_test.subject", "Mux Cloud-Test-E-Mail" },
            { "admin_test.preheader", "Der E-Mail-Versand funktioniert." },
            { "admin_test.heading", "Der E-Mail-Versand funktioniert" },
            { "admin_test.body", "Dies ist eine Testnachricht von Mux Cloud. Wenn du sie lesen kannst, ist der ausgehende E-Mail-Versand korrekt konfiguriert." },
            { "admin_test.field_node", "Knoten" },
            { "admin_test.field_provider", "Anbieter" },
            { "admin_test.field_sent", "Gesendet" }
        };
    }
}
