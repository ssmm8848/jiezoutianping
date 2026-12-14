using System;
using System.Runtime.InteropServices;

internal static class WorkshopFilePicker
{
    internal static bool CanOpen
    {
        get
        {
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
            return true;
#else
            return false;
#endif
        }
    }

    internal static string OpenAudio()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorUtility.OpenFilePanelWithFilters("导入歌曲", "", new[] { "音频", "mp3,ogg,wav" });
#elif UNITY_STANDALONE_WIN
        const int capacity = 32768;
        IntPtr buffer = Marshal.AllocHGlobal(capacity * sizeof(char));
        IntPtr filter = Marshal.StringToHGlobalUni("Audio files\0*.mp3;*.ogg;*.wav\0\0");
        try
        {
            Marshal.WriteInt16(buffer, 0);
            var dialog = new OpenFileDialog
            {
                size = Marshal.SizeOf<OpenFileDialog>(),
                owner = GetActiveWindow(),
                filter = filter,
                filterIndex = 1,
                file = buffer,
                maxFile = capacity,
                title = "导入歌曲",
                // Explorer, file must exist, keep the working directory.
                flags = 0x80000 | 0x1000 | 0x8
            };
            return GetOpenFileNameW(ref dialog) ? Marshal.PtrToStringUni(buffer) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(filter);
            Marshal.FreeHGlobal(buffer);
        }
#else
        return null;
#endif
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileDialog
    {
        public int size;
        public IntPtr owner, instance, filter, customFilter;
        public int maxCustomFilter, filterIndex;
        public IntPtr file;
        public int maxFile;
        public IntPtr fileTitle;
        public int maxFileTitle;
        public IntPtr initialDirectory;
        [MarshalAs(UnmanagedType.LPWStr)] public string title;
        public int flags;
        public short fileOffset, extensionOffset;
        public IntPtr defaultExtension, customData, hook, templateName, reserved;
        public int reservedFlags, extendedFlags;
    }

    [DllImport("comdlg32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileNameW(ref OpenFileDialog dialog);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetActiveWindow();
#endif
}
