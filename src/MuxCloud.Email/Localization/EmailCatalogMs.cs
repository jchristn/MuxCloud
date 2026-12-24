namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Malay email strings.
    /// </summary>
    internal static class EmailCatalogMs
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "Hai {firstName}," },
            { "common.greeting_anonymous", "Hai," },
            { "layout.button_fallback", "Jika butang tidak berfungsi, salin pautan ini ke dalam pelayar anda:" },
            { "layout.questions", "Ada soalan?" },
            { "layout.privacy", "Dasar privasi" },
            { "layout.terms", "Terma perkhidmatan" },
            { "layout.preferences", "Keutamaan e-mel" },
            { "verify_email.subject", "Sahkan e-mel anda untuk Mux Cloud" },
            { "verify_email.preheader", "Satu klik sahaja, kemudian mesin anda boleh dicapai dengan log masuk." },
            { "verify_email.heading", "Sahkan alamat e-mel anda" },
            { "verify_email.intro", "Terima kasih kerana mendaftar untuk Mux Cloud. Sahkan alamat ini dan anda boleh menyambungkan mesin anda serta menggunakan mux dari pelayar atau telefon anda." },
            { "verify_email.button", "Sahkan e-mel" },
            { "verify_email.expiry", "Pautan ini hanya boleh digunakan sekali. Akaun yang tidak disahkan dalam masa {minutes} minit selepas mendaftar akan dipadamkan. Jika anda tidak mencipta akaun, abaikan e-mel ini." },
            { "welcome.subject", "Selamat datang ke Mux Cloud" },
            { "welcome.preheader", "Sambungkan mesin dan teruskan perbualan anda di mana-mana sahaja." },
            { "welcome.heading", "Anda sudah sedia" },
            { "welcome.intro", "E-mel anda telah disahkan. Untuk mencapai mesin dari mana-mana sahaja, log masuk ke Mux Cloud daripada mux pada mesin tersebut:" },
            { "welcome.step_terminal", "Terminal: jalankan {command}" },
            { "welcome.step_desktop", "Aplikasi desktop atau VS Code: buka Mux Cloud dan log masuk" },
            { "welcome.step_dashboard", "Papan pemuka tempatan: Tetapan, kemudian Mux Cloud" },
            { "welcome.outro", "Sebaik sahaja ia menunjukkan “Connected”, buka Mux Cloud dan pilih mesin tersebut. Anda mendapat perbualannya sama seperti anda sedang duduk di hadapan mesin itu." },
            { "welcome.button", "Buka Mux Cloud" },
            { "password_reset.subject", "Tetapkan semula kata laluan Mux Cloud anda" },
            { "password_reset.preheader", "Pilih kata laluan baharu. Pautan ini tamat tempoh dalam satu jam." },
            { "password_reset.heading", "Tetapkan semula kata laluan anda" },
            { "password_reset.intro", "Seseorang telah meminta untuk menetapkan semula kata laluan bagi akaun Mux Cloud ini. Jika itu anda, pilih kata laluan baharu di bawah." },
            { "password_reset.button", "Pilih kata laluan baharu" },
            { "password_reset.notice", "Pautan ini hanya boleh digunakan sekali dan tamat tempoh dalam 1 jam. Menetapkan semula akan melog keluar anda di semua tempat. Jika anda tidak memintanya, abaikan e-mel ini dan kata laluan anda kekal sama." },
            { "password_changed.subject", "Kata laluan Mux Cloud anda telah ditukar" },
            { "password_changed.preheader", "Jika ini bukan anda, hubungi kami dengan segera." },
            { "password_changed.heading", "Kata laluan anda telah ditukar" },
            { "password_changed.body", "Kata laluan bagi akaun Mux Cloud anda telah ditukar pada {when}. Sesi lain telah dilog keluar." },
            { "password_changed.warning", "Jika anda tidak membuat perubahan ini, tetapkan semula kata laluan anda sekarang dan e-mel {supportAddress}. Sesiapa yang mempunyai kata laluan anda boleh mengendalikan mesin anda yang disambungkan." },
            { "machine_enrolled.subject", "Mesin baharu disambungkan ke Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "Sebuah mesin baru sahaja disambungkan ke akaun anda." },
            { "machine_enrolled.heading", "Mesin baharu telah disambungkan" },
            { "machine_enrolled.intro", "Sebuah mesin telah disambungkan ke akaun Mux Cloud anda. Sesiapa yang log masuk ke akaun anda kini boleh menggunakan mux padanya, termasuk meluluskan alat." },
            { "machine_enrolled.field_machine", "Mesin" },
            { "machine_enrolled.field_host", "Hos" },
            { "machine_enrolled.field_system", "Sistem" },
            { "machine_enrolled.field_ip", "Dari IP" },
            { "machine_enrolled.field_when", "Masa" },
            { "machine_enrolled.warning", "Bukan anda? Batalkan mesin itu dan tukar kata laluan anda sekarang." },
            { "machine_enrolled.button", "Semak mesin" },
            { "machine_revoked.subject", "Mesin dialih keluar daripada Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "Ia tidak boleh bersambung lagi sehingga ia log masuk semula." },
            { "machine_revoked.heading", "Sebuah mesin telah dibatalkan" },
            { "machine_revoked.body", "{machineName} telah dibatalkan dan diputuskan sambungan daripada akaun Mux Cloud anda. Untuk menggunakannya dari jauh semula, log masuk ke Mux Cloud daripada mux pada mesin tersebut." },
            { "tenant_invitation.subject", "{invitedBy} menjemput anda ke {tenantName} di Mux Cloud" },
            { "tenant_invitation.preheader", "Sertai sebagai {role}." },
            { "tenant_invitation.heading", "Anda dijemput ke {tenantName}" },
            { "tenant_invitation.body", "{invitedBy} menjemput anda untuk menyertai {tenantName} di Mux Cloud sebagai {role}. Log masuk atau cipta akaun dengan alamat e-mel ini, kemudian terima jemputan tersebut." },
            { "tenant_invitation.button", "Semak jemputan" },
            { "tenant_invitation.expiry", "Jemputan ini tamat tempoh dalam {days} hari. Jika anda tidak menjangkakannya, anda boleh mengabaikan e-mel ini." },
            { "account_deleted.subject", "Akaun Mux Cloud anda telah dipadam" },
            { "account_deleted.preheader", "Mesin anda telah diputuskan sambungan dan data akaun anda telah dialih keluar." },
            { "account_deleted.heading", "Akaun anda telah dipadam" },
            { "account_deleted.body", "Akaun Mux Cloud anda dan senarai mesinnya telah dipadam, dan setiap mesin telah diputuskan sambungan. Perbualan tidak pernah disimpan oleh Mux Cloud; ia kekal pada mesin anda." },
            { "account_deleted.support", "Jika anda tidak memintanya, e-mel {supportAddress}." },
            { "admin_test.subject", "E-mel ujian Mux Cloud" },
            { "admin_test.preheader", "Penghantaran e-mel berfungsi." },
            { "admin_test.heading", "Penghantaran e-mel berfungsi" },
            { "admin_test.body", "Ini ialah mesej ujian daripada Mux Cloud. Jika anda dapat membacanya, e-mel keluar telah dikonfigurasikan dengan betul." },
            { "admin_test.field_node", "Nod" },
            { "admin_test.field_provider", "Penyedia" },
            { "admin_test.field_sent", "Dihantar" }
        };
    }
}
