using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Xyron.Core;

namespace Xyron.Modules
{
    /// <summary>Rules for the file finder: which files belong to the user and may go to the Recycle Bin from here.</summary>
    public static class UserFiles
    {
        /// <summary>File types in the order of the selection box; the first entry means "all".</summary>
        public static readonly string[][] Types =
        {
            new string[0],
            new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".m4v", ".ts", ".mpg", ".mpeg" },
            new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".tif", ".tiff", ".raw", ".cr2", ".nef", ".arw", ".dng", ".psd" },
            new[] { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".wma", ".opus" },
            new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".txt", ".csv", ".epub" },
            new[] { ".zip", ".rar", ".7z", ".tar", ".gz", ".xz", ".iso", ".img", ".cab" },
            new[] { ".exe", ".msi", ".msix", ".appx", ".msixbundle", ".appxbundle" }
        };

        public static bool IsType(string path, int type)
        {
            return type <= 0 || type >= Types.Length || Types[type].Contains(Path.GetExtension(path).ToLowerInvariant());
        }

        // Folders that hold programs, games or Windows itself. A file there may be needed although it looks useless.
        private static readonly string[] SystemTop = { "windows", "windows.old", "program files", "program files (x86)", "programdata", "$recycle.bin", "system volume information", "recovery", "perflogs", "$winreagent", "boot", "efi", "msocache" };
        private static readonly string[] SystemPart = { "appdata", "windowsapps", "steamapps", "xboxgames", "epic games", "riot games", "ubisoft game launcher", "ea games", "origin games", ".git", "node_modules" };
        private static readonly string[] SystemType = { ".sys", ".dll", ".drv", ".ocx", ".mui" };

        /// <summary>Only ordinary files in ordinary folders. Everything else is shown but cannot be removed here.</summary>
        public static bool IsRemovable(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 4 || path[1] != ':' || path[2] != '\\' || path.Length >= 260) return false;
            if (path.IndexOf('/') >= 0 || path.Contains("..")) return false;
            var parts = path.Substring(3).ToLowerInvariant().Split('\\');
            if (parts.Length < 2 || parts.Any(p => p.Length == 0)) return false; // files directly on a drive: pagefile.sys, hiberfil.sys, ...
            if (SystemTop.Contains(parts[0]) || parts.Take(parts.Length - 1).Any(SystemPart.Contains)) return false;
            return !SystemType.Contains(Path.GetExtension(path).ToLowerInvariant());
        }

        /// <summary>Files below a folder. Links are never followed and cloud files that are not on this disk are not touched.</summary>
        public static IEnumerable<FileInfo> Walk(string root, Func<bool> cancelled)
        {
            const FileAttributes notHere = FileAttributes.ReparsePoint | FileAttributes.Offline | (FileAttributes)0x00440000; // recall on open, recall on data access
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0 && !cancelled())
            {
                FileSystemInfo[] entries;
                try { entries = new DirectoryInfo(stack.Pop()).GetFileSystemInfos(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { continue; }
                foreach (var e in entries)
                {
                    if ((e.Attributes & notHere) != 0) continue;
                    var f = e as FileInfo;
                    if (f == null) stack.Push(e.FullName); else yield return f;
                }
            }
        }

        /// <summary>The user's real Downloads folder, also when it was moved.</summary>
        public static string Downloads(Sys s, string profile)
        {
            string p = s.Reg.Text(Hive.HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", "{374DE290-123F-4565-9164-39C4925E467B}");
            string normal = Path.Combine(profile, "Downloads");
            if (string.IsNullOrWhiteSpace(p)) return normal;
            int at = p.IndexOf("%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
            if (at >= 0) p = p.Substring(0, at) + profile + p.Substring(at + "%USERPROFILE%".Length);
            return p.IndexOf('%') < 0 && Directory.Exists(p) ? p : normal;
        }
    }

    /// <summary>Lists the biggest files below a folder. It never deletes anything.</summary>
    public static class LargeFiles
    {
        public static List<FileInfo> Find(string root, long minBytes, int type, int max, Func<bool> cancelled)
        {
            // Only the biggest ones are kept while searching, so a drive with millions of files does not fill the memory.
            var found = new List<FileInfo>();
            foreach (var f in UserFiles.Walk(root, cancelled))
            {
                if (f.Length < minBytes || !UserFiles.IsType(f.Name, type)) continue;
                found.Add(f);
                if (found.Count >= max * 10) found = found.OrderByDescending(x => x.Length).Take(max).ToList();
            }
            return found.OrderByDescending(x => x.Length).Take(max).ToList();
        }
    }

    public sealed class DuplicateGroup { public long Size; public List<string> Paths = new List<string>(); }

    /// <summary>Files with exactly the same content: same size first, then the first 64 KB, then the whole file (SHA-256).</summary>
    public static class Duplicates
    {
        public static List<DuplicateGroup> Find(string root, long minBytes, int type, int maxGroups, Func<bool> cancelled)
        {
            var r = new List<DuplicateGroup>();
            var sameSize = UserFiles.Walk(root, cancelled)
                .Where(f => f.Length >= Math.Max(1, minBytes) && UserFiles.IsType(f.Name, type) && UserFiles.IsRemovable(f.FullName))
                .GroupBy(f => f.Length, f => f.FullName).Where(g => g.Count() > 1).OrderByDescending(g => g.Key).ToList();
            foreach (var g in sameSize)
            {
                foreach (var start in g.GroupBy(p => Hash(p, 65536, cancelled)).Where(x => x.Key != null && x.Count() > 1))
                    foreach (var whole in start.GroupBy(p => g.Key <= 65536 ? start.Key : Hash(p, long.MaxValue, cancelled)).Where(x => x.Key != null && x.Count() > 1))
                    {
                        // Two names of one file (hard links) use the space only once.
                        var paths = whole.GroupBy(FileId).Select(x => x.First()).OrderBy(p => p.Length).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
                        if (paths.Count > 1) r.Add(new DuplicateGroup { Size = g.Key, Paths = paths });
                    }
                if (cancelled() || r.Count >= maxGroups) break;
            }
            return r.OrderByDescending(d => d.Size * (d.Paths.Count - 1)).ToList();
        }

        /// <summary>Checked again right before a copy is removed.</summary>
        public static bool AreSame(string a, string b)
        {
            if (a.Equals(b, StringComparison.OrdinalIgnoreCase) || !File.Exists(a) || !File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length || FileId(a) == FileId(b)) return false;
            string h = Hash(a, long.MaxValue, () => false);
            return h != null && h == Hash(b, long.MaxValue, () => false);
        }

        private static string Hash(string path, long bytes, Func<bool> cancelled)
        {
            try
            {
                using (var sha = SHA256.Create())
                using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan))
                {
                    var buf = new byte[1 << 16];
                    long left = bytes;
                    int n;
                    while (left > 0 && (n = s.Read(buf, 0, (int)Math.Min(buf.Length, left))) > 0)
                    {
                        if (cancelled()) return null;
                        sha.TransformBlock(buf, 0, n, null, 0);
                        left -= n;
                    }
                    sha.TransformFinalBlock(buf, 0, 0);
                    return Convert.ToBase64String(sha.Hash);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
        }

        /// <summary>Volume and file number; the path itself when Windows does not tell.</summary>
        private static string FileId(string path)
        {
            using (var h = FileCheck.Open(path))
            {
                FileCheck.FILE_INFO i;
                return h.IsInvalid || !FileCheck.GetFileInformationByHandle(h, out i) ? path.ToLowerInvariant() : i.Volume + ":" + i.IndexHigh + ":" + i.IndexLow;
            }
        }
    }

    /// <summary>Read-only questions about a file, asked without following a link at its end.</summary>
    internal static class FileCheck
    {
        public static Microsoft.Win32.SafeHandles.SafeFileHandle Open(string path)
        {
            return CreateFile(@"\\?\" + path, 0x80, 7, IntPtr.Zero, 3, 0x00200000 | 0x02000000, IntPtr.Zero); // read attributes only
        }

        /// <summary>True when the file really is where its path says, so no folder on the way is a link.</summary>
        public static bool IsDirect(string path)
        {
            using (var h = Open(path))
            {
                if (h.IsInvalid) return false;
                var sb = new StringBuilder(32768);
                uint n = GetFinalPathNameByHandle(h, sb, (uint)sb.Capacity, 0);
                return n > 0 && n < sb.Capacity && sb.ToString().Equals(@"\\?\" + path, StringComparison.OrdinalIgnoreCase);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct FILE_INFO { public uint Attributes; public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written; public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, StringBuilder path, uint size, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, out FILE_INFO info);
    }

    /// <summary>Moves chosen files to the Recycle Bin, from where Windows can bring them back.</summary>
    public sealed class Recycler
    {
        private readonly Sys _sys;
        public Recycler(Sys sys) { _sys = sys; }

        /// <param name="owner">Window that Windows puts its own question in front of.</param>
        public void Move(string path, IntPtr owner = default(IntPtr))
        {
            if (!UserFiles.IsRemovable(path)) throw new SafetyException("Protected folder: " + path);
            if (!File.Exists(path)) throw new FileNotFoundException("File not found: " + path);
            if (new DriveInfo(path.Substring(0, 3)).DriveType != DriveType.Fixed) throw new SafetyException("This drive has no Recycle Bin: " + path.Substring(0, 3));
            if (!FileCheck.IsDirect(path)) throw new IOException("Path goes through a link: " + path);
            if (_sys.DryRun) { _sys.Journal("RECYCLE " + path); return; }
#if !PREVIEW
            int rc = 0;
            bool aborted = false;
            var t = new Thread(() =>
            {
                // Allow undo, no progress window; Windows still asks when a file is too big for the bin and would be deleted for good.
                var op = new SHFILEOPSTRUCT { hwnd = owner, wFunc = 3, pFrom = path + "\0\0", fFlags = 0x0040 | 0x0010 | 0x0004 | 0x0400 | 0x4000 };
                rc = SHFileOperation(ref op);
                aborted = op.fAnyOperationsAborted != 0;
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            t.Join();
            if (rc != 0) throw new IOException("Windows could not move the file (code 0x" + rc.ToString("X") + "): " + path);
            if (aborted || File.Exists(path)) throw new IOException("The file was not moved: " + path);
#endif
        }

#if !PREVIEW
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
            [MarshalAs(UnmanagedType.LPWStr)] public string pTo;
            public ushort fFlags;
            public int fAnyOperationsAborted;
            public IntPtr hNameMappings;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpszProgressTitle;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
#endif
    }
}
