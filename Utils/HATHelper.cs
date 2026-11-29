using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using Windows.Data.Html;
using HtmlAgilityPack;
using System.Text.RegularExpressions;
using System.Threading;

// using Windows.Data.Html; // HtmlUtilities.ConvertToText(html); keep this

// http://www.html-tidy.org/          C library to clean html... 2 years old
// https://www.teosoft.it/TidyHtml5Managed/
// https://www.teosoft.it/TidyHtml5Managed/

namespace HardMail
{
    // HTML and Text Helper
    internal class HATHelper
    {
        internal static string Prepare4BrowserNavigate(PkeeMail pkee)
        {
            string filepath = CreateFilepath(pkee.uid, "html");

            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(pkee.html);

            // TODO really? I do this all the time? wtf???? isn't it already clean?
            Clean(doc);

            doc.Save(filepath);
            return filepath;
        }

        // content can be html or text
        internal static string CreateHtmlDocument(string uuid, string content, bool text = false)
        {
            if (content == null || content.Length == 0)
                return string.Empty;

            //            string filename = Path.C ombine(Path.Ge tTempPath(), $"HardMail.WebView2.{_pkee.uid}.{suffix}");
            string suffix = text ? "txt" : "html";
            string filename = CreateFilepath(uuid, suffix);

            HtmlDocument doc = new HtmlDocument(); // this maybe cleans it up but what if it fails? isn't the HTML already cleaned up anyway?
            doc.LoadHtml(content);
            doc.Save(filename);
            return filename;
        }

        internal static void Clean(HtmlDocument doc)
        {
            foreach (HtmlNode scriptNode in doc.DocumentNode.Descendants("script").ToList())
                scriptNode.Remove();
            foreach (HtmlNode styleNode in doc.DocumentNode.Descendants("style").ToList()) // leave styles???
                styleNode.Remove();
            foreach (HtmlNode commentNode in doc.DocumentNode.DescendantsAndSelf().Where(n => n.NodeType == HtmlNodeType.Comment).ToList())
                commentNode.Remove();
        }

        internal static string CleanHtml(string html)
        {
            html = Util.RemoveSomeContent(html, "<head", "</head>");
            html = Util.RemoveSomeContent(html, "<script", "</script>");
            html = Util.RemoveSomeContent(html, "<style", "</style>");
            return html;
        }

        // the html is from quill or tinymce and should be cleaned up
        internal static string Html2Text(string html)
        {
            string plaintext = HtmlUtilities.ConvertToText(html);

            // TODO or use
            // HtmlDocument doc = new HtmlDocument();
            // doc.LoadHtml(html);
            // HtmlCleaner.Clean(doc); // but how to get the text?

            return CleanText(plaintext);
        }

        // this is important, maybe?
        internal static string CleanText(string text)
        {
            text = text.Replace("\\n", "\n");
            text = text.Replace("\\t", "\t");
            text = text.Replace("'", "`");
            text = Regex.Replace(text, "\x00", "");
            text = Util.CleanText(text);
            text = Util.ReduceBlankLines(text);
            return text;
        }

        internal static string buildTooltip(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            var tip = CleanText(text); // later not needed?
            if (string.IsNullOrEmpty(tip))
                return null;
            if (tip.Length != text.Length)
                Debug.WriteLine("why wasn't this already clean???");
            tip = tip.Substring(0, Math.Min(768, tip.Length - 1));
            tip = Util.FormatParagraph(tip, 150);
            tip = Util.CleanExcessiveNewLines(tip);
            return tip;
        }

        internal static void CleanUpAtLaunch()
        {
            new Thread(ThreadProc).Start();
        }

        private static void ThreadProc()
        {
            string path = string.Empty;
            try
            {
                path = Util.BrowserFilesFolder();
                DirectoryInfo directoryInfo = new DirectoryInfo(path);

                foreach (FileInfo file in directoryInfo.GetFiles())
                    file.Delete();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Failed to clean " + path + " " + ex.Message);
            }
        }

        private static string CreateFilepath(string uid, string suffix)
        {
            uid = uid.Replace("/", "-").Replace("\\", "-");
            return Path.Combine(Util.BrowserFilesFolder(), $"{uid}.{suffix}"); // TODO uid includes server - does it need to?
        }

        private static string WriteBrowserFile(string uid, string html, string suffix)
        {
            // string tempfile = Path.Combine(Util.BrowserFilesFolder(), $"{uid}.{suffix}"); // TODO uid includes server - does it need to?
            string tempfile = CreateFilepath(uid, suffix);
            File.WriteAllText(tempfile, html);
            return tempfile;
        }
    }
}

/*
keep this, interesting way to clean a document
            string filepath = WriteBrowserFile(_pkee.uid, _pkee.html, "html");

            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(_pkee.html);

            foreach (HtmlNode scriptNode in doc.DocumentNode.Descendants("script").ToList())
                scriptNode.Remove();
            foreach (HtmlNode styleNode in doc.DocumentNode.Descendants("style").ToList()) // leave styles???
                styleNode.Remove();
            foreach (HtmlNode commentNode in doc.DocumentNode.DescendantsAndSelf().Where(n => n.NodeType == HtmlNodeType.Comment).ToList())
                commentNode.Remove();
            doc.Save(filepath);
*/
