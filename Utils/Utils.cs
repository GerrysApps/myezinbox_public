/*****************************************************************************
    Copyright © 2024 GerrysApps.com All rights reserved.
*****************************************************************************/

using Org.BouncyCastle.Utilities.Encoders;
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

namespace HardMail
{
    // this class is getting too big; migrate to separate util classes...?
    internal class Util // file name is utils...
    {
        static string HardMailProgramExe = Environment.ProcessPath!;

        // myezbox home folder, includes a slash at the end cause everybody needs one
        internal static string MyFolder()
        {
            // debug, stick to common app data

            // copy:
            // for debug, copy stuff to common app data // C:\\Gerry\\hardmail\\bin\\x64\\Debug\\net7.0-windows10.0.17763.0\\/OrangeSoftware.net/HardMail
            // for a release, need to copy stuff to deploy folder, where ever the that is: C:\Gerry\hardmail\bin\Release\net7.0-windows10.0.17763.0

            // string root = Path.GetDirectoryName(HardMailProgramExe)!;
            // string appDirectory = A ppContext.BaseDirectory; // this is probably the same as root, who the knows

            // Debug.WriteLine($"root {root}");
            // Debug.WriteLine($"app dir {appDirectory}");

            // TODO should include username
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            var hardmail = $"{programData}/HardMailAI/".Replace("\\", "/");
            var myezinbox = $"{programData}/myezinbox/".Replace("\\", "/");
            if (!Directory.Exists(hardmail))
            {
                if (!Directory.Exists(myezinbox))
                    Directory.CreateDirectory(myezinbox);
                return myezinbox;
            }
            else
                return hardmail; 

            //string wwwroot = WwwRoot();

            /*

            if (!Directory.Exists(tmp))
                Directory.CreateDirectory(tmp);

            return tmp;
            */

            if (InDebugMode())
            {
                // want to run like normal release
                //root = "C:/Program Files/HardMailAI";
            }

//            if (File.Exists($"{programData}/HardMailAI/EmailServices.json"))
 //               return $"{programData}/HardMailAI/".Replace("\\", "/");
//            return $"{root}/HardMailAI/".Replace("\\", "/");

            /*

            // TODO doesn't work for EmailServices.json for some reason, for release
            if (root.Contains("Debug") || root.Contains("Release"))
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                return $"{programData}/HardMailAI/".Replace("\\", "/");
                //return $"{programData}/OrangeSoftware.net/HardMailAI/".Replace("\\", "/");
            }
            else
            {
                if (root.EndsWith("/"))
                    return root;
                if (root.EndsWith("\\"))
                    return root.Replace("\\", "/");
                return root += "/";
            }
            */
        }

        internal static string WwwRoot()
        {
            string programRoot = Path.GetDirectoryName(HardMailProgramExe)!; // this is to work from the location of the exe, mostly for debug(?)

            string pathexe = $"{programRoot}/wwwroot".Replace("\\", "/");
            if (Directory.Exists(pathexe))
                return pathexe;

            string path = "";
            var user = Environment.UserName;
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            // okay
            path = $"{programData}/myezinbox/wwwroot".Replace("\\", "/"); // was HardMailAI
            if (Directory.Exists(path))
                return path;

            // oldest
            path = $"{programData}/HardMailAI/wwwroot".Replace("\\", "/"); // was HardMailAI
            if (Directory.Exists(path))
            {
                // TODO move it to the new location
                return path;
            }

            // best
            path = $"{programData}/${user}/myezinbox/wwwroot".Replace("\\", "/"); // was HardMailAI
            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            return path;
        }

        internal static string BrowserFilesFolder()
        {
            string wwwroot = WwwRoot();
            //string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData).Replace("\\", "/"); // TODO use util.wwwroot...
            //string path = $"{programData}/HardMailAI/wwwroot/email";
            string path = $"{wwwroot}/email";
            if (!Directory.Exists(path)) // TODO just create this at startup
                Directory.CreateDirectory(path);
            return path;
        }

        internal static bool InDebugMode()
        {
            var appDirectory = AppContext.BaseDirectory;
            return appDirectory.ToLower().IndexOf("debug") > 0;
        }

        internal static byte[] Realloc(byte[] bytes, int newSize)
        {
            byte[] tmp = new byte[newSize];
            for (int i = 0; i < tmp.Length; i++)
                if (i < bytes.Length)
                    tmp[i] = bytes[i];
                else
                    tmp[i] = 0;
            return tmp;
        }

        internal static byte[] MyGetBytesnotused(byte[] bytes, int start, int stop)
        {
            if (start >= stop)
                return null;
            byte[] tmp = new byte[stop - start];
            for (int i = 0; i < tmp.Length; i++)
                tmp[i] = bytes[i + start];
            return tmp;
        }

        /*
        static bool DebugOrRelease()
        {
            string dir = App Context.BaseDirectory;
            if (dir.Contains("Debug") || dir.Contains("Release"))
                return true;
            return false;
        }
        */

        // private static string MyFolderSlash { get; private set; } = $"{MyFolder()}/";

        /* Google HardMail OAuth2 
        static string get()
        {
            string tmp = Utility.GetString("gocspx".ToUpper());
            return $"{tmp}-{part2}-{part3}o";
        }

        static string ccc()
        {
            return $"{gcid1}.{gcid2}";
        }
        */

        internal static void getNameEmail(string source, out string email, out string name)
        {
            // mother garbage: Blizzard Entertainment, Inc<noreply@e.blizzard.com>
            // Patreon Messages <message@patreon.com>

            int at = source.IndexOf('@');
            if (at < 0)
            {
                email = string.Empty;
                name = source;
                return;
            }

            name = string.Empty;
            email = source;

            int lessthan = source.IndexOf('<');
            if (lessthan > 0)
                name = source.Substring(0, lessthan).Trim().Replace("\"", "").Trim();

            int greaterthan = source.IndexOf('>');
            if (lessthan > -1 && greaterthan > -1 && lessthan < greaterthan)
                email = source.Substring(lessthan + 1, greaterthan - lessthan - 1).Trim();
        }

        /*
		static string parseOut(string str, string sep)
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

		static string ExtractString(byte[] bytes, int start, int len)
		{
			char[] buffer = new char[len];
			for (int i = 0; i < len - start; i++)
				buffer[i] = (char)bytes[i + start];
			return new string(buffer);
		}
        */

