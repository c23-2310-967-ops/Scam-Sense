using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// "Choose a photo" for the profile picture. Unity has no file picker at runtime, so:
///   - Editor: EditorUtility.OpenFilePanelWithFilters.
///   - Windows build: the standard Windows Open dialog (comdlg32 GetOpenFileNameW), no package needed.
///   - Anything else (Android, WebGL...): not supported yet; <see cref="IsSupported"/> is false and the button is hidden.
///     Android would need a gallery plugin such as NativeGallery (yasirkula, MIT).
/// The dialog is modal: the game waits until the player picks a file or cancels.
/// </summary>
public static class NativeFilePicker
{
    public static bool IsSupported =>
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
        true;
#else
        false;
#endif

    /// <summary>Asks for a JPG or PNG file. Returns its full path, or null when cancelled or unsupported.</summary>
    public static string PickImage(string title = "Choose a profile picture")
    {
#if UNITY_EDITOR
        string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters(title, "", new[] { "Images", "jpg,jpeg,png" });
        return string.IsNullOrEmpty(path) ? null : path;
#elif UNITY_STANDALONE_WIN
        return Win32Pick(title);
#else
        return null;
#endif
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OpenFileName
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public string lpstrFilter;
        public string lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public IntPtr lpstrFile;
        public int nMaxFile;
        public string lpstrFileTitle;
        public int nMaxFileTitle;
        public string lpstrInitialDir;
        public string lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string lpstrDefExt;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public string lpTemplateName;
        public IntPtr pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetOpenFileNameW(ref OpenFileName ofn);

    [DllImport("user32.dll")]
    static extern IntPtr GetActiveWindow();

    const int OFN_NOCHANGEDIR = 0x00000008, OFN_PATHMUSTEXIST = 0x00000800, OFN_FILEMUSTEXIST = 0x00001000,
              OFN_EXPLORER = 0x00080000, OFN_DONTADDTORECENT = 0x02000000;
    const int MaxPath = 4096;

    static string Win32Pick(string title)
    {
        IntPtr buffer = Marshal.AllocHGlobal(MaxPath * 2);
        try
        {
            Marshal.Copy(new byte[MaxPath * 2], 0, buffer, MaxPath * 2);   // empty string = no file preselected
            var ofn = new OpenFileName
            {
                lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                hwndOwner = GetActiveWindow(),
                lpstrFilter = "Pictures (*.jpg, *.jpeg, *.png)\0*.jpg;*.jpeg;*.png\0\0",
                nFilterIndex = 1,
                lpstrFile = buffer,
                nMaxFile = MaxPath,
                lpstrInitialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                lpstrTitle = title,
                Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR | OFN_DONTADDTORECENT,
            };
            if (!GetOpenFileNameW(ref ofn)) return null;   // cancelled (or the dialog failed)
            string path = Marshal.PtrToStringUni(buffer);
            return string.IsNullOrEmpty(path) ? null : path;
        }
        catch (Exception e)
        {
            Debug.LogWarning("NativeFilePicker: the Open dialog failed. " + e.Message);
            return null;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
#endif
}
