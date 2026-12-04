namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Security notice: a new machine was connected. Template key machine_enrolled.
    /// </summary>
    public sealed class MachineEnrolledEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Recipient first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Machine name.
        /// </summary>
        public string MachineName { get; set; } = String.Empty;

        /// <summary>
        /// Host name.
        /// </summary>
        public string Hostname { get; set; } = String.Empty;

        /// <summary>
        /// Operating system.
        /// </summary>
        public string Os { get; set; } = String.Empty;

        /// <summary>
        /// IP address of the enrollment.
        /// </summary>
        public string SourceIp { get; set; } = String.Empty;

        /// <summary>
        /// When the machine was connected, UTC.
        /// </summary>
        public DateTime EnrolledUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Link to review and revoke the machine.
        /// </summary>
        public string ReviewLink { get; set; } = String.Empty;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "machine_enrolled"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument("machineName", MachineName);
            d.Blocks.Add(new EmailParagraphBlock(Greeting(FirstName)));
            d.Blocks.Add(new EmailParagraphBlock(Text("machine_enrolled.intro")));
            d.Blocks.Add(new EmailFieldsBlock(new List<EmailField>
            {
                new EmailField(Text("machine_enrolled.field_machine"), MachineName),
                new EmailField(Text("machine_enrolled.field_host"), Hostname),
                new EmailField(Text("machine_enrolled.field_system"), Os),
                new EmailField(Text("machine_enrolled.field_ip"), SourceIp),
                new EmailField(Text("machine_enrolled.field_when"), UtcStamp(EnrolledUtc))
            }));
            d.Blocks.Add(new EmailCalloutBlock(Text("machine_enrolled.warning"), EmailCalloutToneEnum.Warning));
            d.Blocks.Add(Button("machine_enrolled.button", ReviewLink));
            return d;
        }

        #endregion
    }
}
