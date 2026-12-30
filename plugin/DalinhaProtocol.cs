using System;

namespace ValheimUI.Dalinha
{
    internal static class Protocol
    {
        public const string Idle = "idle", Preparing = "preparing",
            Travelling = "travelling", Ritual = "ritual", Returning = "returning",
            Aborted = "aborted", Completed = "completed", Failed = "failed", Recovery = "recovery";
        public static bool IsId(string value) =>
            Guid.TryParseExact(value, "N", out var id) && id != Guid.Empty && id.ToString("N") == value;

        public static bool Active(string phase) =>
            phase == Preparing || phase == Travelling || phase == Ritual || phase == Returning;

        public static string DisplayName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Viking";
            var s = new System.Text.StringBuilder();
            foreach (char ch in value.Trim())
                if (!char.IsControl(ch) && ch != '<' && ch != '>' && ch != '$') s.Append(ch);
            return s.Length == 0 ? "Viking" : s.ToString();
        }
    }
}