        private static DateTime ExtractTimestamp(byte[] data, int location)
        {
            int temp = (data[location] * 0x1000000);
            temp += (data[location] * 0x10000);
            temp += (data[location] * 0x100);
            temp += (data[location]);

            short uyear = (short)(2000 + (temp >> 26));
            short umonth = (short)((temp >> 22) & 0x0F);
            short uday = (short)((temp >> 17) & 0x1F);
            short uhour = (short)((temp >> 12) & 0x1F);
            short uminute = (short)((temp >> 6) & 0x3F);
            short usecond = (short)(temp & 0x3F);

            if (uyear < 2009 || uyear > 2030)
                uyear = 2000;
            if (umonth < 1 || umonth > 12)
                umonth = 1;
            if (uday < 1 || uday > 31)
                uday = 1;
            if (uhour < 0 || uhour > 23)
                uhour = 0;
            if (uminute < 0 || uminute > 59)
                uminute = 0;
            if (usecond < 0 || usecond > 59)
                usecond = 0;
            return new DateTime(uyear, umonth, uday, uhour, uminute, usecond);
        }

        private static string GetTimestamp(DateTime dt)
        {
            return string.Format("{0:00}:", dt.Hour) + string.Format("{0:00}:", dt.Minute) + string.Format("{0:00}", dt.Second);
        }

        private static string GetDateStamp(DateTime dt)
        {
            return string.Format("{0000}", dt.Year) + string.Format("{0:00}", dt.Month) + string.Format("{0:00}", dt.Day);
        }

        private static string GetTimestamp(int year, int month, int day, int hour, int minute, int second, bool utc)
        {
            DateTime dt = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc);
            if (!utc)
                dt = dt.ToLocalTime();
            return GetTimestamp(dt);
        }

        private static string Format(TimeSpan ts)
        {
            return string.Format("{0:00}:", ts.Hours) + string.Format("{0:00}:", ts.Minutes) + string.Format("{0:00}", ts.Seconds);
        }

        private static string GetTimestamp(bool utc)
        {
            DateTime dt;
            if (utc)
                dt = DateTime.UtcNow;
            else
                dt = DateTime.Now;
            return GetTimestamp(dt);
        }

        private static string ConvertTime2Str(DateTime utc, int tzhours, int tzminutes) // , int tzoff)
        {
            try
            {
                DateTime dt;
                dt = utc.AddHours(tzhours);
                dt = dt.AddMinutes(tzminutes); //  + tzoff);
                return dt.ToShortDateString() + " " + GetTimestamp(dt);
            }
            catch (Exception)
            {
                return utc.ToShortDateString() + " " + utc.ToShortTimeString();
            }
        }

        private static DateTime ConvertTime2Date(DateTime utc, int tzhours, int tzminutes) // , int tzoff)
        {
            try
            {
                DateTime dt; //  = DateTime.Parse(utc);
                dt = utc.AddHours(tzhours);
                dt = dt.AddMinutes(tzminutes);
                return dt;
            }
            catch (Exception)
            {
                return utc; // .ToShortDateString() + " " + utc.ToShortTimeString();
            }
        }

        /*
		static String bytesToAscii(byte[] bytes)
		{
			StringBuilder ascii = new StringBuilder();
			for (int i = 0; i < bytes.Length; i++)
			{
				byte p = bytes[i];
				if ((p >= 32 && p <= 126) || (p == 10 || p == 13))
					ascii.Append((char)p);
			}
			return ascii.ToString();
		}
		*/

        private static string bytesToString(byte[] byteArray)
        {
            UTF8Encoding enc = new UTF8Encoding();
            return enc.GetString(byteArray);
            //return System.Text.Encoding.UTF8.GetString(byteArray);
        }

        private static byte[] stringToBytes(string text)
        {
            UTF8Encoding encoding = new UTF8Encoding();
            return encoding.GetBytes(text);
        }

        // ported from java code
        private static byte[] hexStringToBytes(string text)
        {
            // text = "68003100460061003100630067007500";
            int len = text.Length;
            byte[] bytes = new byte[len / 2];
            for (int i = 0; i < len; i += 2)
                bytes[i / 2] = (byte)
                    (byte)((Convert.ToUInt32("" + text[i], 16) << 4) +
                            (Convert.ToUInt32("" + text[i + 1], 16)));
            return bytes;
        }

        // ArInc frame is 96 bytes (allow larger arrays)
        // there are 4 frame types (first field identifies the frame):
        //	 frame 1: 1107
        //	 frame 2: 2670
        //	 frame 3: 5107
        //	 frame 4: 6670
        /*
		static short[] Get573Frame(byte[] bytes)
		{
			if (bytes == null || bytes.Length != 96)
			{
				return null;
			}
			short[] frame = new short[8 * 8];
			for (int i = 0; i < frame.Length; i++)
				frame[i] = (short)ExtractBits(bytes, i * 12, 12);
			return frame;
		}
		 */

        internal static string GetString(object thing)
        {
            if (thing == null)
                return string.Empty;
            if (thing.GetType() == typeof(string))
                return (string)thing;
            if (thing.GetType() == typeof(System.DBNull))
                return string.Empty;
            if (thing.GetType() == typeof(byte[]))
            {
                byte[] bytes = (byte[])thing;
                StringBuilder hex = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                    if (bytes[i] < 16)
                        hex.Append("0" + bytes[i].ToString("X"));
                    else
                        hex.Append(bytes[i].ToString("X"));
                return hex.ToString();
            }
            return thing.ToString();
        }

        internal static bool GetBool(object thing)
        {
            if (thing == null)
                return false;
            if (thing.GetType() == typeof(bool))
                return (bool)thing;
            if (thing.GetType() == typeof(Boolean))
                return (Boolean)thing;
            if (thing.GetType() == typeof(int))
                return Util.GetInt(thing) == 1;
            if (thing.GetType() == typeof(short))
                return Util.GetInt(thing) == 1;
            if (thing.GetType() == typeof(System.Int64))
                return (System.Int64)thing == 1;
            return thing.ToString().ToLower().Equals("true");
        }

        private static double GetDoub(object thing)
        {
            if (thing == null)
                return 0;
            if (thing.GetType() == typeof(double))
                return (double)thing;
            if (thing.GetType() == typeof(int))
                return (int)thing;
            if (thing.GetType() == typeof(short))
                return (short)thing;
            if (thing.GetType() == typeof(float))
                return (int)thing;
            if (thing.GetType() == typeof(byte))
                return (int)thing;
            if (thing.GetType() == typeof(System.Int64))
                return (int)(System.Int64)thing;
            if (thing.GetType() == typeof(System.Int32))
                return (int)(System.Int32)thing;
            if (thing.GetType() == typeof(System.Int16))
                return (int)(System.Int16)thing;
            return GetDoubleFromString(thing);
        }

