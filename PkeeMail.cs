using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows;
// using Google.Apis.Gmail.v1.Data;
using MimeKit.Utils;

// do NOT include these, conflict with Google
//using MailKit;
//using MimeKit;

namespace HardMail
{
    public class PkeeMail
    {
        public static string _copyright = "Copyright (c) 2023 - 2025 GerrysApps.com All rights reserved";

        // normal email stuff
        internal string to { get; set; } = string.Empty;
        internal string received_by { get; set; } = string.Empty;
        internal string from { get; set; } = string.Empty;
        internal string cc { get; set; } = string.Empty;
        internal string bcc { get; set; } = string.Empty;
        internal string subject { get; set; } = string.Empty;
        internal string html { get; set; } = string.Empty; // the origional html TODO add the ability to switch between origional and edited
        internal string text { get; set; } = string.Empty; // TODO get rid off? if there is no html put the text into the html field? or have a way to switch back and forth?
        internal string folder { get; set; } = string.Empty;
        internal DateTime date { get; set; } = DateTime.Now;

        internal List<string> attachments = new List<string>();

        internal int rowid = -1;
        internal bool highlight;

        internal string uid { get; set; } = string.Empty;
        internal bool read { get; set; } = false;
        internal bool ai { get; set; } = false;

        internal bool sent { get; set; } = false;

        internal static PkeeMail Translate(string address, MimeKit.MimeMessage message, List<string> attaches, bool spam = false)
        {
            var pk = new PkeeMail();
            pk.uid = message.MessageId;
            pk.received_by = address;
            pk.attachments = attaches;
            pk.subject = message.Subject;

            if (pk.subject != null)
                pk.subject += "  "; // makes it easier to click at the end for edit 

            foreach (var sender in message.From)
            {
                if (sender is MimeKit.MailboxAddress mailbox)
                {
                    string email = mailbox.Address;
                    string name = mailbox.Name; // The sender's name (if available)
                    if (name != null && name.Length > 0)
                        pk.from = $"{name}<{email}>";
                    else
                        pk.from = email;
                }
            }

            foreach (var fromer in message.To)
            {
                if (fromer is MimeKit.MailboxAddress mailbox)
                {
                    string email = mailbox.Address;
                    string name = mailbox.Name;
                    if (pk.to.Length > 0)
                        pk.to += ",";
                    if (name != null && name.Length > 0)
                        pk.to += $"{name}<{email}>";
                    else
                        pk.to += $"{email}";
                }
            }

            pk.date = message.Date.LocalDateTime; // !
            if (!string.IsNullOrEmpty(message.TextBody))
                pk.text = HATHelper.CleanText(message.TextBody);

            if (spam)
            {
                pk.text = HATHelper.Html2Text(message.HtmlBody);
                pk.html = Util.Text2Html(pk.text);
            }
            else
                pk.html = message.HtmlBody;

            // TODO I think I need a minimal clean or something....

            return pk;
        }

        static private string CleanGmail(string data)
        {
            if (data == null || data.Length < 1)
                return string.Empty;

            try
            {
                string base64Data = data.Replace('-', '+').Replace('_', '/');
                byte[] bytes = Convert.FromBase64String(base64Data);
                char[] chars = Encoding.ASCII.GetChars(bytes);
                return new string(chars);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Failed to clean data " + ex.Message);
                Debug.WriteLine(data);
            }
            return data;
        }

        static protected string CleanText(string data)
        {
            if (data == null || data.Length < 1)
                return string.Empty;

            try
            {
                string base64Data = data.Replace('-', '+').Replace('_', '/');
                byte[] bytes = Convert.FromBase64String(base64Data);
                char[] chars = Encoding.ASCII.GetChars(bytes);
                data = new string(chars);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Failed to clean data " + ex.Message);
                Debug.WriteLine(data);
            }

            return data
                // .Replace($"'", "`")  don't need
                .Replace($"“", $"`")
                .Replace($"”", $"`")
                ;
        }
    }
}
