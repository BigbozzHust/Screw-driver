using ScrewBll;

namespace ScrewGuard
{
    /// <summary>UI strings. Follows the program language: 0 = Chinese, otherwise English.</summary>
    internal static class T
    {
        private static bool Cn
        {
            get
            {
                try { return GlobalData.IniStatusData.SystemData.Language == 0; }
                catch { return false; }
            }
        }

        internal static string S(string en, string cn) { return Cn ? cn : en; }

        public static string PromptTitle { get { return S("Parameter password", "参数密码"); } }
        public static string PromptText { get { return S("Enter the parameter password to continue:", "请输入参数密码以继续："); } }
        public static string Ok { get { return S("OK", "确定"); } }
        public static string Cancel { get { return S("Cancel", "取消"); } }
        public static string Wrong { get { return S("Wrong password.", "密码错误。"); } }
        public static string Locked(int s) { return S("Too many wrong attempts. Try again in " + s + " s.", "密码错误次数过多，请 " + s + " 秒后再试。"); }
        public static string NotSet
        {
            get
            {
                return S("Parameter password has not been set.\nAsk Admin/Developer to set it in Develop > Parameter password.",
                         "尚未设置参数密码。\n请管理员/开发者在 开发 > 参数密码 中设置。");
            }
        }

        public static string ChangeButton { get { return S("Parameter password...", "参数密码..."); } }
        public static string ChangeTitle { get { return S("Change parameter password", "修改参数密码"); } }
        public static string OldPwd { get { return S("Old password", "旧密码"); } }
        public static string NewPwd { get { return S("New password", "新密码"); } }
        public static string Confirm { get { return S("Confirm new password", "确认新密码"); } }
        public static string Hold { get { return S("Hold 3 s to Save", "按住 3 秒保存"); } }
        public static string Holding { get { return S("Keep holding...", "继续按住..."); } }
        public static string NoOldYet { get { return S("(not set yet)", "（尚未设置）"); } }
        public static string TooShort { get { return S("New password must have at least 4 characters.", "新密码至少 4 个字符。"); } }
        public static string Mismatch { get { return S("New password and confirmation do not match.", "两次输入的新密码不一致。"); } }
        public static string Saved { get { return S("Parameter password saved.", "参数密码已保存。"); } }
        public static string SaveFail { get { return S("Could not save password: ", "保存密码失败："); } }
        public static string Info { get { return S("Information", "提示"); } }
    }
}