        private static float GetFloat(object thing)
        {
            if (thing == null)
                return 0;
            if (thing.GetType() == typeof(double))
                return (float)(double)thing;
            if (thing.GetType() == typeof(int))
                return (int)thing;
            if (thing.GetType() == typeof(short))
                return (short)thing;
            if (thing.GetType() == typeof(float))
                return (int)thing;
            if (thing.GetType() == typeof(byte))
                return (int)thing;
            if (thing.GetType() == typeof(System.Int64))
                return (int)(System.Int64)thing;
            if (thing.GetType() == typeof(System.Int32))
                return (int)(System.Int32)thing;
            if (thing.GetType() == typeof(System.Int16))
                return (int)(System.Int16)thing;
            return (float)GetDoubleFromString(thing);
        }

        private static double GetDoubleFromString(object thing)
        {
            if (thing == null)
                return 0;
            try
            {
                return Double.Parse(thing.ToString());
            }
            catch (Exception)
            {
                return 0;
            }
        }

        internal static int GetInt(object? thing, int def = 0)
        {
            if (thing == null)
                return def;
            if (thing.GetType() == typeof(int))
                return (int)thing;
            if (thing.GetType() == typeof(short))
                return (short)thing;
            if (thing.GetType() == typeof(float))
                return (int)thing;
            if (thing.GetType() == typeof(double))
                return (int)thing;
            if (thing.GetType() == typeof(byte))
                return (int)thing;
            if (thing.GetType() == typeof(System.Int64))
                return (int)(System.Int64)thing;
            if (thing.GetType() == typeof(System.Int32))
                return (int)(System.Int32)thing;
            if (thing.GetType() == typeof(System.Int16))
                return (int)(System.Int16)thing;
            if (thing.GetType() == typeof(System.UInt16))
                return (int)(System.UInt16)thing;
            try
            {
                if (thing.GetType() == typeof(System.String))
                    return Int32.Parse((string)thing);
                return Int32.Parse(thing.ToString());
            }
            catch (Exception)
            {
                return def;
            }
        }

