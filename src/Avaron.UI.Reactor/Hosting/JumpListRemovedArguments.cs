using System.Runtime.InteropServices;
using System.Text;

namespace Avaron.UI.Reactor.Hosting;

internal static class JumpListRemovedArguments
{
    private static readonly Guid DestinationListClass = new("77f10cf0-3db5-4966-b520-b7c54fd35ed6");

    internal static IReadOnlyList<string> Read(string? appId)
    {
        var list = (IDestinationList)Activator.CreateInstance(Type.GetTypeFromCLSID(DestinationListClass, true)!)!;
        try
        {
            if (!string.IsNullOrEmpty(appId)) list.SetAppId(appId);
            var iid = typeof(IObjectArray).GUID;
            var items = list.GetRemovedDestinations(ref iid);
            try
            {
                var removed = new HashSet<string>(StringComparer.Ordinal);
                var shellLinkId = typeof(IShellLink).GUID;
                var count = items.GetCount();
                for (uint index = 0; index < count; index++)
                {
                    if (items.GetAt(index, ref shellLinkId, out var candidate) < 0 || candidate is not IShellLink link)
                        continue;
                    try
                    {
                        var path = new StringBuilder(32768);
                        link.GetPath(path, path.Capacity, 0, 0);
                        if (!string.Equals(path.ToString(), Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
                            continue;
                        var arguments = new StringBuilder(32768);
                        link.GetArguments(arguments, arguments.Capacity);
                        removed.Add(arguments.ToString());
                    }
                    finally { Marshal.ReleaseComObject(link); }
                }
                return removed.ToArray();
            }
            finally { Marshal.ReleaseComObject(items); }
        }
        finally { Marshal.ReleaseComObject(list); }
    }

    [ComImport, Guid("6332debf-87b5-4670-90c0-5e57b408a49e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDestinationList
    {
        void SetAppId([MarshalAs(UnmanagedType.LPWStr)] string appId);
        void BeginList();
        void AppendCategory();
        void AppendKnownCategory();
        void AddUserTasks();
        void CommitList();
        [return: MarshalAs(UnmanagedType.Interface)]
        IObjectArray GetRemovedDestinations(ref Guid iid);
    }

    [ComImport, Guid("92ca9dcd-5622-4bba-a805-5e9f541bd8c9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IObjectArray
    {
        uint GetCount();
        [PreserveSig]
        int GetAt(uint index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object? item);
    }

    [ComImport, Guid("000214f9-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath([MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int capacity, nint findData, uint flags);
        void GetIdList();
        void SetIdList();
        void GetDescription();
        void SetDescription();
        void GetWorkingDirectory();
        void SetWorkingDirectory();
        void GetArguments([MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int capacity);
    }
}
