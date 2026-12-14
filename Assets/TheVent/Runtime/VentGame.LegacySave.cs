#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
#endif

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void ImportLegacySave()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            const string migrationKey = SaveKey + "importedLegacySave";
            const int migrationVersion = 2;
#if UNITY_EDITOR_WIN
            const string source = @"Software\Unity\UnityEditor\The Vent\The Vent";
#else
            const string source = @"Software\The Vent\The Vent";
#endif
            if (PlayerPrefs.GetInt(migrationKey) >= migrationVersion) return;
            var currentUser = new IntPtr(unchecked((int)0x80000001));
            const int queryValues = 1, keyMissing = 2;
            int status = RegOpenKeyExW(currentUser, source, 0, queryValues, out IntPtr oldPrefs);
            if (status == 0)
            {
                try { status = CopyLegacyPreferences(oldPrefs); }
                finally { RegCloseKey(oldPrefs); }
            }
            if (status != 0 && status != keyMissing)
            {
                Debug.LogWarning("Could not import progress from the previous Windows title.");
                return;
            }
            PlayerPrefs.SetInt(migrationKey, migrationVersion);
            PlayerPrefs.Save();
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static int CopyLegacyPreferences(IntPtr oldPrefs)
        {
            const int moreData = 234, noMoreItems = 259;
            const int binary = 3, dword = 4;
            var name = new StringBuilder(256);
            var data = new byte[1024];
            for (int index = 0; ; index++)
            {
                name.Clear();
                int nameLength = name.Capacity, dataLength = data.Length;
                int status = RegEnumValueW(oldPrefs, index, name, ref nameLength, IntPtr.Zero, out int kind, data, ref dataLength);
                if (status == noMoreItems) return 0;
                if (status == moreData) continue;
                if (status != 0) return status;

                // Unity appends a hash to pref names and can store float prefs as eight-byte numbers.
                string storedName = name.ToString();
                if (!storedName.StartsWith(SaveKey, StringComparison.Ordinal)) continue;
                int hash = storedName.LastIndexOf("_h", StringComparison.Ordinal);
                if (hash <= SaveKey.Length) continue;
                string key = storedName.Substring(0, hash);
                if (PlayerPrefs.HasKey(key)) continue;

                string suffix = key.Substring(SaveKey.Length);
                if (suffix is "voiceLevel" or "captions" or "captionSize") continue;
                if (kind == dword)
                {
                    bool isFloat = suffix is "minutes" or "sensitivity" or "volume" or "scares" or
                        "ambienceLevel" or "effectsLevel" or "fieldOfView" or "headMotion" or "signalEffects";
                    if (isFloat && dataLength == sizeof(double))
                        PlayerPrefs.SetFloat(key, (float)BitConverter.ToDouble(data, 0));
                    else if (isFloat && dataLength == sizeof(float))
                        PlayerPrefs.SetFloat(key, BitConverter.ToSingle(data, 0));
                    else if (!isFloat && dataLength == sizeof(int))
                        PlayerPrefs.SetInt(key, BitConverter.ToInt32(data, 0));
                }
                else if (kind == binary && suffix == "endingRuns")
                    PlayerPrefs.SetString(key, Encoding.UTF8.GetString(data, 0, dataLength).TrimEnd('\0'));
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegOpenKeyExW(IntPtr key, string subkey, int options, int access, out IntPtr result);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegEnumValueW(IntPtr key, int index, StringBuilder name, ref int nameLength,
            IntPtr reserved, out int type, [Out] byte[] data, ref int dataLength);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern int RegCloseKey(IntPtr key);
#endif
    }
}
