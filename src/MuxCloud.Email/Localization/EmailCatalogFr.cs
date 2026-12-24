namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// French email strings.
    /// </summary>
    internal static class EmailCatalogFr
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Bonjour {firstName}," },
            { "common.greeting_anonymous", "Bonjour," },
            { "layout.button_fallback", "Si le bouton ne fonctionne pas, copiez ce lien dans votre navigateur :" },
            { "layout.questions", "Des questions ?" },
            { "layout.privacy", "Politique de confidentialité" },
            { "layout.terms", "Conditions d'utilisation" },
            { "layout.preferences", "Préférences e-mail" },
            { "verify_email.subject", "Confirmez votre e-mail pour Mux Cloud" },
            { "verify_email.preheader", "Un clic, et vos machines ne sont plus qu'à une connexion de vous." },
            { "verify_email.heading", "Confirmez votre adresse e-mail" },
            { "verify_email.intro", "Merci de vous être inscrit à Mux Cloud. Confirmez cette adresse pour connecter vos machines et utiliser mux depuis votre navigateur ou votre téléphone." },
            { "verify_email.button", "Confirmer l'e-mail" },
            { "verify_email.expiry", "Le lien ne fonctionne qu'une fois. Les comptes non confirmés dans les {minutes} minutes suivant l'inscription sont supprimés. Si vous n'avez pas créé de compte, ignorez cet e-mail." },
            { "welcome.subject", "Bienvenue sur Mux Cloud" },
            { "welcome.preheader", "Connectez une machine et reprenez vos conversations où que vous soyez." },
            { "welcome.heading", "Tout est prêt" },
            { "welcome.intro", "Votre e-mail est confirmé. Pour accéder à une machine de n'importe où, connectez-vous à Mux Cloud depuis mux sur cette machine :" },
            { "welcome.step_terminal", "Terminal : exécutez {command}" },
            { "welcome.step_desktop", "Application de bureau ou VS Code : ouvrez Mux Cloud et connectez-vous" },
            { "welcome.step_dashboard", "Tableau de bord local : Paramètres, puis Mux Cloud" },
            { "welcome.outro", "Une fois l'état Connected affiché, ouvrez Mux Cloud et choisissez la machine. Vous retrouvez ses conversations exactement comme si vous étiez devant." },
            { "welcome.button", "Ouvrir Mux Cloud" },
            { "password_reset.subject", "Réinitialisez votre mot de passe Mux Cloud" },
            { "password_reset.preheader", "Choisissez un nouveau mot de passe. Le lien expire dans une heure." },
            { "password_reset.heading", "Réinitialisez votre mot de passe" },
            { "password_reset.intro", "Quelqu'un a demandé la réinitialisation du mot de passe de ce compte Mux Cloud. Si c'était vous, choisissez un nouveau mot de passe ci-dessous." },
            { "password_reset.button", "Choisir un nouveau mot de passe" },
            { "password_reset.notice", "Le lien ne fonctionne qu'une fois et expire dans 1 heure. La réinitialisation vous déconnecte partout. Si vous n'êtes pas à l'origine de cette demande, ignorez cet e-mail : votre mot de passe reste inchangé." },
            { "password_changed.subject", "Votre mot de passe Mux Cloud a été modifié" },
            { "password_changed.preheader", "Si ce n'était pas vous, contactez-nous immédiatement." },
            { "password_changed.heading", "Votre mot de passe a été modifié" },
            { "password_changed.body", "Le mot de passe de votre compte Mux Cloud a été modifié le {when}. Les autres sessions ont été déconnectées." },
            { "password_changed.warning", "Si vous n'êtes pas à l'origine de ce changement, réinitialisez votre mot de passe maintenant et écrivez à {supportAddress}. Toute personne qui connaît votre mot de passe peut piloter vos machines connectées." },
            { "machine_enrolled.subject", "Nouvelle machine connectée à Mux Cloud : {machineName}" },
            { "machine_enrolled.preheader", "Une machine vient d'être connectée à votre compte." },
            { "machine_enrolled.heading", "Une nouvelle machine a été connectée" },
            { "machine_enrolled.intro", "Une machine a été connectée à votre compte Mux Cloud. Toute personne connectée à votre compte peut désormais y utiliser mux, y compris approuver des outils." },
            { "machine_enrolled.field_machine", "Machine" },
            { "machine_enrolled.field_host", "Hôte" },
            { "machine_enrolled.field_system", "Système" },
            { "machine_enrolled.field_ip", "Depuis l'IP" },
            { "machine_enrolled.field_when", "Date" },
            { "machine_enrolled.warning", "Ce n'était pas vous ? Révoquez la machine et changez votre mot de passe dès maintenant." },
            { "machine_enrolled.button", "Examiner la machine" },
            { "machine_revoked.subject", "Machine retirée de Mux Cloud : {machineName}" },
            { "machine_revoked.preheader", "Elle ne pourra plus se connecter tant qu'elle n'aura pas été reconnectée à Mux Cloud." },
            { "machine_revoked.heading", "Une machine a été révoquée" },
            { "machine_revoked.body", "{machineName} a été révoquée et déconnectée de votre compte Mux Cloud. Pour l'utiliser de nouveau à distance, connectez-vous à Mux Cloud depuis mux sur cette machine." },
            { "tenant_invitation.subject", "{invitedBy} vous invite à rejoindre {tenantName} sur Mux Cloud" },
            { "tenant_invitation.preheader", "Rôle proposé : {role}." },
            { "tenant_invitation.heading", "Vous êtes invité à rejoindre {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} vous invite à rejoindre {tenantName} sur Mux Cloud en tant que {role}. Connectez-vous ou créez un compte avec cette adresse e-mail, puis acceptez l'invitation." },
            { "tenant_invitation.button", "Voir l'invitation" },
            { "tenant_invitation.expiry", "L'invitation expire dans {days} jours. Si vous ne l'attendiez pas, vous pouvez ignorer cet e-mail." },
            { "account_deleted.subject", "Votre compte Mux Cloud a été supprimé" },
            { "account_deleted.preheader", "Vos machines ont été déconnectées et les données de votre compte supprimées." },
            { "account_deleted.heading", "Votre compte a été supprimé" },
            { "account_deleted.body", "Votre compte Mux Cloud et sa liste de machines ont été supprimés, et toutes les machines ont été déconnectées. Mux Cloud n'a jamais stocké vos conversations : elles restent sur vos machines." },
            { "account_deleted.support", "Si vous n'êtes pas à l'origine de cette demande, écrivez à {supportAddress}." },
            { "admin_test.subject", "E-mail de test Mux Cloud" },
            { "admin_test.preheader", "L'envoi d'e-mails fonctionne." },
            { "admin_test.heading", "L'envoi d'e-mails fonctionne" },
            { "admin_test.body", "Ceci est un message de test de Mux Cloud. Si vous pouvez le lire, l'envoi d'e-mails sortants est correctement configuré." },
            { "admin_test.field_node", "Nœud" },
            { "admin_test.field_provider", "Fournisseur" },
            { "admin_test.field_sent", "Envoyé" }
        };
    }
}
