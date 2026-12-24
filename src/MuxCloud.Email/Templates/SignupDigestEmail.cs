namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using MuxCloud.Core.Models;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Daily digest for operators: who signed up, who verified, who did not verify in time, and what email was sent. Template
    /// key signup_digest. English only, like <see cref="SignupAlertEmail"/>.
    /// </summary>
    public sealed class SignupDigestEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Digest to write.
        /// </summary>
        public SignupDigest Digest { get; set; } = new SignupDigest();

        #endregion

        #region Private-Members

        private const int _MaxRows = 200;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "signup_digest"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            int accepted = Digest.Emails.Count(e => e.Result == "success");
            EmailDocument d = new EmailDocument
            {
                Locale = Locale,
                Subject = "Mux Cloud daily digest: " + Number(Digest.SignedUp.Count) + " signed up, " + Number(Digest.Verified.Count) + " verified",
                Preheader = "Signups and email for the last 24 hours.",
                Heading = "Daily digest"
            };
            d.Blocks.Add(new EmailParagraphBlock(UtcStamp(Digest.FromUtc) + " to " + UtcStamp(Digest.ToUtc)));
            d.Blocks.Add(new EmailFieldsBlock(new List<EmailField>
            {
                new EmailField("Signed up", Number(Digest.SignedUp.Count)),
                new EmailField("Verified", Number(Digest.Verified.Count)),
                new EmailField("Not verified in time, deleted", Number(Digest.Expired.Count)),
                new EmailField("Refused for their email domain", Number(Digest.Refused)),
                new EmailField("Emails accepted by the provider", Number(accepted)),
                new EmailField("Emails not sent", Number(Digest.Emails.Count - accepted))
            }));
            AddList(d, "Signed up", Digest.SignedUp, r => Row(r) + (String.IsNullOrEmpty(r.SourceIp) ? String.Empty : " from " + r.SourceIp));
            AddList(d, "Verified", Digest.Verified, Row);
            AddList(d, "Not verified in time, deleted", Digest.Expired, Row);
            d.Blocks.Add(new EmailSubheadingBlock("Emails by type"));
            d.Blocks.Add(new EmailListBlock(ByType()));
            AddList(d, "Emails sent", Digest.Emails, r => Row(r) + ": " + SingleLine(r.ResourceId) + (r.Result == "success" ? String.Empty : " (" + SingleLine(r.Result) + ")"));
            return d;
        }

        #endregion

        #region Private-Methods

        private List<string> ByType()
        {
            List<string> rows = Digest.Emails.GroupBy(e => e.ResourceId, StringComparer.Ordinal).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => SingleLine(g.Key) + ": " + Number(g.Count())).ToList();
            return rows.Count > 0 ? rows : new List<string> { "None" };
        }

        private static void AddList(EmailDocument d, string title, List<AuditRecord> records, Func<AuditRecord, string> row)
        {
            d.Blocks.Add(new EmailSubheadingBlock(title));
            List<string> rows = records.Take(_MaxRows).Select(row).ToList();
            if (rows.Count == 0) rows.Add("None");
            if (records.Count > _MaxRows) rows.Add("and " + Number(records.Count - _MaxRows) + " more");
            d.Blocks.Add(new EmailListBlock(rows));
        }

        private static string Row(AuditRecord record)
        {
            return record.CreatedUtc.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) + " " + SingleLine(record.Message);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
