using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using Microsoft.Win32;

namespace HardMail
{
    // System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform() check platform

    // Microsoft.Extensions.Configuration - for cross platform config

    public class Kitty
    {
        internal string name = string.Empty;
        internal string email = string.Empty;
        internal string password = string.Empty;
    }

    public class Reggy
    {
        private static string _username = null;

        internal static RegistryKey get()
        {
            if (_username == null)
                _username = Username();

            RegistryKey baseKey = Registry.CurrentUser.CreateSubKey("Software");
            RegistryKey pazzKey = baseKey.CreateSubKey("HardMailAI");
            RegistryKey userKey = pazzKey.CreateSubKey(_username);
            return userKey;
        }

        internal static string Username()
        {
            var user = Environment.UserName;
            if (string.IsNullOrEmpty(user))
            {
                string winid = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
                if (winid.Contains('\\'))
                {
                    string[] bits = winid.Split('\\');
                    user = bits[1];
                }
            }
            if (string.IsNullOrEmpty(user))
                return "Unknown";
            return user;
        }

        internal static void DebugRegistryValues()
        {
            using (RegistryKey key = get())
            {
                if (key != null)
                {
                    foreach (string valueName in key.GetValueNames())
                    {
                        object value = key.GetValue(valueName);
                        string valueType = value?.GetType().Name ?? "null";

                        // Debug.WriteLine($"{valueName}, Type: {valueType}, Value: {value?.ToString() ?? "null"}");
                        Debug.WriteLine($"{valueName} = {value?.ToString() ?? "null"}");
                    }
                }
                else
                {
                    Debug.WriteLine("Registry key not found.");
                }
            }
        }

        internal static bool GetBoolValue(string field, bool defaul = false)
        {
            RegistryKey regkey = get();
            var value = regkey.GetValue(field, 0);
            if (value == null)
                return defaul;
            return Int32.Parse(value.ToString()) == 1;
        }

        internal static double GetDoubleValue(string field)
        {
            RegistryKey regkey = get();
            var value = regkey.GetValue(field, 0);
            if (value == null)
                return 0;
            return Double.Parse(value.ToString());
        }

        internal static string GetStringValue(string field)
        {
            RegistryKey regkey = get();
            var value = regkey.GetValue(field, null);
            if (value != null)
                return value.ToString();
            return null;
        }

        internal static string GetEmails()
        {
            RegistryKey regkey = get();
            var value = regkey.GetValue("emails", null);
            if (value == null)
                return null;
            if (string.IsNullOrEmpty(value.ToString()))
                return string.Empty;

            // TODO remove this later oct 3
            var ordered = string.Join(",", value.ToString().Split(',').Select(x => x.Trim()).OrderBy(x => x));
            return ordered;
        }

        internal static void SetValue(string field, string value)
        {
            RegistryKey regkey = get();
            regkey.SetValue(field, value);
            ConfigurationManager.AppSettings[field] = value; // ConfigurationManager is good for settings created by the user, not distributed with the program
        }

        internal static void SaveEmails(string value)
        {
            if (value == null)
                value = string.Empty;
            value = string.Join(",", value.ToLower().Split(',').Select(x => x.Trim()).OrderBy(x => x));
            RegistryKey regkey = get();
            regkey.SetValue("emails", value);

            ConfigurationManager.AppSettings["emails"] = value;
        }

        internal static void AddEmail(string value)
        {
            RegistryKey regkey = get();
            var emails = GetEmails();
            if (string.IsNullOrEmpty(emails))
                regkey.SetValue("emails", value);
            else
                regkey.SetValue("emails", emails += "," + value);
        }

        internal static void RemoveEmail(string email)
        {
#if WINDOWS
            // Windows registry code
            // doesn't this require different compile
#else
    // Linux alternative code
#endif
            if (string.IsNullOrEmpty(email))
                return;
            email = EmailUtil.Strip(email.ToLower().Trim());

            RegistryKey regkey = get();
            Delete(regkey, $"{email}.private");
            Delete(regkey, $"{email}.public");
            Delete(regkey, $"{email}.encryp");

            // TODO change so they all start with email
            Delete(regkey, $"{email}.imap");
            Delete(regkey, $"{email}.password");
            Delete(regkey, $"{email}.read");

            string emails = regkey.GetValue("emails", string.Empty).ToString().ToLower();

            var found = emails.IndexOf(email);
            if (found == -1)
                return;
            if (emails.Equals(email))
            {
                regkey.SetValue("emails", string.Empty);
                return;
            }

            var tokens = emails.Split(',');
            emails = string.Empty;
            for (int i = 0; i < tokens.Length; i++)
            {
                var tmp = tokens[i].Trim();
                if (tmp.Equals(email))
                    continue;
                if (string.IsNullOrEmpty(emails))
                    emails = tmp;
                else
                    emails = $"{emails},{tmp}";
            }
            regkey.SetValue("emails", emails);
        }

