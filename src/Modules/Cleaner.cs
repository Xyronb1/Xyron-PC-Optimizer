using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Xyron.Core;

namespace Xyron.Modules
{
    public interface IDeleter
    {
        void File(string path);
        void EmptyDir(string path);
        void RecycleBin();
    }

    /// <summary>Dry-run: only notes what would be deleted.</summary>
    public sealed class JournalDeleter : IDeleter
    {
        private readonly Action<string> _journal;
        public JournalDeleter(Action<string> journal) { _journal = journal; }
        public void File(string path) { _journal("DELETE FILE " + path); }
        public void EmptyDir(string path) { }
        public void RecycleBin() { _journal("EMPTY RECYCLE BIN"); }
    }

#if !PREVIEW || TESTS
    /// <summary>
    /// The app runs elevated but cleans folders that normal programs can write to. A program could swap a folder for a link
    /// to a system folder between the scan and the delete. So the file is opened without following links, Windows is asked where
    /// the opened file really is, and that same handle is deleted only if the place is the expected one.
    /// </summary>
    public sealed class RealDeleter : IDeleter
    {
        public void File(string path) { Delete(path, false); }
        public void EmptyDir(string path) { Delete(path, true); }

        private static void Delete(string path, bool dir)
        {
            const uint deleteAccess = 0x00010000, attributes = 0x00000180, openReparse = 0x00200000, backup = 0x02000000;
            using (var h = CreateFile(@"\\?\" + path, deleteAccess | attributes, 7, IntPtr.Zero, 3, openReparse | backup, IntPtr.Zero))
            {
                if (h.IsInvalid) throw new IOException(new System.ComponentModel.Win32Exception().Message);
                var sb = new System.Text.StringBuilder(32768);
                uint n = GetFinalPathNameByHandle(h, sb, (uint)sb.Capacity, 0);
                if (n == 0 || n >= sb.Capacity || !sb.ToString().Equals(@"\\?\" + path, StringComparison.OrdinalIgnoreCase)) throw new IOException("Path goes through a link: " + path);

                var info = new BASIC_INFO();
                int size = Marshal.SizeOf(typeof(BASIC_INFO));
                if (!GetFileInformationByHandleEx(h, 0, ref info, size)) throw new IOException(new System.ComponentModel.Win32Exception().Message);
                var a = (FileAttributes)info.Attributes;
                if ((a & FileAttributes.ReparsePoint) != 0 || ((a & FileAttributes.Directory) != 0) != dir) throw new IOException("Unexpected file type: " + path);
                if ((a & FileAttributes.ReadOnly) != 0)
                {
                    a &= ~FileAttributes.ReadOnly;
                    info = new BASIC_INFO { Attributes = (uint)(a == 0 ? FileAttributes.Normal : a) }; // zero times mean "leave as they are"
                    SetFileInformationByHandle(h, 0, ref info, size);
                }
                int yes = 1; // a folder that is not empty is refused by Windows
                if (!SetFileInformationByHandle(h, 4, ref yes, 1)) throw new IOException(new System.ComponentModel.Win32Exception().Message);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BASIC_INFO { public long Created, Accessed, Written, Changed; public uint Attributes; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, System.Text.StringBuilder path, uint size, uint flags);
        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetFileInformationByHandleEx(Microsoft.Win32.SafeHandles.SafeFileHandle h, int cls, ref BASIC_INFO info, int size);
        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, int cls, ref BASIC_INFO info, int size);
        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, int cls, ref int info, int size);

#if TESTS
        public void RecycleBin() { throw new NotSupportedException("Tests must not touch the recycle bin"); }
#else
        public void RecycleBin() { SHEmptyRecycleBin(IntPtr.Zero, null, 0x1 | 0x2 | 0x4); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);
#endif
    }
#endif

    public sealed class CleanRoot
    {
        public string Path;
        public string Pattern = "*";
        public bool Recurse = true;
    }

    public sealed class CleanTarget
    {
        public string Id;
        public Tri Title, Note;
        public bool Default;
        public int MinAgeHours;
        public string[] BlockedBy = new string[0]; // process names; the target is skipped while one of them runs
        public Func<IEnumerable<CleanRoot>> Roots = () => new CleanRoot[0];
        public bool RecycleBin;
    }

    public sealed class CleanResult { public long Bytes; public int Files; public int Skipped; public string Blocked; }

    public sealed class Cleaner
    {
        private readonly string _local, _localLow, _roaming, _windows, _programData;
        private readonly IDeleter _deleter;
        private readonly Func<string, bool> _running;
        private readonly Func<DateTime> _now;
        public readonly List<CleanTarget> Targets;

        public Cleaner(string profile, string windows, string programData, IDeleter deleter, Func<string, bool> running, Func<DateTime> utcNow)
        {
            _local = Path.Combine(profile, @"AppData\Local");
            _localLow = Path.Combine(profile, @"AppData\LocalLow");
            _roaming = Path.Combine(profile, @"AppData\Roaming");
            _windows = windows;
            _programData = programData;
            _deleter = deleter;
            _running = running;
            _now = utcNow;
            Targets = Create();
        }

        private static CleanRoot R(string path, string pattern = "*", bool recurse = true) { return new CleanRoot { Path = path, Pattern = pattern, Recurse = recurse }; }

        private List<CleanTarget> Create()
        {
            Func<string, string, string, CleanTarget> chromium = (id, name, dir) => new CleanTarget
            {
                Id = id, Default = false, BlockedBy = new[] { id },
                Title = new Tri(name + " önbelleği", name + " cache", "Кэш " + name),
                Note = new Tri("Parola, geçmiş ve çerezlere dokunmaz. Siteler ilk açılışta biraz yavaşlar.", "Passwords, history and cookies are not touched. Sites load a little slower the first time.", "Пароли, история и cookie не затрагиваются. Первый раз сайты откроются чуть медленнее."),
                Roots = () => Dirs(Path.Combine(_local, dir)).SelectMany(p => new[] { "Cache", "Code Cache", "GPUCache" }.Select(c => R(Path.Combine(p, c))))
            };

            return new List<CleanTarget>
            {
                new CleanTarget
                {
                    Id = "usertemp", Default = true, MinAgeHours = 24,
                    Title = new Tri("Kullanıcı geçici dosyaları", "User temporary files", "Временные файлы пользователя"),
                    Note = new Tri("Son 24 saatte değişen ve açık olan dosyalar atlanır.", "Files changed in the last 24 hours and files in use are skipped.", "Файлы, изменённые за последние 24 часа, и открытые файлы пропускаются."),
                    Roots = () => new[] { R(Path.Combine(_local, "Temp")) }
                },
                new CleanTarget
                {
                    Id = "wintemp", Default = true, MinAgeHours = 24,
                    Title = new Tri("Windows geçici dosyaları", "Windows temporary files", "Временные файлы Windows"),
                    Note = new Tri("Son 24 saatte değişen ve açık olan dosyalar atlanır.", "Files changed in the last 24 hours and files in use are skipped.", "Файлы, изменённые за последние 24 часа, и открытые файлы пропускаются."),
                    Roots = () => new[] { R(Path.Combine(_windows, "Temp")) }
                },
                new CleanTarget
                {
                    Id = "crash", Default = true, MinAgeHours = 24,
                    Title = new Tri("Çökme dökümleri", "Crash dumps", "Дампы сбоев"),
                    Note = new Tri("Mavi ekran veya çökme araştırıyorsan önce onları sakla.", "Keep them if you are still investigating a crash or blue screen.", "Сохраните их, если ещё разбираетесь со сбоем или синим экраном."),
                    Roots = () => new[] { R(Path.Combine(_local, "CrashDumps")), R(Path.Combine(_windows, "Minidump")), R(Path.Combine(_windows, "LiveKernelReports"), "*.dmp"), R(_windows, "MEMORY.DMP", false) }
                },
                new CleanTarget
                {
                    Id = "wer", Default = true, MinAgeHours = 24,
                    Title = new Tri("Hata raporu dosyaları", "Error report files", "Файлы отчётов об ошибках"),
                    Note = new Tri("Microsoft'a gönderilmek üzere saklanan eski raporlar.", "Old reports kept for sending to Microsoft.", "Старые отчёты, сохранённые для отправки в Microsoft."),
                    Roots = () => new[] { "ReportArchive", "ReportQueue", "Temp" }.Select(x => R(Path.Combine(_programData, @"Microsoft\Windows\WER", x)))
                        .Concat(new[] { "ReportArchive", "ReportQueue" }.Select(x => R(Path.Combine(_local, @"Microsoft\Windows\WER", x))))
                },
                new CleanTarget
                {
                    Id = "thumbs", Default = false,
                    Title = new Tri("Küçük resim önbelleği", "Thumbnail cache", "Кэш эскизов"),
                    Note = new Tri("Resim önizlemeleri yeniden oluşturulur. Kullanımda olanlar atlanır.", "Picture previews are created again. Files in use are skipped.", "Эскизы создаются заново. Используемые файлы пропускаются."),
                    Roots = () => new[] { R(Path.Combine(_local, @"Microsoft\Windows\Explorer"), "thumbcache_*.db", false) }
                },
                new CleanTarget
                {
                    Id = "shader", Default = false,
                    Title = new Tri("Ekran kartı gölgelendirici önbelleği", "Graphics shader cache", "Кэш шейдеров видеокарты"),
                    Note = new Tri("Sadece görüntü bozukluğu varsa temizle. Oyunlar ilk açılışta takılır, önbellek yeniden oluşur.", "Clean only if you see graphics glitches. Games stutter at first while the cache is rebuilt.", "Очищайте только при артефактах. Сначала игры будут подтормаживать, пока кэш создаётся заново."),
                    Roots = () => new[] { "D3DSCache", @"NVIDIA\DXCache", @"NVIDIA\GLCache", @"AMD\DxCache", @"AMD\DxcCache", @"AMD\VkCache" }.Select(x => R(Path.Combine(_local, x)))
                        .Concat(new[] { R(Path.Combine(_localLow, @"NVIDIA\PerDriverVersion\DXCache")), R(Path.Combine(_localLow, @"Intel\ShaderCache")) })
                },
                chromium("chrome", "Google Chrome", @"Google\Chrome\User Data"),
                chromium("msedge", "Microsoft Edge", @"Microsoft\Edge\User Data"),
                chromium("brave", "Brave", @"BraveSoftware\Brave-Browser\User Data"),
                chromium("opera", "Opera", "Opera Software"),
                chromium("vivaldi", "Vivaldi", @"Vivaldi\User Data"),
                new CleanTarget
                {
                    Id = "firefox", Default = false, BlockedBy = new[] { "firefox" },
                    Title = new Tri("Firefox önbelleği", "Firefox cache", "Кэш Firefox"),
                    Note = new Tri("Parola, geçmiş ve çerezlere dokunmaz.", "Passwords, history and cookies are not touched.", "Пароли, история и cookie не затрагиваются."),
                    Roots = () => Dirs(Path.Combine(_local, @"Mozilla\Firefox\Profiles")).Select(p => R(Path.Combine(p, "cache2")))
                },
                new CleanTarget
                {
                    Id = "discord", Default = false, BlockedBy = new[] { "discord" },
                    Title = new Tri("Discord önbelleği", "Discord cache", "Кэш Discord"),
                    Note = new Tri("Mesajlara ve oturuma dokunmaz; resimler yeniden indirilir.", "Messages and sign-in are not touched; pictures are downloaded again.", "Сообщения и вход не затрагиваются; картинки загрузятся заново."),
                    Roots = () => new[] { "Cache", "Code Cache", "GPUCache" }.Select(c => R(Path.Combine(_roaming, "discord", c)))
                },
                new CleanTarget
                {
                    Id = "steam", Default = false, BlockedBy = new[] { "steam" },
                    Title = new Tri("Steam web önbelleği", "Steam web cache", "Веб-кэш Steam"),
                    Note = new Tri("Mağaza sayfalarının önbelleği. Oyunlara dokunmaz.", "Cache of the shop pages. Games are not touched.", "Кэш страниц магазина. Игры не затрагиваются."),
                    Roots = () => new[] { "Cache", "Code Cache", "GPUCache" }.SelectMany(c => new[] { R(Path.Combine(_local, @"Steam\htmlcache", c)), R(Path.Combine(_local, @"Steam\htmlcache\Default", c)) })
                },
                new CleanTarget
                {
                    Id = "inetcache", Default = false, MinAgeHours = 24,
                    Title = new Tri("Windows internet önbelleği", "Windows internet cache", "Интернет-кэш Windows"),
                    Note = new Tri("Eski uygulamaların indirdiği sayfa ve resimler.", "Pages and pictures downloaded by older programs.", "Страницы и картинки, загруженные старыми программами."),
                    Roots = () => new[] { R(Path.Combine(_local, @"Microsoft\Windows\INetCache\IE")) }
                },
                new CleanTarget
                {
                    Id = "winlogs", Default = false, MinAgeHours = 24 * 7,
                    Title = new Tri("Eski Windows günlükleri", "Old Windows logs", "Старые журналы Windows"),
                    Note = new Tri("Bir haftadan eski bakım günlükleri. Windows sorunu araştırıyorsan sakla.", "Maintenance logs older than a week. Keep them while looking into a Windows problem.", "Журналы обслуживания старше недели. Сохраните их, если ищете причину сбоя Windows."),
                    Roots = () => new[] { R(Path.Combine(_windows, @"Logs\CBS"), "CbsPersist_*", false), R(Path.Combine(_windows, @"Logs\DISM"), "*.bak", false) }
                },
                new CleanTarget
                {
                    Id = "updates", Default = false, MinAgeHours = 24 * 10, BlockedBy = new[] { "TiWorker", "TrustedInstaller", "wusa" },
                    Title = new Tri("İndirilmiş güncelleme dosyaları", "Downloaded update files", "Загруженные файлы обновлений"),
                    Note = new Tri("10 günden eski Windows Update indirmeleri. Kurulu güncellemeler kalır; gerekirse yeniden iner.", "Windows Update downloads older than 10 days. Installed updates stay; files are downloaded again if needed.", "Загрузки Центра обновления старше 10 дней. Установленные обновления остаются; при необходимости файлы загрузятся снова."),
                    Roots = () => new[] { R(Path.Combine(_windows, @"SoftwareDistribution\Download")) }
                },
                new CleanTarget
                {
                    Id = "recycle", Default = false, RecycleBin = true,
                    Title = new Tri("Geri Dönüşüm Kutusu", "Recycle Bin", "Корзина"),
                    Note = new Tri("Buradaki dosyalar kalıcı olarak silinir ve geri alınamaz.", "The files in it are deleted for good and cannot be brought back.", "Файлы в ней удаляются навсегда, восстановить их нельзя.")
                }
            };
        }

        private static IEnumerable<string> Dirs(string path)
        {
            try { return Directory.Exists(path) ? Directory.GetDirectories(path) : new string[0]; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return new string[0]; }
        }

        /// <summary>Only folders below the known cache locations are accepted; never a drive root or a link.</summary>
        public bool IsSafeRoot(CleanRoot r)
        {
            string p = Path.GetFullPath(r.Path).TrimEnd('\\');
            if (p.Split('\\').Length < 2 || !Directory.Exists(p)) return false;
            if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false;
            if (p.Equals(_windows.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return r.Pattern == "MEMORY.DMP" && !r.Recurse;
            string[] bases = { _local, _localLow, Path.Combine(_windows, "Temp"), Path.Combine(_windows, "Minidump"), Path.Combine(_windows, "LiveKernelReports"), Path.Combine(_programData, @"Microsoft\Windows\WER"),
                Path.Combine(_windows, @"Logs\CBS"), Path.Combine(_windows, @"Logs\DISM"), Path.Combine(_windows, @"SoftwareDistribution\Download"), Path.Combine(_roaming, "discord") };
            return bases.Any(b => p.StartsWith(b.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                || bases.Skip(2).Any(b => p.Equals(b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
        }

        private IEnumerable<FileInfo> Files(CleanRoot root, CleanTarget t, List<string> dirs)
        {
            if (!IsSafeRoot(root)) yield break;
            DateTime limit = _now().AddHours(-t.MinAgeHours);
            var stack = new Stack<string>();
            stack.Push(Path.GetFullPath(root.Path));
            while (stack.Count > 0)
            {
                string dir = stack.Pop();
                FileSystemInfo[] entries;
                try { entries = new DirectoryInfo(dir).GetFileSystemInfos(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { continue; }
                foreach (var e in entries)
                {
                    if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue; // never follow junctions or links
                    if ((e.Attributes & FileAttributes.Directory) != 0)
                    {
                        if (!root.Recurse) continue;
                        stack.Push(e.FullName);
                        if (dirs != null) dirs.Add(e.FullName);
                        continue;
                    }
                    var f = (FileInfo)e;
                    if (root.Pattern != "*" && !Like(f.Name, root.Pattern)) continue;
                    if (t.MinAgeHours > 0 && (f.LastWriteTimeUtc > limit || f.CreationTimeUtc > limit)) continue;
                    yield return f;
                }
            }
        }

        private static bool Like(string name, string pattern)
        {
            int star = pattern.IndexOf('*');
            if (star < 0) return name.Equals(pattern, StringComparison.OrdinalIgnoreCase);
            return name.Length >= pattern.Length - 1 && name.StartsWith(pattern.Substring(0, star), StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(pattern.Substring(star + 1), StringComparison.OrdinalIgnoreCase);
        }

        public CleanResult Scan(CleanTarget t)
        {
            var r = new CleanResult { Blocked = t.BlockedBy.FirstOrDefault(_running) };
            if (t.RecycleBin)
            {
                var q = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
                if (SHQueryRecycleBin(null, ref q) == 0) { r.Bytes = q.i64Size; r.Files = (int)Math.Min(int.MaxValue, q.i64NumItems); }
                return r;
            }
            foreach (var root in t.Roots())
                foreach (var f in Files(root, t, null)) { r.Bytes += f.Length; r.Files++; }
            return r;
        }

        public CleanResult Clean(CleanTarget t)
        {
            var r = new CleanResult { Blocked = t.BlockedBy.FirstOrDefault(_running) };
            if (r.Blocked != null) return r;
            if (t.RecycleBin)
            {
                r = Scan(t);
                if (r.Files > 0) _deleter.RecycleBin();
                return r;
            }
            foreach (var root in t.Roots())
            {
                var dirs = new List<string>();
                foreach (var f in Files(root, t, dirs).ToList())
                {
                    long size = f.Length;
                    try { _deleter.File(f.FullName); r.Bytes += size; r.Files++; }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { r.Skipped++; }
                }
                foreach (var d in dirs.OrderByDescending(x => x.Length))
                {
                    try
                    {
                        if (t.MinAgeHours > 0 && Directory.GetLastWriteTimeUtc(d) > _now().AddHours(-t.MinAgeHours) && Directory.GetCreationTimeUtc(d) > _now().AddHours(-t.MinAgeHours)) continue;
                        if (!Directory.EnumerateFileSystemEntries(d).Any()) _deleter.EmptyDir(d);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
                }
            }
            return r;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
    }
}
