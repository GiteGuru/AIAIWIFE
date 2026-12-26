using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class Launcher
{
    private const uint Infinite = 0xFFFFFFFF;

    [STAThread]
    private static int Main(string[] args)
    {
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        string player = Path.Combine(folder, "AIAIWIFE.Player.exe");
        try
        {
            var command = new StringBuilder(Quote(player));
            foreach (string argument in args)
                command.Append(' ').Append(Quote(argument));

            var startup = new StartupInfo
            {
                Size = Marshal.SizeOf(typeof(StartupInfo)),
                Flags = 1,
                Show = 0
            };
            ProcessInfo launched;
            if (!CreateProcess(player, command, IntPtr.Zero, IntPtr.Zero, false,
                0, IntPtr.Zero, folder, ref startup, out launched))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            CloseHandle(launched.Thread);
            try
            {
                WaitForSingleObject(launched.Process, Infinite);
                uint exitCode;
                return GetExitCodeProcess(launched.Process, out exitCode) ? unchecked((int)exitCode) : 1;
            }
            finally
            {
                CloseHandle(launched.Process);
            }
        }
        catch (Exception exception)
        {
            MessageBox(IntPtr.Zero, "AIAIWIFE could not start: " + exception.Message, "AIAIWIFE", 0x10);
            return 1;
        }
    }

    private static string Quote(string argument)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char character in argument)
        {
            if (character == '\\')
            {
                slashes++;
                continue;
            }
            result.Append('\\', character == '"' ? slashes * 2 + 1 : slashes).Append(character);
            slashes = 0;
        }
        return result.Append('\\', slashes * 2).Append('"').ToString();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public int X, Y, Width, Height, XChars, YChars, Fill, Flags;
        public short Show, ReservedCount;
        public IntPtr Reserved2, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public IntPtr Process, Thread;
        public uint Id, ThreadId;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string app, StringBuilder command, IntPtr processAttributes,
        IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string directory,
        ref StartupInfo startup, out ProcessInfo result);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll")]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr window, string content, string title, uint flags);
}
