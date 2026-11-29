using System;
using System.IO;
using System.Text;
using Org.BouncyCastle.Utilities.Encoders;

namespace HardMail
{
    // TODO move this stuff to other util class
    public class Utility
    {
        private static bool CanWriteToCurrentFolder()
        {
            string tmp = @".\tmpfileonly23.tmp";
            FileStream file = null;
            try
            {
                file = File.OpenWrite(tmp);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            file.Close();
            File.Delete(tmp);
            return true;
        }

        private static void Backup(string from, string to)
        {
            if (!File.Exists(from))
                return;
            if (File.Exists(to))
                File.Delete(to);
            File.Copy(from, to);
        }

        /*
        private static bool hasWriteAccessToFolder(string folderPath)
        {
            try
            {
                System.Security.AccessControl.DirectorySecurity ds = Directory.GetAccessControl(folderPath);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }
        */

        static private int GetInt(object thing)
        {
            if (thing == null)
                return 0;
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
                return 0;
            }
        }

        private static string GetString(object thing)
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

        static private bool GetBool(object thing)
        {
            if (thing == null)
                return false;
            if (thing.GetType() == typeof(bool))
                return (bool)thing;
            if (thing.GetType() == typeof(Boolean))
                return (Boolean)thing;
            return thing.ToString().ToLower().Equals("true");
        }

        /*
        static private double GetDouble(object thing)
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

        static private float GetFloat(object thing)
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
        */

        static private double GetDoubleFromString(object thing)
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

        static private void ReplaceBytes(byte[] bytes, int start, byte[] with)
        {
            if (start < 0 || bytes == null || with == null || bytes.Length < 1 || with.Length < 1)
                return;
            for (int i = 0; i < with.Length && start + i < bytes.Length; i++)
                bytes[start + i] = with[i];
        }

        private static byte[] MyGetBytes(byte[] bytes, int start, int stop)
        {
            if (start >= stop)
                return null;
            byte[] tmp = new byte[stop - start];
            for (int i = 0; i < tmp.Length; i++)
                tmp[i] = bytes[i + start];
            return tmp;
        }

        private static byte[] Realloc(byte[] bytes, int newSize)
        {
            byte[] tmp = new byte[newSize];
            for (int i = 0; i < tmp.Length; i++)
                if (i < bytes.Length)
                    tmp[i] = bytes[i];
                else
                    tmp[i] = 0;
            return tmp;
        }

        private static byte[] HexStringToBytes(string text)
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

    }
}