        internal static long GetLong(object thing)
        {
            if (thing == null)
                return 0;
            if (thing.GetType() == typeof(int))
                return (int)thing;
            if (thing.GetType() == typeof(long))
                return (long)thing;
            if (thing.GetType() == typeof(short))
                return (short)thing;
            if (thing.GetType() == typeof(float))
                return (int)thing;
            if (thing.GetType() == typeof(double))
                return (int)thing;
            if (thing.GetType() == typeof(byte))
                return (int)thing;
            if (thing.GetType() == typeof(System.Int64))
                return (long)(System.Int64)thing;
            if (thing.GetType() == typeof(System.Int32))
                return (int)(System.Int32)thing;
            if (thing.GetType() == typeof(System.Int16))
                return (int)(System.Int16)thing;
            try
            {
                return Int64.Parse(thing.ToString());
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // At least the user (if he sees it) will think it is encrypted
        private static byte[] SimpEncrypt(string str)
        {
            if (str == null || str.Length == 0)
                return null!;
            UnicodeEncoding uniEncoding = new UnicodeEncoding();
            return uniEncoding.GetBytes(str);
        }

        private static string SimpDecrypt(byte[] str)
        {
            if (str != null)
            {
                char[] charArray;
                UnicodeEncoding uniEncoding = new UnicodeEncoding();
                charArray = new char[uniEncoding.GetCharCount(str, 0, str.Length)];
                uniEncoding.GetDecoder().GetChars(str, 0, str.Length, charArray, 0);
                return new string(charArray);
            }
            return string.Empty;
        }

        private static byte[] SimpEncrypt2(string str)
        {
            byte[] bytes = Util.SimpEncrypt(str);
            byte[] compressed = Util.MyCompress(bytes);
            return compressed;
        }

        private static string SimpDecrypt2(byte[] bytes)
        {
            int len;
            byte[] decompressed = Util.MyDecompress(bytes, out len);
            byte[] dby = new byte[len];
            for (int i = 0; i < len; i++)
                dby[i] = decompressed[i];
            return Util.SimpDecrypt(dby);
        }

        /*
		static byte[] GetBytes(byte[] bytes, int start, int stop)
		{
			// ignore the size of bytes, it is not relevent
			byte[] tmp = new byte[stop - start];
			for (int i = 0; i < tmp.Length; i++)
				tmp[i] = bytes[i + start];
			return tmp;
		}

		static byte[] Concat(byte[] one, byte[] two)
		{
			byte[] final = new byte[one.Length + two.Length];
			Array.Copy(one, 0, final, 0, one.Length);
			Array.Copy(two, 0, final, one.Length, two.Length);
			return final;
		}
		 * */

        private static string CutOneWord(string text)
        {
            int last = text.LastIndexOf(' ');
            if (last < 100)
                return text.Substring(0, text.Length - 1);      // unlikely
            return text.Substring(0, last);
        }

        /*
		static void Save2Disk(string filename, byte[] data, int start, int len)
		{
			byte[] tmp = new byte[len];
			for (int i = 0; i < len; i++)
				tmp[i + start] = data[i];
			Save2Disk(filename, tmp);
		}
		*/

        private static void Save2Disk(string filename, byte[] data)
        {
            try
            {
                FileStream fs = new FileStream(filename, FileMode.Create);
                BinaryWriter writer = new BinaryWriter(fs);
                writer.Write(data);
                writer.Close();
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to write " + filename);
            }
        }

        private static bool Save2Disk(string filename, string data)
        {
            try
            {
                FileStream fs = new FileStream(filename, FileMode.Create);
                TextWriter tw = new StreamWriter(fs);
                tw.Write(data);
                tw.Close();
                fs.Close();
                return true;
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to write " + filename);
                return false;
            }
        }

        private static StreamWriter writer; // TODO close?
        private static bool StartExportAppend(string filename)
        {
            try
            {
                FileStream fs = new FileStream(filename, FileMode.Append);
                writer = new StreamWriter(fs);
                return true;
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to write " + filename);
                return false;
            }
        }

        private static bool ExportAppend(string data)
        {
            try
            {
                if (writer != null)
                    if (data == null)
                        writer.WriteLine();
                    else
                        writer.Write(data);
                return true;
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to write");
                return false;
            }
        }

        private static void CloseExporter()
        {
            try
            {
                if (writer != null)
                    writer.Close();
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to close");
            }
        }

        // special helper
        private static void Save2Disk(string filename, Hashtable table)
        {
            try
            {
                //				SpecialDirectories.
                //				System.Environment.UserName
                //				string filepath = @System.Windows.Forms.Application.user
                //				string filepath = @System.Windows.Forms.Application.UserAppDataPath + "\\" + prefix_;
                string filepath = @System.Environment.SpecialFolder.Desktop + "\\" + filename;

                FileStream fs = new FileStream(filename, FileMode.Create);
                BinaryWriter writer = new BinaryWriter(fs);
                for (int i = 0; i < table.Count; i++)
                {
                    // Object o = table["" + i];
                    byte[] data = (byte[])table["" + i];
                    writer.Write(data);
                }
                writer.Close();
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to write " + filename);
            }
        }

        internal static long date2Unix(DateTime dt)
        {
            return ((DateTimeOffset)dt).ToUnixTimeSeconds();
        }

        internal static DateTime unix2DateTime(long time_t)
        {
            DateTimeOffset dateTimeOffset = DateTimeOffset.FromUnixTimeSeconds(time_t);
            return dateTimeOffset.DateTime.ToLocalTime();
        }

        private static byte[] MyCompress(byte[] data)
        {
            try
            {
                MemoryStream ms = new MemoryStream();
                GZipStream compressedzipStream = new GZipStream(ms, CompressionMode.Compress, true);
                compressedzipStream.Write(data, 0, data.Length);
                compressedzipStream.Close();
                return ms.ToArray();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Compress() " + ex);
            }
            return null;
        }

        // realloc would be a better name...
        private static byte[] Resize(byte[] bytes, int newSize)
        {
            byte[] tmp = new byte[newSize];
            for (int i = 0; i < tmp.Length; i++)
                if (i < bytes.Length)
                    tmp[i] = bytes[i];
                else
                    tmp[i] = 0;
            return tmp;
        }

        private static byte[] concat(byte[] one, byte[] two)
        {
            byte[] tmp = new byte[one.Length + two.Length];
            int pos = 0;
            for (int i = 0; i < one.Length; i++, pos++)
                tmp[pos] = one[i];
            for (int i = 0; i < two.Length; i++, pos++)
                tmp[pos] = two[i];
            return tmp;
        }

        public static void ReplaceBytes(byte[] bytes, int start, byte[] with)
        {
            if (start < 0 || bytes == null || with == null || bytes.Length < 1 || with.Length < 1)
                return;
            for (int i = 0; i < with.Length && start + i < bytes.Length; i++)
                bytes[start + i] = with[i];
        }

        public static byte[] MyGetBytes(byte[] bytes, int start, int stop)
        {
            if (start >= stop)
                return null;
            byte[] tmp = new byte[stop - start];
            for (int i = 0; i < tmp.Length; i++)
                tmp[i] = bytes[i + start];
            return tmp;
        }

        internal static byte[] HexStringToBytes(string text)
        {
            if (text == null || text.Length == 0)
                return null;
            try
            {
                return Hex.Decode(text);
            }
            catch (Exception ex)
            {
                Console.WriteLine("HexStringToBytes failed " + ex.Message);
                return null;
            }
        }

        private static byte[] Concat(byte[] one, byte[] two)
        {
            byte[] final = new byte[one.Length + two.Length];
            Array.Copy(one, 0, final, 0, one.Length);
            Array.Copy(two, 0, final, one.Length, two.Length);
            return final;
        }

        private static byte[] Concat(ArrayList byteslist)
        {
            if (byteslist == null || byteslist.Count == 0)
                return new byte[0];

            byte[] all = (byte[])byteslist[0];
            for (int i = 1; i < byteslist.Count; i++)
                all = Util.Concat(all, (byte[])byteslist[i]);
            return all;
        }

        private static string GetPath(string path)
        {
            if (path != null && path.LastIndexOf('\\') > 0)
                return path.Substring(0, path.LastIndexOf('\\'));
            return path;
        }

        // isn't this the same as GetShortName?
        private static string GetName(string path)
        {
            if (path == null || path.Length < 2)
                return path;
            string name = path;
            if (name.LastIndexOf('\\') > 0)
                name = name.Substring(name.LastIndexOf('\\') + 1);
            return name;
        }

        // given a full filepath return filename without the path
        private static String GetShortName(String path)
        {
            if (path == null || path.Length < 2)
                return "unknown";
            String name = path;
            if (name.LastIndexOf('\\') > 0)
                name = name.Substring(name.LastIndexOf('\\') + 1);
            if (name.LastIndexOf('/') > 0)
                name = name.Substring(name.LastIndexOf('/') + 1);
            return name;
        }

        internal static string UnGZip(byte[] data)
        {
            // TODO need to loop or something, what if the receive buffer isn't big enough (use stream?)
            MemoryStream ms = new MemoryStream(data);
            GZipStream sr = new GZipStream(ms, CompressionMode.Decompress);
            byte[] byteArray = new byte[data.Length * 20 + 1024 * 4];
            int rByte = sr.Read(byteArray, 0, byteArray.Length);     // decompress
            StringBuilder sB = new StringBuilder();
            for (int i = 0; i < rByte; i++)
                sB.Append((char)byteArray[i]);
            sr.Close();
            ms.Close();
            sr.Dispose();
            ms.Dispose();
            return sB.ToString();
        }

        private static byte[] MyDecompress(byte[] data, out int len)
        {
            // TODO need to loop or something, what if the receive buffer isn't big enough (use stream?)
            try
            {
                System.IO.MemoryStream ms = new System.IO.MemoryStream(data);
                System.IO.Compression.GZipStream sr = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionMode.Decompress);
                byte[] byteArray = new byte[data.Length * 20 + 1024 * 4];
                len = sr.Read(byteArray, 0, byteArray.Length);   // decompress
                sr.Close();
                ms.Close();
                sr.Dispose();
                ms.Dispose();
                return byteArray;
            }
            catch (Exception)
            {
                len = 0;
                return null;
            }
        }

        /*
		static byte[] SimpkdleEncrypt2(string str)
		{
			byte[] bytes = Util.SimpleEncrypt(str);
			byte[] compressed = Util.Compress(bytes);
			return compressed;
		}

		static string SimplkjeDecrypt2(byte[] bytes)
		{
			int len;
			byte[] decompressed = Util.Decompress(bytes, out len)stringToBytes;
			byte[] dby = new byte[len];
			for (int i = 0; i < len; i++)
				dby[i] = decompressed[i];
			return Util.SkimpleDecrypt(dby);
		}
		*/

        protected static void TestCompression()
        {
#if DEBUG
            string str = "a123abc78GHIXX";
            byte[] ba = SimpEncrypt2(str);
            /*
			string hex = Util.GetString(ba);
			byte[] fromhex = Util.hexStringToBytes(hex);
			string done = SimpleDecrypt2(fromhex);
			if (str.Equals(done))
				System.Diagnostics.Debug.WriteLine("good");
			else
				System.Diagnostics.Debug.WriteLine("bad");
			*/

            byte[] bytes = Util.SimpEncrypt(str);
            byte[] compressed = Util.MyCompress(bytes);

            int len;
            byte[] decompressed = Util.MyDecompress(compressed, out len);
            byte[] dby = new byte[len];
            for (int i = 0; i < len; i++)
                dby[i] = decompressed[i];
            string got = Util.SimpDecrypt(dby);
            if (str.Equals(got))
                System.Diagnostics.Debug.WriteLine("good");
            else
                System.Diagnostics.Debug.WriteLine("bad");
#endif
        }

        /*
        System.Text.StringBuilder sB = new System.Text.StringBuilder();
        for (int i = 0; i < rByte; i++)
            sB.Append((char)byteArray[i]);
        return sB;
         */

        private static bool IsPosition(int rc)
        {
            switch (rc)
            {
                case 0: return true;
                case 52: return true;
                case 129: return true;
                case 135: return true;
                case 232: return true;
                default: return false;
            }
        }

        // rename this method...
        private static void OpenFile(string name)
        {
            //			string fullpath = System.Windows.Forms.Application.StartupPath + "\\" + name;
            //			if (File.Exists(fullpath))
            //				System.Diagnostics.Process.Start(fullpath);
            //			else
            //				System.Windows.Forms.MessageBox.Show("Unable to locate the file: " + name, "Error");
        }

        private static void StartApp(string app)
        {
            try
            {
                System.Diagnostics.Process.Start(app);
            }
            catch (Exception)
            {
                MainWindow.Instance.TellUser("Failed", $"Unable to launch {app}, try opening it manually");
            }
        }

        private static String FormatHeading(int head)
        {
            if (head == 0)
                return "360";
            if (head < 10)
                return "00" + head;
            if (head < 100)
                return "0" + head;
            return head.ToString();
        }

        protected static string ReadFile(string filepath)
        {
            try
            {
                using (StreamReader sr = new StreamReader(filepath))
                {
                    return sr.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("ReadFile(" + filepath + ") " + ex.Message);
            }
            return null;
        }

        private static bool FileExists(string filename)
        {
            return System.IO.File.Exists(filename);
        }

        private static object ReadXml(string filename, System.Type type)
        {
            try
            {
                if (File.Exists(filename))
                {
                    XmlSerializer serializer = new XmlSerializer(type);
                    FileStream fs = new FileStream(filename, FileMode.Open);
                    object o = serializer.Deserialize(fs);
                    fs.Close();
                    return o;
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Failed to read " + filename + "\n" + ex.ToString());
            }
            return null;
        }

        private static bool WriteXml(string filename, Type type, object o)
        {
            try
            {
                XmlSerializer serializer = new XmlSerializer(type);
                TextWriter writer = new StreamWriter(filename);
                serializer.Serialize(writer, o);
                writer.Close();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static byte[] ReadBinary(string filename)
        {
            FileStream infs = null;
            BinaryReader reader = null;
            try
            {
                FileInfo fi = new FileInfo(filename);
                infs = File.Open(filename, FileMode.Open);
                reader = new BinaryReader(infs);
                return reader.ReadBytes((int)fi.Length);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Failed to open " + filename + " for reading " + ex);
                return null;
            }
            finally
            {
                if (infs != null)
                    infs.Close();
                if (reader != null)
                    reader.Close();
            }
        }

        private static string ReadFileAsString(string filename)
        {
            FileStream infs = null;
            StreamReader reader = null;
            try
            {
                reader = File.OpenText(filename);
                string input = null;
                string final = string.Empty;
                while ((input = reader.ReadLine()) != null)
                    final += input;
                return final;

                //				FileInfo fi = new FileInfo(filename);
                //				infs = File.Open(filename, FileMode.Open);
                //				reader = new StringReader(infs);
                //				return reader.ReadString();
            }
            catch (Exception)
            {
                Logger.Instance.Error("Failed to open " + filename + " for reading");
                return null!;
            }
            finally
            {
                if (infs != null)
                    infs.Close();
                if (reader != null)
                    reader.Close();
            }
        }

        private static bool InternetTest()
        {
            try
            {
#if !DEBUG
				System.Net.IPHostEntry e = System.Net.Dns.GetHostEntry("www.google.com");
#endif
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsEmail(object email)
        {
            if (email == null)
                return false;
            return Regex.IsMatch(email.ToString(), @"^([0-9a-zA-Z]([-\.\w]*[0-9a-zA-Z])*@([0-9a-zA-Z][-\w]*[0-9a-zA-Z]\.)+[a-zA-Z]{2,9})$");
        }

        // Regex r = new Regex(@"\w+@(\w+\.)+\w+");
        //return r.IsMatch(email);

        // TODO better name
        internal static string Strip(string data, string junk)
        {
            int i = data.IndexOf(junk);
            if (i < 0 || i == data.Length)
                return data;
            return data.Substring(i + junk.Length, data.Length - i - junk.Length);
        }

        // remove text json doesn't like
        /*
		private static string C lean4Json(string text)
		{
			return text.R eplace("\"", "");
		}
        */

        // duplicate!
        private string Clean_use_pkee(string mess)
        {
            if (mess == null || mess.Length == 0)
                return mess;
            try
            {
                byte[] bytes = Encoding.ASCII.GetBytes(mess);
                char[] chars = Encoding.ASCII.GetChars(bytes);
                return new string(chars);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Mr.Clean(" + mess + ") " + ex);
                return mess;
            }
        }

        private static void Sort(string[] names)
        {
            bool change;
            do
            {
                change = false;
                for (int i = 0; i < names.Length - 1; i++)
                    if (names[i].CompareTo(names[i + 1]) > 0)
                    {
                        Swap(names, i);
                        change = true;
                    }
            }
            while (change);
        }

        private static void Swap(string[] names, int i)
        {
            string tmp = names[i];
            names[i] = names[i + 1];
            names[i = 1] = tmp;
        }

        static int[] MASK = new int[]
        {
            0x80, 0x40, 0x20, 0x10, 0x8, 0x4, 0x2, 0x1
        };
        static int[] SHIFT = new int[]
        {
            7, 6, 5, 4, 3, 2, 1, 0
        };

        // utility to extract bits
        private static int ExtractBits(byte[] bytes, int bitidx, int len)
        {
            int result = 0;
            for (int i = 0; i < len; i++)
            {
                int bytepos = bitidx / 8;
                int bitpos = bitidx % 8;
                byte b = bytes[bytepos];
                int bit = (b & MASK[bitpos]) >> SHIFT[bitpos];
                result += bit << (len - i - 1);
                bitidx++;
            }
            return result;
        }

        // utility to shift bytes
        private static byte[] ShiftBytes(int start, int end, byte[] buffer)
        {
            for (int i = 0; i < end - start; i++)
                buffer[i] = buffer[i + start];
            return buffer;
        }

        // prepare for editing in quill
        internal static string EscapeSingleQuotes(string html)
        {
            // TODO careful not to do twice?
            return html.Replace("'", "\\'");
        }

        // remove crap that breaks CleanandRepair()
        internal static string QuickCleanHtml(string html)
        {
            if (html == null)
                return string.Empty; // or handle null everywhere?
            html = RemoveComments(html);
            html = Removve(html, "<grammarly-desktop-integration", "</grammarly-desktop-integration>"); // Grammarly assholes
            html = Removve(html, "<custom", ">"); // Blizzard assholes
            html = html.Replace("o:p", "span"); // ScanCentral assholes
            html = html.Replace($"fonts.googleapis.com", "localhost");
            html = FixLinks(html);
            return html;
        }

        /* keep this code even though browser probably does a better job
        // TODO wtf is this called anymore or what??? I think maybe just CleanHtmlStrict is called???
        // this clean will keep a valid document
        protected static string TidyHtml(string html)
        {
            if (html == null)
                return string.Empty; // or handle null everywhere?

            string backup = html;
            html = QuickCleanHtml(html);

            try
            {
                // http://www.html-tidy.org
                using (Document doc = Document.FromString(html))
                {
                    doc.ShowWarnings = false;
                    doc.Quiet = true;
                    doc.OutputXhtml = true; // okay for read-only I guess
                    doc.CleanAndRepair();
                    var cleanhtml = doc.Save();
                    if (cleanhtml != null && cleanhtml.Length > 32)
                        html = cleanhtml;
                    else
                        Debug.WriteLine($"\n\n\nThe following email contains some crap that TidyHtml could not deal with\n{backup}\n\n\n");
                }
            }
            catch (AccessViolationException)
            {
                Debug.WriteLine("AccessViolationException caught! ");
            }

            // html = FixLinks(html);  moved to quickclean

            // jan. 6
            Debug.WriteLine("\n\n\n NOT clearning rest ");
            return html;

            // no don't do this, keep a valid document
            // this will strip out everything but the body; TODO wrap in a div????
            // if (html.Contains("<body"))
            //     html = RemoveBody(html);

            // no don't do this, keep a valid document
            //int start = html.IndexOf("<!DOCTYPE");
            //if (start == -1)
            //    start = html.IndexOf("<!doctype");
            //if (start > -1)
            //{
            //    int end = html.IndexOf(">", start);
            //    if (end > -1)
            //        html = html.Substring(end + 1);
            //}

            // html = RemoveSomeContent(html, "<head", "</head>");
            // html = RemoveSomeContent(html, "<script", "</script>");
            // html = RemoveSomeContent(html, "<style", "</style>");

            // leave single quotes, but remove before trying to edit or reply

// TODO0            fcccuuuckckckck

            html = html
                .Replace($"\r\n", " ")
                .Replace($"\r", " ")
                .Replace($"\n", " ")
                .Replace($"“", "\"") 
                .Replace($"”", "\"")
                .Replace($">??<", "><")
                .Replace($">???<", "><")
                .Replace($"??", "")
                .Replace($"’", "'") // right quote 
                .Replace($"???", "") // these question marks break quill
                .Replace($"fonts.googleapis.com", "localhost") // stupid takes forever to load


// dec.22 TODO don't?            html = Regex.Replace(html, "&#\\d+;", ""); // get rid of special HTML characters


                //.Replace("<html", "<span")  // sometimes can't find the end tags, why not???
                //.Replace("<body", "<span")
                //.Replace("</html>", "</span>")
                //.Replace("</body>", "</span>")
                ;
Debug.WriteLine("does this cause problems?");




//This encoding is used when an email contains characters that cannot be represented in a standard 7-bit ASCII format. 
//In quoted-printable encoding, special characters are represented as an equals sign (=) followed by two hexadecimal digits1.
//The sequence =E2=80=99 represents the Unicode character for a right single quotation mark (’) 


            // nothing html = html.Replace("&#847;", string.Empty);

            //string pattern = @"[\r\n]+";
            // string pattern = @"[\r\n]+";
            // string replacement = "&#847;"; // Replace with a single newline character
            // html = Regex.Replace(html, pattern, replacement);
            // html = RemoveDiacritics(html);



            return html;
        }
*/

        // also for edit? this is called for edit
        // because I am dropping some html into a document the html cannot itself be a document
        // TODO this is required for edit/reply/AI - it is not known which parts are essential

        internal static string CleanExcessiveBreaks(string html)
        {
            string pattern = @"(<br>\s*){2,}";
            string replacement = "<br><br>";
            Regex regex = new Regex(pattern);
            return regex.Replace(html, replacement);
        }

        internal static string CleanExcessiveNewLines(string text)
        {
            string pattern = @"(\n\s*){2,}";
            string replacement = "\n\n";
            Regex regex = new Regex(pattern);
            return regex.Replace(text, replacement);
        }

        // private static int test = 0;

        internal static string CleanHtmlStrict(string html) // , bool keepNewlines = false)
        {
            html = QuickCleanHtml(html);

            // this will strip out a lot (if there); TODO wrap in div?
            if (html.Contains("<body"))
                html = RemoveBody(html); // return just the content of the body

            // after stripping everything but the content of the body, everything else should already be gone!
            int start = html.IndexOf("<!DOCTYPE");
            if (start == -1)
                start = html.IndexOf("<!doctype");
            if (start > -1)
            {
                int end = html.IndexOf(">", start);
                if (end > -1)
                    html = html.Substring(end + 1);
            }

            // html = RemoveSomeContent(html, "<html", "</html>"); wouldn't this remove the whole document sometimes...!
            html = RemoveSomeContent(html, "<head", "</head>");
            html = RemoveSomeContent(html, "<script", "</script>");

            //if (!keepStyles)
            //    html = RemoveSomeContent(html, "<style", "</style>");

            return html
                .Replace($"\r\n", "")
                .Replace($"\r", "")
                .Replace($"\n", "")
                ;

            /*
                        // all this is still necessary, don't know why... maybe not the question marks
            or not
                        if (test == 0)
                        {
                            // this worked!!!!!
                          html = html
                            .Replace($"\r\n", "")
                            .Replace($"\r", "")
                            .Replace($"\n", "")
                            ;
                        }
                        else if (test == 1)
                        {
                            // failed!!!
                          html = html
                            .Replace($"“", "`")
                            .Replace($"”", "`")
                            .Replace($">??<", "><")
                            .Replace($">???<", "><")
                            .Replace($"??", "")
                            .Replace($"???", "") // these question marks break quill
                            ;
                        }
                        else if (test == 2)
                        {
                          html = html
                            .Replace($"“", "`")
                            .Replace($"”", "`")
                            .Replace($"???", "") // these question marks break quill
                            .Replace("<html", "<span")  // sometimes can't find the end tags, why not???
                            .Replace("</html>", "</span>")
                            .Replace($"\r\n", "")
                            .Replace($"\r", "")
                            .Replace($"\n", "")
                            ;
                        }
                        else if (test == 3)
                        {
                            // duplicate!!
                          html = html
                            .Replace($"\r\n", "")
                            .Replace($"\r", "")
                            .Replace($"\n", "")
                            ;
                        }
                        else if (test == 4)
                        {
                          html = html
                            .Replace($"“", "`")
                            .Replace($"”", "`")
                            .Replace($">??<", "><")
                            .Replace($">???<", "><")
                            .Replace($"??", "")
                            .Replace($"???", "") // these question marks break quill
                            .Replace("<html", "<span")  // sometimes can't find the end tags, why not???
                            .Replace("</html>", "</span>")
                            .Replace($"\r\n", "")
                            .Replace($"\r", "")
                            .Replace($"\n", "")
                            ;
                        }
                        else if (test == 5)
                        {
                          html = html
                            .Replace($"“", "`")
                            .Replace($"”", "`")
                            .Replace($">??<", "><")
                            .Replace($">???<", "><")
                            .Replace($"??", "")
                            .Replace($"???", "") // these question marks break quill
                            .Replace("<html", "<span")  // sometimes can't find the end tags, why not???
                            .Replace("</html>", "</span>")
                            .Replace($"\r\n", "")
                            .Replace($"\r", "")
                            .Replace($"\n", "")
                            ;
                        }
                        else
                        {
                          html = html
                            .Replace($"“", "`")
                            .Replace($"”", "`")
                            .Replace($">??<", "><")
                            .Replace($">???<", "><")
                            .Replace($"??", "")
                            .Replace($"???", "") // these question marks break quill
                            .Replace("<html", "<span")  // sometimes can't find the end tags, why not???
                            .Replace("</html>", "</span>")
                            .Replace($"\r\n", "")
                            .Replace($"\r", "")
                            .Replace($"\n", "")
                            ;
                        }

                        test++;
            */

            // TODO or not TODO html = StripInlineStyles(html);
            // already done html = FixLinks(html);
            /*
            if (!keepNewlines)
            {
                html = html
                    .Replace($"\r\n", "")
                    .Replace($"\r", "")
                    .Replace($"\n", "")
                    ;
            }
            */



            // already done html = Regex.Replace(html, "&#\\d+;", ""); // get rid of special HTML characters

            return html;
        }


        /*
                static string CleanHtml(string data)
                {
                    if (data == null || data.Length < 1)
                        return string.Empty;

                    // TODO remove <html> <head> <body> and like that

                    data = FixLinks(data);
                    // don't need? data = Util.CleanHtml(data);

                    // TODO replace links to show the text of the link and go to #
                    // TODO where do all the extra "" come from? not incoming email?

                    return data

                        //.Replace($"'", "`") // single-quotes break quill
                        .Replace($"'", "") // TODO can I just remove single quotes???? 

                        .Replace($"\r\n", "")
                        .Replace($"\r", "")
                        .Replace($"\n", "")
                        .Replace($"“", "`")
                        .Replace($"”", "`")
                        .Replace($">??<", "><")
                        .Replace($">???<", "><")
                        .Replace($"??", " ")
                        .Replace($"???", " ") // these question marks break quill
                        .Replace($"fo nts.googleapis.com", "localhost") // stupid takes forever to load
                        ;
                }
        */

        private static string RemoveComments(string html)
        {
            int scomment = html.IndexOf("<!--");
            while (scomment > -1)
            {
                int ecomment = html.IndexOf("-->");
                if (ecomment < scomment)
                    break;

                string prefix = html.Substring(0, scomment);
                string suffix = html.Substring(ecomment + 3);
                html = $"{prefix}{suffix}";

                scomment = html.IndexOf("<!--");
            }
            return html;
        }

        // make sure links use target blank
        private static string FixLinks(string html)
        {
            int sanchor = html.IndexOf("<a");
            while (sanchor > -1)
            {
                int eanchor = html.IndexOf(">", sanchor);
                if (eanchor < 0)
                    break;
                int blank = html.IndexOf("_blank", sanchor);

                if (blank < 0 || blank > eanchor) // no blank, or blank is later in document
                {
                    // found a link without _blank, add
                    // string prefix = html.Substring(0, eanchor + 1);
                    // string suffix = html.Substring(eanchor + 1);

                    string prefix = html.Substring(0, eanchor); // AI says this is better
                    string suffix = html.Substring(eanchor);

                    // possible target exists with another value...
                    html = $"{prefix} target=\"_blank\"{suffix}";
                }
                sanchor = html.IndexOf("<a", eanchor);
            }
            return html;
        }

        private static string Offnotused(string html)
        {
            // html = R emove(html, "<style", "</style>");
            // html = Re move(html, "<meta", "\">");
            html = Removve(html, "<grammarly-desktop-integration", "</grammarly-desktop-integration>");
            return html;
        }

        private static string StripInlineStyles(string html)
        {
            while (true)
            {
                int style = html.IndexOf(" style=");
                if (style < 0)
                    break;
                int endstyle = html.IndexOf("\"", style + "style=".Length + 2);
                if (endstyle < style)
                    break;
                // TODO is this math right?
                string prefix = html.Substring(0, style + 1); // include the space, just in case
                string suffix = html.Substring(endstyle + 1);
                html = prefix + suffix;
                // style = html.IndexOf(" style=", endstyle);
            }
            return html;
        }

        private static string RemoveDiacritics(string text)
        {
            string normalizedText = text.Normalize(NormalizationForm.FormD);
            StringBuilder result = new StringBuilder();

            foreach (char c in normalizedText)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        private static string RemoveBody(string doc)
        {
            int bodyStart = doc.IndexOf("<body"); // do not look for the > at the end, might be other 
            int bodyEnd = doc.IndexOf("</body>");

            if (bodyStart >= 0 && bodyEnd > bodyStart)
            {
                bodyStart = doc.IndexOf('>', bodyStart);
                return doc.Substring(bodyStart + 1, bodyEnd - bodyStart - 1);
            }

            return doc;
        }

        protected static string Removve(string content, string start, string end)
        {
            while (true)
            {
                int a = content.IndexOf(start);
                int b = content.IndexOf(end);
                if (a < 0 || b < 0 || a > b)
                    return content;
                string prefix = content.Substring(0, a);
                string suffix = content.Substring(b + end.Length);
                content = $"{prefix}{suffix}";
            }
        }

        // removes a junk in the middle of content 
        internal static string RemoveSomeContent(string content, string start, string end)
        {
            int a;
            while ((a = content.IndexOf(start)) >= 0)
            {
                int b = content.IndexOf(end, a);
                if (b < 0)
                    break;

                b += end.Length;
                content = content.Remove(a, b - a); // this is actually pretty good...
            }
            return content;
        }

        // do not include the closing tag with start
        private string RemoveTagnt(string content, string start, string end)
        {
            while (true)
            {
                int a = content.IndexOf(start);
                if (a < 0)
                    return content;
                int b = content.IndexOf(end, a);
                if (b < 0)
                    return content;

                if (a == 0)
                {
                    // should not need this 0 just returns empty string
                    content = content.Substring(b + end.Length);
                    continue;
                }
                if (a < 0 || b < 0 || a == b)
                    return content;

                Debug.WriteLine(content);
                Debug.WriteLine(start + " " + a);
                Debug.WriteLine(end + " " + b);

                string prefix = content.Substring(0, a);
                string suffix = content.Substring(b + end.Length);
                content = prefix + suffix;
            }
            return content;
        }

        internal static string InsertAtTop(string insert, string html)
        {
            int body = html.IndexOf("<body");
            if (body < 0)
                return $"{insert}{html}";

            int bodyend = html.IndexOf(">", body);
            if (bodyend < 0)
                return $"{insert}{html}";

            string prefix = html.Substring(0, bodyend + 1);
            string suffix = html.Substring(bodyend + 1);
            return $"{prefix}{insert}{suffix}";
        }

        internal static string InsertAtBottom(string insert, string html)
        {
            int body = html.LastIndexOf("</body");
            if (body < 0)
                return $"{html}{insert}";

            string prefix = html.Substring(0, body);
            string suffix = html.Substring(body);
            return $"{prefix}{insert}{suffix}";
        }

        protected static string Stripp(string addressy)
        {
            if (addressy == null || addressy.IndexOf("<") < 0)
                return addressy;
            var s = addressy.IndexOf('<');
            var e = addressy.IndexOf('>');
            if (e > s)
                return addressy.Substring(s + 1, e - s - 1);
            return addressy;
        }

        internal static string ReduceBlankLines(string text)
        {
            //string pattern1 = @"\r\n\s*{3,}";
            string pattern = @"(\n\s*){3,}";
            // string pattern2 = @"\n\s*{3,}";
            string replacement = "\n\n";
            text = Regex.Replace(text, pattern, replacement);
            //text = Regex.Replace(text, pattern1, replacement);
            // text = Regex.Replace(text, pattern2, replacement);
            return text.Trim();
        }

        internal static string FormatParagraph(string paragraph, int terminalWidth)
        {
            string[] words = paragraph.Split(' ');
            StringBuilder result = new StringBuilder();
            StringBuilder line = new StringBuilder();

            foreach (string word in words)
            {
                if ((line.Length + word.Length) >= terminalWidth)
                {
                    result.AppendLine(line.ToString());
                    line.Clear();
                }
                line.Append($"{word} ");
            }

            if (line.Length > 0)
            {
                result.AppendLine(line.ToString());
            }

            return result.ToString();
        }

        internal static string CleanText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            text = text.Replace("\\n", "\n");
            text = text.Replace("\\t", "\t");

            text = text.Trim();
            if (text.StartsWith("\""))
                text = text.Substring(1);
            if (text.EndsWith("\""))
                text = text.Substring(0, text.Length - 1);
            text = text.Trim();

            /*
            while (text.StartsWith("\\n"))
                text = text.Substring(1);
            while (text.EndsWith("\\n"))

            if (text.StartsWith("\"\n"))
                text = text.Substring(2);
            if (text.Length > 0 && text[0] == '\"')
                text = text.Substring(1).TrimStart();
            */

            return text;
        }
        
        internal static string Text2Html(string text)
        {
            return text.Replace("\r\n", "<br>")
                .Replace("\r", "<br>")
                .Replace("\n", "<br>")
                ;
        }

        internal static string CleanChatResponse(string html)
        {
            if (html.StartsWith("```html\n"))
                html = html.Substring(8);
            if (html.StartsWith("```\n"))
                html = html.Substring(4);
            if (html.EndsWith("\n```"))
                html = html.Substring(0, html.Length - 4);
            html = html.Replace("```", "");
            html = html.Replace("<html>", "<span>");
            html = html.Replace("<body>", "<body>");
            return html;
        }

        internal static string HHMMSSTimeStamp()
        {
            return string.Format("{0:00}", DateTime.Now.Hour) +
                ":" + string.Format("{0:00}", DateTime.Now.Minute) +
                ":" + string.Format("{0:00}", DateTime.Now.Second);
        }
    }
}
