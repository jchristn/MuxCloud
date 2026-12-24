namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// English email strings, the source catalog. Every other locale has the same keys and the same {placeholders}.
    /// </summary>
    internal static class EmailCatalogEn
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Hi {firstName}," },
            { "common.greeting_anonymous", "Hi," },
            { "layout.button_fallback", "If the button does not work, copy this link into your browser:" },
            { "layout.questions", "Questions?" },
            { "layout.privacy", "Privacy policy" },
            { "layout.terms", "Terms of service" },
            { "layout.preferences", "Email preferences" },
            { "verify_email.subject", "Confirm your email for Mux Cloud" },
            { "verify_email.preheader", "One click and your machines are a sign-in away." },
            { "verify_email.heading", "Confirm your email address" },
            { "verify_email.intro", "Thanks for signing up for Mux Cloud. Confirm this address and you can connect your machines and use mux from your browser or phone." },
            { "verify_email.button", "Confirm email" },
            { "verify_email.expiry", "The link works once. Accounts not confirmed within {minutes} minutes of signing up are deleted. If you did not create an account, ignore this email." },
            { "welcome.subject", "Welcome to Mux Cloud" },
            { "welcome.preheader", "Connect a machine and pick up your conversations anywhere." },
            { "welcome.heading", "You are all set" },
            { "welcome.intro", "Your email is confirmed. To reach a machine from anywhere, sign in to Mux Cloud from mux on that machine:" },
            { "welcome.step_terminal", "Terminal: run {command}" },
            { "welcome.step_desktop", "Desktop app or VS Code: open Mux Cloud and sign in" },
            { "welcome.step_dashboard", "Local dashboard: Settings, then Mux Cloud" },
            { "welcome.outro", "Once it shows Connected, open Mux Cloud and pick the machine. You get its conversations exactly as if you were sitting at it." },
            { "welcome.button", "Open Mux Cloud" },
            { "password_reset.subject", "Reset your Mux Cloud password" },
            { "password_reset.preheader", "Choose a new password. The link expires in an hour." },
            { "password_reset.heading", "Reset your password" },
            { "password_reset.intro", "Someone asked to reset the password for this Mux Cloud account. If that was you, choose a new password below." },
            { "password_reset.button", "Choose a new password" },
            { "password_reset.notice", "The link works once and expires in 1 hour. Resetting signs you out everywhere. If you did not ask for this, ignore this email and your password stays the same." },
            { "password_changed.subject", "Your Mux Cloud password changed" },
            { "password_changed.preheader", "If this was not you, contact us right away." },
            { "password_changed.heading", "Your password changed" },
            { "password_changed.body", "The password for your Mux Cloud account was changed on {when}. Other sessions were signed out." },
            { "password_changed.warning", "If you did not make this change, reset your password now and email {supportAddress}. Anyone with your password can operate your connected machines." },
            { "machine_enrolled.subject", "New machine connected to Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "A machine was just connected to your account." },
            { "machine_enrolled.heading", "A new machine was connected" },
            { "machine_enrolled.intro", "A machine was connected to your Mux Cloud account. Anyone signed in to your account can now use mux on it, including approving tools." },
            { "machine_enrolled.field_machine", "Machine" },
            { "machine_enrolled.field_host", "Host" },
            { "machine_enrolled.field_system", "System" },
            { "machine_enrolled.field_ip", "From IP" },
            { "machine_enrolled.field_when", "When" },
            { "machine_enrolled.warning", "Not you? Revoke the machine and change your password now." },
            { "machine_enrolled.button", "Review machine" },
            { "machine_revoked.subject", "Machine removed from Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "It can no longer connect until it signs in again." },
            { "machine_revoked.heading", "A machine was revoked" },
            { "machine_revoked.body", "{machineName} was revoked and disconnected from your Mux Cloud account. To use it remotely again, sign in to Mux Cloud from mux on that machine." },
            { "tenant_invitation.subject", "{invitedBy} invited you to {tenantName} on Mux Cloud" },
            { "tenant_invitation.preheader", "Join as {role}." },
            { "tenant_invitation.heading", "You are invited to {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} invited you to join {tenantName} on Mux Cloud as {role}. Sign in or create an account with this email address, then accept the invitation." },
            { "tenant_invitation.button", "Review the invitation" },
            { "tenant_invitation.expiry", "The invitation expires in {days} days. If you did not expect it, you can ignore this email." },
            { "account_deleted.subject", "Your Mux Cloud account was deleted" },
            { "account_deleted.preheader", "Your machines were disconnected and your account data removed." },
            { "account_deleted.heading", "Your account was deleted" },
            { "account_deleted.body", "Your Mux Cloud account and its machine list were deleted, and every machine was disconnected. Conversations were never stored by Mux Cloud; they remain on your machines." },
            { "account_deleted.support", "If you did not ask for this, email {supportAddress}." },
            { "admin_test.subject", "Mux Cloud test email" },
            { "admin_test.preheader", "Email delivery works." },
            { "admin_test.heading", "Email delivery works" },
            { "admin_test.body", "This is a test message from Mux Cloud. If you can read it, outgoing email is configured correctly." },
            { "admin_test.field_node", "Node" },
            { "admin_test.field_provider", "Provider" },
            { "admin_test.field_sent", "Sent" }
        };
    }
}
