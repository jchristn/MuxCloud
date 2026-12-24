namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Italian email strings.
    /// </summary>
    internal static class EmailCatalogIt
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Ciao {firstName}," },
            { "common.greeting_anonymous", "Ciao," },
            { "layout.button_fallback", "Se il pulsante non funziona, copia questo link nel browser:" },
            { "layout.questions", "Domande?" },
            { "layout.privacy", "Informativa sulla privacy" },
            { "layout.terms", "Termini di servizio" },
            { "layout.preferences", "Preferenze email" },
            { "verify_email.subject", "Conferma la tua email per Mux Cloud" },
            { "verify_email.preheader", "Un clic e le tue macchine saranno a un accesso di distanza." },
            { "verify_email.heading", "Conferma il tuo indirizzo email" },
            { "verify_email.intro", "Grazie per esserti registrato a Mux Cloud. Conferma questo indirizzo e potrai collegare le tue macchine e usare mux dal browser o dal telefono." },
            { "verify_email.button", "Conferma email" },
            { "verify_email.expiry", "Il link funziona una sola volta. Gli account non confermati entro {minutes} minuti dalla registrazione vengono eliminati. Se non hai creato un account, ignora questa email." },
            { "welcome.subject", "Benvenuto in Mux Cloud" },
            { "welcome.preheader", "Collega una macchina e riprendi le tue conversazioni ovunque." },
            { "welcome.heading", "È tutto pronto" },
            { "welcome.intro", "La tua email è confermata. Per raggiungere una macchina da qualsiasi luogo, accedi a Mux Cloud da mux su quella macchina:" },
            { "welcome.step_terminal", "Terminale: esegui {command}" },
            { "welcome.step_desktop", "App desktop o VS Code: apri Mux Cloud e accedi" },
            { "welcome.step_dashboard", "Dashboard locale: Impostazioni, poi Mux Cloud" },
            { "welcome.outro", "Quando compare Connected, apri Mux Cloud e scegli la macchina. Avrai le sue conversazioni esattamente come se fossi seduto davanti." },
            { "welcome.button", "Apri Mux Cloud" },
            { "password_reset.subject", "Reimposta la password di Mux Cloud" },
            { "password_reset.preheader", "Scegli una nuova password. Il link scade tra un'ora." },
            { "password_reset.heading", "Reimposta la password" },
            { "password_reset.intro", "Qualcuno ha chiesto di reimpostare la password di questo account Mux Cloud. Se sei stato tu, scegli una nuova password qui sotto." },
            { "password_reset.button", "Scegli una nuova password" },
            { "password_reset.notice", "Il link funziona una sola volta e scade tra 1 ora. La reimpostazione chiude tutte le tue sessioni. Se non l'hai richiesta, ignora questa email e la tua password resterà invariata." },
            { "password_changed.subject", "La password di Mux Cloud è stata cambiata" },
            { "password_changed.preheader", "Se non sei stato tu, contattaci subito." },
            { "password_changed.heading", "La tua password è stata cambiata" },
            { "password_changed.body", "La password del tuo account Mux Cloud è stata cambiata il {when}. Le altre sessioni sono state chiuse." },
            { "password_changed.warning", "Se non hai fatto tu questa modifica, reimposta subito la password e scrivi a {supportAddress}. Chiunque abbia la tua password può controllare le tue macchine collegate." },
            { "machine_enrolled.subject", "Nuova macchina collegata a Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "Una macchina è appena stata collegata al tuo account." },
            { "machine_enrolled.heading", "È stata collegata una nuova macchina" },
            { "machine_enrolled.intro", "Una macchina è stata collegata al tuo account Mux Cloud. Chiunque abbia effettuato l'accesso al tuo account ora può usare mux su di essa, inclusa l'approvazione di strumenti." },
            { "machine_enrolled.field_machine", "Macchina" },
            { "machine_enrolled.field_host", "Host" },
            { "machine_enrolled.field_system", "Sistema" },
            { "machine_enrolled.field_ip", "Dall'IP" },
            { "machine_enrolled.field_when", "Quando" },
            { "machine_enrolled.warning", "Non sei stato tu? Revoca la macchina e cambia subito la password." },
            { "machine_enrolled.button", "Controlla la macchina" },
            { "machine_revoked.subject", "Macchina rimossa da Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "Non potrà più collegarsi finché non accederà di nuovo." },
            { "machine_revoked.heading", "Una macchina è stata revocata" },
            { "machine_revoked.body", "{machineName} è stata revocata e disconnessa dal tuo account Mux Cloud. Per usarla di nuovo da remoto, accedi a Mux Cloud da mux su quella macchina." },
            { "tenant_invitation.subject", "{invitedBy} ti ha invitato in {tenantName} su Mux Cloud" },
            { "tenant_invitation.preheader", "Entra come {role}." },
            { "tenant_invitation.heading", "Hai un invito per {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} ti ha invitato a unirti a {tenantName} su Mux Cloud come {role}. Accedi o crea un account con questo indirizzo email, poi accetta l'invito." },
            { "tenant_invitation.button", "Vedi l'invito" },
            { "tenant_invitation.expiry", "L'invito scade tra {days} giorni. Se non te lo aspettavi, puoi ignorare questa email." },
            { "account_deleted.subject", "Il tuo account Mux Cloud è stato eliminato" },
            { "account_deleted.preheader", "Le tue macchine sono state disconnesse e i dati del tuo account rimossi." },
            { "account_deleted.heading", "Il tuo account è stato eliminato" },
            { "account_deleted.body", "Il tuo account Mux Cloud e il suo elenco di macchine sono stati eliminati, e tutte le macchine sono state disconnesse. Mux Cloud non ha mai archiviato le conversazioni; restano sulle tue macchine." },
            { "account_deleted.support", "Se non l'hai richiesto, scrivi a {supportAddress}." },
            { "admin_test.subject", "Email di prova di Mux Cloud" },
            { "admin_test.preheader", "L'invio delle email funziona." },
            { "admin_test.heading", "L'invio delle email funziona" },
            { "admin_test.body", "Questo è un messaggio di prova di Mux Cloud. Se riesci a leggerlo, la posta in uscita è configurata correttamente." },
            { "admin_test.field_node", "Nodo" },
            { "admin_test.field_provider", "Provider" },
            { "admin_test.field_sent", "Inviata" }
        };
    }
}
