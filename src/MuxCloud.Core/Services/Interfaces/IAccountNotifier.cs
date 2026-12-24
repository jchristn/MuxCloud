namespace MuxCloud.Core.Services.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Sends account and security notifications (implemented by the email module). Implementations must not throw for
    /// delivery failures; they log and return.
    /// </summary>
    public interface IAccountNotifier
    {
        /// <summary>
        /// Ask the user to confirm their email address.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="link">Verification link.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendVerificationAsync(User user, string link, CancellationToken token = default);

        /// <summary>
        /// Welcome a verified user.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendWelcomeAsync(User user, CancellationToken token = default);

        /// <summary>
        /// Send a password reset link.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="link">Reset link.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendPasswordResetAsync(User user, string link, CancellationToken token = default);

        /// <summary>
        /// Tell the user their password changed.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendPasswordChangedAsync(User user, CancellationToken token = default);

        /// <summary>
        /// Security notice: a new machine was connected to the account.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="machine">Machine.</param>
        /// <param name="sourceIp">IP address of the enrollment.</param>
        /// <param name="revokeLink">Link to review and revoke the machine.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendMachineEnrolledAsync(User user, Machine machine, string sourceIp, string revokeLink, CancellationToken token = default);

        /// <summary>
        /// Tell the user a machine was revoked.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="machine">Machine.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendMachineRevokedAsync(User user, Machine machine, CancellationToken token = default);

        /// <summary>
        /// Invite someone to a tenant.
        /// </summary>
        /// <param name="invitation">Invitation.</param>
        /// <param name="tenantName">Tenant name.</param>
        /// <param name="invitedBy">Who invited them (name or email).</param>
        /// <param name="link">Invitations page of the web app.</param>
        /// <param name="locale">Locale to write in: the invitee's when they already have an account, else the inviter's.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendInvitationAsync(Invitation invitation, string tenantName, string invitedBy, string link, string locale, CancellationToken token = default);

        /// <summary>
        /// Confirm that the account was deleted.
        /// </summary>
        /// <param name="user">The deleted user.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SendAccountDeletedAsync(User user, CancellationToken token = default);

        /// <summary>
        /// Send the administrative test message.
        /// </summary>
        /// <param name="to">Recipient.</param>
        /// <param name="locale">Locale to write in, normally the requesting administrator's.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the message was accepted for delivery.</returns>
        Task<bool> SendTestAsync(string to, string locale, CancellationToken token = default);

        /// <summary>
        /// Tell an operator that an account was created.
        /// </summary>
        /// <param name="to">Operator address.</param>
        /// <param name="user">New user.</param>
        /// <param name="sourceIp">IP the signup came from.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the provider accepted the message.</returns>
        Task<bool> SendSignupAlertAsync(string to, User user, string sourceIp, CancellationToken token = default);

        /// <summary>
        /// Tell an operator how many signups came in after the hourly alert limit was reached.
        /// </summary>
        /// <param name="to">Operator address.</param>
        /// <param name="count">Signups without an alert of their own.</param>
        /// <param name="sinceUtc">Start of the period, UTC.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the provider accepted the message.</returns>
        Task<bool> SendSignupSummaryAsync(string to, int count, DateTime sinceUtc, CancellationToken token = default);

        /// <summary>
        /// Send an operator the daily digest.
        /// </summary>
        /// <param name="to">Operator address.</param>
        /// <param name="digest">Digest.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the provider accepted the message.</returns>
        Task<bool> SendSignupDigestAsync(string to, SignupDigest digest, CancellationToken token = default);
    }
}
