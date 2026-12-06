using System.ComponentModel;
using System.Runtime.InteropServices;
using TechBox.Models.Files;

namespace TechBox.Statics
{
    /// <summary>Open files on a server (same data as Computer Management > Shared Folders > Open Files). Requires admin rights on the server.</summary>
    public static class NetFileApi
    {
        private const int MaxPreferredLength = -1;
        private const int ErrorMoreData = 234;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfo3
        {
            public int Id;
            public int Permissions;
            public int NumLocks;
            public string PathName;
            public string UserName;
        }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetFileEnum(string serverName, string? basePath, string? userName, int level,
            out IntPtr buffer, int prefMaxLen, out int entriesRead, out int totalEntries, ref IntPtr resumeHandle);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetFileClose(string serverName, int fileId);

        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr buffer);

        public static List<OpenedFile> GetOpenedFiles(string server)
        {
            List<OpenedFile> files = new List<OpenedFile>();
            IntPtr resume = IntPtr.Zero;
            int status;
            do
            {
                status = NetFileEnum(server, null, null, 3, out IntPtr buffer, MaxPreferredLength, out int read, out int _, ref resume);
                if (status != 0 && status != ErrorMoreData)
                    throw new Win32Exception(status);
                try
                {
                    int size = Marshal.SizeOf<FileInfo3>();
                    for (int i = 0; i < read; i++)
                    {
                        FileInfo3 info = Marshal.PtrToStructure<FileInfo3>(buffer + i * size);
                        files.Add(new OpenedFile
                        {
                            Id = info.Id,
                            Path = info.PathName,
                            User = info.UserName,
                            Locks = info.NumLocks,
                            Mode = (info.Permissions & 0x2) != 0 ? "Write" : "Read"
                        });
                    }
                }
                finally
                {
                    if (buffer != IntPtr.Zero)
                        NetApiBufferFree(buffer);
                }
            } while (status == ErrorMoreData);
            return files;
        }

        public static void CloseFile(string server, int fileId)
        {
            int status = NetFileClose(server, fileId);
            if (status != 0)
                throw new Win32Exception(status);
        }
    }
}