        internal static void SetValue(string field, bool value)
        {
            RegistryKey regkey = get();
            regkey.SetValue(field, value ? "1" : "0");
            ConfigurationManager.AppSettings[field] = value ? "1" : "0";
        }

        internal static void SetValue(string field, double value)
        {
            RegistryKey regkey = get();
            regkey.SetValue(field, value);

            ConfigurationManager.AppSettings[field] =  value.ToString();

            // Properties.Settings.Default[field] = value;
            // Properties.Settings.Default.Save();
        }

        internal static object LastRead(string address)
        {
            return GetStringValue($"{address}.read");
        }

        internal static void UpdateRead(string address, DateTime lastCheckTimestamp)
        {
            DateTimeOffset dto = new DateTimeOffset(lastCheckTimestamp);
            SetValue($"{address}.read", dto.ToUnixTimeSeconds().ToString());
        }

        internal static void SaveSizeLocation(int w, int h, int x, int y)
        {
            RegistryKey regkey = get();
            regkey.SetValue("w", w);
            regkey.SetValue("h", h);
            regkey.SetValue("x", x);
            regkey.SetValue("y", y);

            /*
            strings only
            ConfigurationManager.AppSettings["y", y.ToString());
            string value = ConfigurationManager.AppSettings["y"];
             */
//sep2            Properties.Settings.Default.w = w;
//sep2            Properties.Settings.Default.h = h;
//sep2            Properties.Settings.Default.x = x;
//sep2            Properties.Settings.Default.y = y;
//sep2            Properties.Settings.Default.Save();
        }

        internal static void GetSizeLocation(out int w, out int h, out int x, out int y)
        {
            RegistryKey regkey = get();
            w = (int)regkey.GetValue("w", 0);
            h = (int)regkey.GetValue("h", 0);
            x = (int)regkey.GetValue("x", 0);
            y = (int)regkey.GetValue("y", 0);
        }

        internal static void SaveSize(string what, int w, int h)
        {
            RegistryKey regkey = get();
            regkey.SetValue($"{what}.w", w);
            regkey.SetValue($"{what}.h", h);
            //Properties.Settings.Default[$"{what}.w"] = w;
            //Properties.Settings.Default[$"{what}.h"] = h;
            //Properties.Settings.Default.Save();
        }

        internal static void GetSize(string what, out int w, out int h)
        {
            RegistryKey regkey = get();
            w = (int)regkey.GetValue($"{what}.w", 0);
            h = (int)regkey.GetValue($"{what}.h", 0);
        }

        internal static void Move(RegistryKey regkey, string badkey, string goodkey)
        {
            var obj = regkey.GetValue(badkey, null);
            if (obj == null)
            {
                Logger.Instance.Info($"no {badkey} to move");
                return;
            }
            Logger.Instance.Info($"set {goodkey} to {obj}");
            regkey.SetValue(goodkey, obj);

            Logger.Instance.Info($"remove up {badkey}");
            Delete(regkey, badkey);
        }

        internal static void Delete(RegistryKey regkey, string value)
        {
            try
            {
                regkey.DeleteValue(value);
            }
            catch(Exception ex)
            {
                Logger.Instance.Error($"Failed to delete {value}");
            }
        }

        internal static void Delete(string value)
        {
            RegistryKey regkey = get();
            try
            {
                regkey.DeleteValue(value);
            }
            catch(Exception ex)
            {
                // TODO why does this happen?
                // Logger.Err("Failed to delete from registry " + value);
            }
        }

        internal static List<Kitty> Kitties()
        {
            string emailsList = string.Empty;
            List<Kitty> kitties = new List<Kitty>();

            var mails = GetEmails();

            if (!string.IsNullOrEmpty(mails))
            {
                var kits = mails.Split(',');
                //Logger.Inf($"found {kits.Length}");
                foreach (var kit in kits)
                {
                    var kitty = new Kitty();
                    kitty.email = kit;
                    kitty.password = PassMan.Get(kitty.email);
                    // object o = GetStringValue("name", kitty.email);
                    string o = GetStringValue($"{kitty.email}.name");
                    if (o != null)
                        kitty.name = o; // .ToString();
                    if (kitties.FirstOrDefault(k => k.email == kit) == null)
                    {
                        if (emailsList.Length > 0)
                            emailsList += ",";
                        emailsList += kitty.email.Trim().ToLower();
                        kitties.Add(kitty);
                    }
                }
            }

            return kitties;
        }

        internal static string GetComposeDefault()
        {
            return Reggy.GetStringValue("compose.default");
        }
    }
}
