namespace MuxCloud.Core.Security
{
    using System;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// RFC 6238 time-based one-time passwords: HMAC-SHA1, 30-second steps, 6 digits, and Base32 secrets (RFC 4648, no
    /// padding), the parameters every authenticator app supports.
    /// Thread safety: stateless.
    /// </summary>
    public static class Totp
    {
        #region Public-Members

        /// <summary>
        /// Seconds per time step.
        /// </summary>
        public const int StepSeconds = 30;

        /// <summary>
        /// Digits per code.
        /// </summary>
        public const int Digits = 6;

        /// <summary>
        /// Steps accepted either side of the current one, for clock drift.
        /// </summary>
        public const int Window = 1;

        #endregion

        #region Private-Members

        private const string _Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        #endregion

        #region Public-Methods

        /// <summary>
        /// A new random 160-bit secret, Base32 encoded.
        /// </summary>
        /// <returns>Secret.</returns>
        public static string NewSecret()
        {
            return Base32Encode(RandomNumberGenerator.GetBytes(20));
        }

        /// <summary>
        /// The time step containing a moment.
        /// </summary>
        /// <param name="utc">Moment.</param>
        /// <returns>Step number.</returns>
        public static long StepAt(DateTime utc)
        {
            return new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds() / StepSeconds;
        }

        /// <summary>
        /// The code for a secret and step.
        /// </summary>
        /// <param name="secret">Base32 secret.</param>
        /// <param name="step">Time step.</param>
        /// <returns>Six-digit code.</returns>
        /// <exception cref="FormatException">The secret is not Base32.</exception>
        public static string Compute(string secret, long step)
        {
            byte[] counter = BitConverter.GetBytes(step);
            if (BitConverter.IsLittleEndian) Array.Reverse(counter);
            byte[] hash = HMACSHA1.HashData(Base32Decode(secret), counter);
            int offset = hash[hash.Length - 1] & 0x0f;
            int binary = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
            return (binary % 1000000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Find the step a code matches, within the window around a moment.
        /// </summary>
        /// <param name="secret">Base32 secret.</param>
        /// <param name="code">Code as entered; spaces are ignored.</param>
        /// <param name="utc">Moment.</param>
        /// <returns>Matching step, or -1.</returns>
        public static long Match(string secret, string? code, DateTime utc)
        {
            string digits = (code ?? String.Empty).Replace(" ", String.Empty, StringComparison.Ordinal);
            if (digits.Length != Digits) return -1;
            long now = StepAt(utc);
            for (long step = now - Window; step <= now + Window; step++)
            {
                if (SecretHash.FixedTimeEquals(Compute(secret, step), digits)) return step;
            }

            return -1;
        }

        /// <summary>
        /// The otpauth URI an authenticator app reads from a QR code.
        /// </summary>
        /// <param name="issuer">Issuer, for example Mux Cloud.</param>
        /// <param name="account">Account label, usually the email.</param>
        /// <param name="secret">Base32 secret.</param>
        /// <returns>URI.</returns>
        public static string Uri(string issuer, string account, string secret)
        {
            string label = System.Uri.EscapeDataString(issuer) + ":" + System.Uri.EscapeDataString(account);
            return "otpauth://totp/" + label + "?secret=" + secret + "&issuer=" + System.Uri.EscapeDataString(issuer) + "&algorithm=SHA1&digits=6&period=30";
        }

        /// <summary>
        /// Base32 encode (RFC 4648, no padding).
        /// </summary>
        /// <param name="data">Bytes.</param>
        /// <returns>Text.</returns>
        public static string Base32Encode(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            StringBuilder sb = new StringBuilder();
            int buffer = 0;
            int bits = 0;
            foreach (byte b in data)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    sb.Append(_Alphabet[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
            }

            if (bits > 0) sb.Append(_Alphabet[(buffer << (5 - bits)) & 31]);
            return sb.ToString();
        }

        /// <summary>
        /// Base32 decode (RFC 4648; case, spaces, and padding ignored).
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Bytes.</returns>
        /// <exception cref="FormatException">A character is outside the alphabet.</exception>
        public static byte[] Base32Decode(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            string clean = text.Trim().TrimEnd('=').Replace(" ", String.Empty, StringComparison.Ordinal).ToUpperInvariant();
            byte[] output = new byte[clean.Length * 5 / 8];
            int buffer = 0;
            int bits = 0;
            int index = 0;
            foreach (char c in clean)
            {
                int value = _Alphabet.IndexOf(c, StringComparison.Ordinal);
                if (value < 0) throw new FormatException("The secret is not Base32.");
                buffer = (buffer << 5) | value;
                bits += 5;
                if (bits >= 8)
                {
                    output[index++] = (byte)((buffer >> (bits - 8)) & 0xff);
                    bits -= 8;
                }
            }

            return output;
        }

        #endregion
    }
}
