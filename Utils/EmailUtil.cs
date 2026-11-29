using MimeKit;
using System;
using System.Xml.Linq;

namespace HardMail
{
    internal class EmailUtil
    {
        internal static string Raw(string from)
        {
            return Strip(from);
        }

        // this does not handle multiple emails
        internal static string Strip(string addressy)
        {
            if (addressy == null || addressy.IndexOf("<") < 0)
                return addressy;
            var s = addressy.IndexOf('<');
            var e = addressy.IndexOf('>');
            if (e > s)
                return addressy.Substring(s + 1, e - s - 1);
            return addressy;
        }

        internal static string ParseOut(string str, string sep)
        {
            int i = str.IndexOf(sep);
            if (i < 0)
                return str;
            if (sep == "<")
                sep = ">";
            int j = str.IndexOf(sep, i + 1);
            if (j < 0)
                return str;
            return str.Substring(i + 1, j - i - 1);
        }

        internal static object FixEmail(string text)
        {
            string name = ParseOut(text, "\"");
            string email = ParseOut(text, "<");
            if (email.LastIndexOf('.') > email.IndexOf('@'))
                return email;
            if (email.IndexOf('@') > 0)
                if (!(email.LastIndexOf('.') > email.IndexOf('@')))
                    return null;
            return new AddressBookTable().GetEmail(name);
        }

        internal static bool ValidTo(PkeeMail pkee)
        {
            if (!string.IsNullOrEmpty(pkee.to))
                return true;
            if (!string.IsNullOrEmpty(pkee.cc))
                return true;
            if (!string.IsNullOrEmpty(pkee.bcc))
                return true;
            return false;
        }
    }
}