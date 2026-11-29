using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

//  I'd suggest using the PgpCore project, which makes working with Bouncy Castle easier.
namespace HardMail
{
    internal class Codec
    {
        private string _key = "";
        private AESWrapper _aesw;

        private string _Delimiter = "<||^1^||>";

        public bool success = true;

        internal Codec(string passcode)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(passcode);
            string nonshittykey = Util.GetString(bytes);
            _key = nonshittykey.PadRight(32, '0');   // was 64, but for 256 bit I need 32 bytes, right?
            _aesw = new AESWrapper();
            _aesw.Init(_key);
        }

        private string EncodeBase64(string value)
        {
            byte[] valueBytes = Encoding.UTF8.GetBytes(value);
            return Convert.ToBase64String(valueBytes);
        }

        static string DecodeBase64(string value)
        {
            byte[] valueBytes = Convert.FromBase64String(value);
            return Encoding.UTF8.GetString(valueBytes);
        }

        internal static string Protect(string data)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(data);
            byte[] encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }

        internal static string Unprotect(string data)
        {
            byte[] bytes = Convert.FromBase64String(data);
            byte[] decrypted = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(decrypted);
        }

        internal string Encrypt(string data)
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(data + _Delimiter); // why did I add the delimiter? some kind of check?
                byte[] output = _aesw.Encrypt(bytes);
                return Util.GetString(output);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Encryption failed: {ex.Message}");
                success = false;
                return null;
            }
        }

        internal string Decrypt(string data)
        {
            try
            {
                byte[] bytes = Util.HexStringToBytes(data);
                if (bytes == null)
                {
                    success = false;
                    return null;
                }
                byte[] decrypted = _aesw.Decrypt(bytes);
                if (decrypted == null)
                {
                    success = false;
                    return null;
                }

                success = true;
                string text = Encoding.UTF8.GetString(decrypted);
                var delim = text.IndexOf(_Delimiter);
                if (delim > 0)
                    return text.Substring(0, delim);
                success = false;
                return null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Decryption failed: {ex.Message}");
                success = false;
                return null;
            }
        }

        internal object Decrypt(object value)
        {
            if (value == null)
                return null!;
            return Decrypt(value as string);
        }
    }
}
