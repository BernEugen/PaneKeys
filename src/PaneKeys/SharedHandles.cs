using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PaneKeys;

/// <summary>
/// Named kernel objects that a copy running as administrator and a normal copy can both open.
/// With default security, an object made by the administrator copy denies the normal copy, so a
/// second launch could neither detect the first one nor ask it to show its window.
/// </summary>
internal static class SharedHandles
{
    // Full access for signed-in users, SYSTEM, and Administrators, with a low integrity label so a
    // medium-integrity process can still signal an object made at high integrity.
    private const string Sddl = "D:(A;;GA;;;AU)(A;;GA;;;SY)(A;;GA;;;BA)S:(ML;;NW;;;LW)";

    public static Mutex CreateMutex(string name)
    {
        IntPtr raw = WithSecurity(attributes => CreateMutexW(ref attributes, false, name));
        var mutex = new Mutex();
        Replace(mutex, raw);
        return mutex;
    }

    public static EventWaitHandle CreateEvent(string name)
    {
        IntPtr raw = WithSecurity(attributes => CreateEventW(ref attributes, false, false, name));
        var handle = new EventWaitHandle(false, EventResetMode.AutoReset);
        Replace(handle, raw);
        return handle;
    }

    private static void Replace(WaitHandle target, IntPtr raw)
    {
        SafeWaitHandle previous = target.SafeWaitHandle;
        target.SafeWaitHandle = new SafeWaitHandle(raw, ownsHandle: true);
        previous.Dispose();
    }

    private static IntPtr WithSecurity(Func<SecurityAttributes, IntPtr> create)
    {
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(Sddl, 1, out IntPtr descriptor, IntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        try
        {
            var attributes = new SecurityAttributes
            {
                nLength = Marshal.SizeOf<SecurityAttributes>(),
                lpSecurityDescriptor = descriptor,
                bInheritHandle = false
            };

            IntPtr handle = create(attributes);
            if (handle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return handle;
        }
        finally
        {
            LocalFree(descriptor);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bInheritHandle;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateMutexW(ref SecurityAttributes attributes, bool initialOwner, string name);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateEventW(ref SecurityAttributes attributes, bool manualReset, bool initialState, string name);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string sddl,
        int revision,
        out IntPtr descriptor,
        IntPtr size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
