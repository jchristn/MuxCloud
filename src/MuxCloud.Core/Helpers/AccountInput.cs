namespace MuxCloud.Core.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Net.Mail;
    using MuxCloud.Core.Exceptions;

    /// <summary>
    /// Normalization and validation of account input: email addresses, names, and recorded client strings.
    /// Thread safety: stateless; safe to call concurrently.
    /// </summary>
    public static class AccountInput
    {
        #region Public-Methods

        /// <summary>
        /// Normalize an email for lookup: trimmed and lower case.
        /// </summary>
        /// <param name="email">Email, or null (treated as empty).</param>
        /// <returns>Normalized email, never null.</returns>
        public static string NormalizeEmail(string? email)
        {
            return (email ?? String.Empty).Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Validate an email address: 1 to 254 characters, parseable, and exactly the address with no display name.
        /// </summary>
        /// <param name="email">Trimmed email.</param>
        /// <exception cref="ArgumentNullException">email is null.</exception>
        /// <exception cref="MuxCloudException">400 when the address is empty, too long, or invalid.</exception>
        public static void ValidateEmail(string email)
        {
            ArgumentNullException.ThrowIfNull(email);
            if (email.Length == 0 || email.Length > 254) throw InvalidInputException.ForField("email", "InvalidEmail", "email must be a valid address of at most 254 characters.", new Dictionary<string, string> { { "max", "254" } });
            try
            {
                MailAddress parsed = new MailAddress(email);
                if (!String.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase) || !email.Contains('@', StringComparison.Ordinal)) throw InvalidInputException.ForField("email", "InvalidEmail", "email must be a valid address.");
            }
            catch (FormatException)
            {
                throw InvalidInputException.ForField("email", "InvalidEmail", "email must be a valid address.");
            }
        }

        /// <summary>
        /// Trim a user-supplied value and reject it when it is longer than allowed.
        /// </summary>
        /// <param name="value">Value, or null (treated as empty).</param>
        /// <param name="max">Maximum length after trimming.</param>
        /// <param name="field">Field name for the error message.</param>
        /// <returns>Trimmed value, never null.</returns>
        /// <exception cref="MuxCloudException">400 when the trimmed value is longer than <paramref name="max"/>.</exception>
        public static string Limit(string? value, int max, string field)
        {
            string trimmed = (value ?? String.Empty).Trim();
            if (trimmed.Length > max) throw InvalidInputException.ForField(field, "TooLong", field + " must be at most " + max + " characters.", new Dictionary<string, string> { { "max", max.ToString(System.Globalization.CultureInfo.InvariantCulture) } });
            return trimmed;
        }

        /// <summary>
        /// Cut a recorded value (such as a user agent) to a maximum length.
        /// </summary>
        /// <param name="value">Value, or null (treated as empty).</param>
        /// <param name="max">Maximum length.</param>
        /// <returns>The value, shortened to at most <paramref name="max"/> characters, never null.</returns>
        public static string Truncate(string? value, int max)
        {
            if (String.IsNullOrEmpty(value)) return String.Empty;
            return value.Length <= max ? value : value.Substring(0, max);
        }

        #endregion
    }
}
