using Microsoft.Win32.SafeHandles;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace FileConverter.ConversionJobs;

internal sealed class OutputTransaction : IDisposable
{
    readonly List<SafeFileHandle> handles = new();
    bool committed;
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        IntPtr security, FileMode mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle file, int kind, ref int value, int length);

    public void Move(string source, string target)
    {
        var handle = CreateFileW(source, 0x10000, FileShare.Read | FileShare.Delete,
            IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
        if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        handles.Add(handle);
        File.Move(source, target);
    }

    public void Commit() => committed = true;
    public void Dispose()
    {
        foreach (var handle in handles)
        {
            int delete = 1;
            if (!committed && !SetFileInformationByHandle(handle, 4, ref delete, sizeof(int)))
                Diagnostics.Debug.Log("Output rollback error " + Marshal.GetLastWin32Error());
            handle.Dispose();
        }
    }
}
