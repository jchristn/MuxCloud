namespace MuxCloud.Email.Localization
{
    using System.Collections.Generic;

    /// <summary>
    /// Arabic email strings.
    /// </summary>
    internal static class EmailCatalogAr
    {
        /// <summary>
        /// Strings by key.
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string> Strings = new Dictionary<string, string>
        {
            { "common.greeting", "مرحبًا {firstName}،" },
            { "common.greeting_anonymous", "مرحبًا،" },
            { "layout.button_fallback", "إذا لم يعمل الزر، فانسخ هذا الرابط والصقه في متصفحك:" },
            { "layout.questions", "هل لديك أسئلة؟" },
            { "layout.privacy", "سياسة الخصوصية" },
            { "layout.terms", "شروط الخدمة" },
            { "layout.preferences", "تفضيلات البريد الإلكتروني" },
            { "verify_email.subject", "أكّد بريدك الإلكتروني لـ Mux Cloud" },
            { "verify_email.preheader", "نقرة واحدة، وتصبح أجهزتك على بُعد تسجيل دخول فقط." },
            { "verify_email.heading", "أكّد عنوان بريدك الإلكتروني" },
            { "verify_email.intro", "شكرًا لتسجيلك في Mux Cloud. أكّد هذا العنوان لتتمكن من ربط أجهزتك واستخدام mux من متصفحك أو هاتفك." },
            { "verify_email.button", "تأكيد البريد الإلكتروني" },
            { "verify_email.expiry", "يعمل الرابط مرة واحدة فقط. تُحذف الحسابات التي لا يتم تأكيدها خلال {minutes} دقيقة من التسجيل. إذا لم تُنشئ حسابًا، فتجاهل هذه الرسالة." },
            { "welcome.subject", "مرحبًا بك في Mux Cloud" },
            { "welcome.preheader", "اربط جهازًا وتابع محادثاتك من أي مكان." },
            { "welcome.heading", "كل شيء جاهز" },
            { "welcome.intro", "تم تأكيد بريدك الإلكتروني. للوصول إلى جهاز من أي مكان، سجّل الدخول إلى Mux Cloud من mux على ذلك الجهاز:" },
            { "welcome.step_terminal", "الطرفية: شغّل {command}" },
            { "welcome.step_desktop", "تطبيق سطح المكتب أو VS Code: افتح Mux Cloud وسجّل الدخول" },
            { "welcome.step_dashboard", "لوحة التحكم المحلية: الإعدادات، ثم Mux Cloud" },
            { "welcome.outro", "عندما تظهر الحالة «Connected»، افتح Mux Cloud واختر الجهاز. ستحصل على محادثاته تمامًا كما لو كنت جالسًا أمامه." },
            { "welcome.button", "افتح Mux Cloud" },
            { "password_reset.subject", "إعادة تعيين كلمة مرور Mux Cloud" },
            { "password_reset.preheader", "اختر كلمة مرور جديدة. تنتهي صلاحية الرابط خلال ساعة." },
            { "password_reset.heading", "إعادة تعيين كلمة المرور" },
            { "password_reset.intro", "طلب أحدهم إعادة تعيين كلمة المرور لحساب Mux Cloud هذا. إذا كنت أنت، فاختر كلمة مرور جديدة أدناه." },
            { "password_reset.button", "اختر كلمة مرور جديدة" },
            { "password_reset.notice", "يعمل الرابط مرة واحدة فقط وتنتهي صلاحيته خلال ساعة واحدة. تؤدي إعادة التعيين إلى تسجيل خروجك من كل مكان. إذا لم تطلب ذلك، فتجاهل هذه الرسالة وستبقى كلمة مرورك كما هي." },
            { "password_changed.subject", "تم تغيير كلمة مرور Mux Cloud الخاصة بك" },
            { "password_changed.preheader", "إذا لم تكن أنت، فتواصل معنا فورًا." },
            { "password_changed.heading", "تم تغيير كلمة المرور" },
            { "password_changed.body", "تم تغيير كلمة مرور حسابك في Mux Cloud في {when}. وتم تسجيل الخروج من الجلسات الأخرى." },
            { "password_changed.warning", "إذا لم تُجرِ هذا التغيير، فأعد تعيين كلمة مرورك الآن وراسلنا على {supportAddress}. يمكن لأي شخص يعرف كلمة مرورك تشغيل أجهزتك المتصلة." },
            { "machine_enrolled.subject", "تم ربط جهاز جديد بـ Mux Cloud: {machineName}" },
            { "machine_enrolled.preheader", "تم ربط جهاز بحسابك للتو." },
            { "machine_enrolled.heading", "تم ربط جهاز جديد" },
            { "machine_enrolled.intro", "تم ربط جهاز بحسابك في Mux Cloud. يمكن الآن لأي شخص مسجّل الدخول إلى حسابك استخدام mux عليه، بما في ذلك الموافقة على الأدوات." },
            { "machine_enrolled.field_machine", "الجهاز" },
            { "machine_enrolled.field_host", "المضيف" },
            { "machine_enrolled.field_system", "النظام" },
            { "machine_enrolled.field_ip", "من عنوان IP" },
            { "machine_enrolled.field_when", "الوقت" },
            { "machine_enrolled.warning", "لست أنت؟ ألغِ الجهاز وغيّر كلمة مرورك الآن." },
            { "machine_enrolled.button", "مراجعة الجهاز" },
            { "machine_revoked.subject", "تمت إزالة جهاز من Mux Cloud: {machineName}" },
            { "machine_revoked.preheader", "لم يعد بإمكانه الاتصال حتى يسجّل الدخول مجددًا." },
            { "machine_revoked.heading", "تم إلغاء جهاز" },
            { "machine_revoked.body", "تم إلغاء {machineName} وقطع اتصاله بحسابك في Mux Cloud. لاستخدامه عن بُعد مجددًا، سجّل الدخول إلى Mux Cloud من mux على ذلك الجهاز." },
            { "tenant_invitation.subject", "دعاك {invitedBy} للانضمام إلى {tenantName} على Mux Cloud" },
            { "tenant_invitation.preheader", "انضم بدور {role}." },
            { "tenant_invitation.heading", "أنت مدعو إلى {tenantName}" },
            { "tenant_invitation.body", "دعاك {invitedBy} للانضمام إلى {tenantName} على Mux Cloud بدور {role}. سجّل الدخول أو أنشئ حسابًا باستخدام عنوان البريد الإلكتروني هذا، ثم اقبل الدعوة." },
            { "tenant_invitation.button", "مراجعة الدعوة" },
            { "tenant_invitation.expiry", "تنتهي صلاحية الدعوة خلال {days} يوم. إذا لم تكن تتوقعها، يمكنك تجاهل هذه الرسالة." },
            { "account_deleted.subject", "تم حذف حسابك في Mux Cloud" },
            { "account_deleted.preheader", "تم قطع اتصال أجهزتك وإزالة بيانات حسابك." },
            { "account_deleted.heading", "تم حذف حسابك" },
            { "account_deleted.body", "تم حذف حسابك في Mux Cloud وقائمة أجهزته، وقُطع اتصال كل الأجهزة. لم يخزّن Mux Cloud المحادثات مطلقًا؛ فهي باقية على أجهزتك." },
            { "account_deleted.support", "إذا لم تطلب ذلك، فراسلنا على {supportAddress}." },
            { "admin_test.subject", "رسالة اختبار من Mux Cloud" },
            { "admin_test.preheader", "إرسال البريد الإلكتروني يعمل." },
            { "admin_test.heading", "إرسال البريد الإلكتروني يعمل" },
            { "admin_test.body", "هذه رسالة اختبار من Mux Cloud. إذا كنت تستطيع قراءتها، فإن البريد الصادر مُعدّ بشكل صحيح." },
            { "admin_test.field_node", "العقدة" },
            { "admin_test.field_provider", "المزوّد" },
            { "admin_test.field_sent", "وقت الإرسال" }
        };
    }
}
