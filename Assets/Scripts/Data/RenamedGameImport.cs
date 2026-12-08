using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// Windows keeps a game's saves under its company and product name. Up to v0.2.0 those were "DefaultCompany" and
/// "Capstone"; the first start under the new name copies the old progress, settings, sign-in and downloaded questions.
/// The old copy is only read, and anything already saved under the new name is kept.
/// </summary>
public static class RenamedGameImport
{
    const string OldCompany = "DefaultCompany", OldProduct = "Capstone", DoneKey = "scamsense_renamed_import";
    const int RegDword = 4, RegBinary = 3;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Run()
    {
        if (Application.productName == OldProduct || PlayerPrefs.HasKey(DoneKey)) return;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            int copied = 0;
            foreach (var v in ReadKey((Application.isEditor ? @"Software\Unity\UnityEditor\" : @"Software\") + OldCompany + @"\" + OldProduct))
                if (Import(v.name, v.type, v.data)) copied++;
            CopyContent();
            if (copied > 0) Debug.Log($"Copied {copied} saved values from the game's old name.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("Could not copy saves from the game's old name; trying again next start. " + e.Message);
            return;
        }
#endif
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();
    }

    static bool Import(string valueName, int type, byte[] data)
    {
        if (!TryDecode(valueName, type, data, out string key, out object value) || PlayerPrefs.HasKey(key)) return false;
        if (value is int i) PlayerPrefs.SetInt(key, i);
        else if (value is float f) PlayerPrefs.SetFloat(key, f);
        else PlayerPrefs.SetString(key, (string)value);
        return true;
    }

    /// <summary>
    /// One of this game's PlayerPrefs as Unity stores it in the registry: "key_h123", with an int as 4 bytes, a float as
    /// an 8-byte double and a string as UTF-8 ending in 0. False for Unity's own values (window size and so on).
    /// </summary>
    public static bool TryDecode(string valueName, int type, byte[] data, out string key, out object value)
    {
        key = Regex.Replace(valueName ?? "", "_h[0-9]+$", "");
        value = null;
        if (!key.StartsWith("scamsense_") && !key.StartsWith("set_")) return false;
        if (type == RegDword && data.Length == 4) value = BitConverter.ToInt32(data, 0);
        else if (type == RegDword && data.Length == 8) value = (float)BitConverter.ToDouble(data, 0);
        else if (type == RegBinary) value = Encoding.UTF8.GetString(data).TrimEnd('\0');
        return value != null;
    }

    /// <summary>The last downloaded questions, so a PC without internet keeps them.</summary>
    static void CopyContent()
    {
        string to = QuestionBankRepository.ContentFolder;
        string from = Path.Combine(Application.persistentDataPath, "..", "..", OldCompany, OldProduct, "content");
        if (!Directory.Exists(from) || Directory.Exists(to)) return;
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));
    const int Read = 0x20019, Ok = 0, NotFound = 2, NoMore = 259;

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegOpenKeyExW(IntPtr key, string path, int options, int access, out IntPtr result);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegQueryInfoKeyW(IntPtr key, IntPtr cls, IntPtr clsLength, IntPtr reserved, IntPtr subKeys, IntPtr maxSubKey, IntPtr maxClass,
                                       out int values, out int maxName, out int maxData, IntPtr security, IntPtr written);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    static extern int RegEnumValueW(IntPtr key, int index, StringBuilder name, ref int nameLength, IntPtr reserved, out int type, byte[] data, ref int dataLength);
    [DllImport("advapi32.dll")]
    static extern int RegCloseKey(IntPtr key);

    static List<(string name, int type, byte[] data)> ReadKey(string path)
    {
        var list = new List<(string, int, byte[])>();
        int code = RegOpenKeyExW(CurrentUser, path, 0, Read, out IntPtr key);
        if (code == NotFound) return list;   // never played under the old name
        if (code != Ok) throw new IOException("Registry error " + code);
        try
        {
            code = RegQueryInfoKeyW(key, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                                    out int count, out int maxName, out int maxData, IntPtr.Zero, IntPtr.Zero);
            if (code != Ok) throw new IOException("Registry error " + code);
            for (int i = 0; i < count; i++)
            {
                int nameLength = maxName + 1, dataLength = maxData;
                var name = new StringBuilder(nameLength);
                var data = new byte[Math.Max(1, maxData)];
                code = RegEnumValueW(key, i, name, ref nameLength, IntPtr.Zero, out int type, data, ref dataLength);
                if (code == NoMore) break;
                if (code != Ok) throw new IOException("Registry error " + code);
                Array.Resize(ref data, dataLength);
                list.Add((name.ToString(), type, data));
            }
        }
        finally { RegCloseKey(key); }
        return list;
    }
#endif
}
