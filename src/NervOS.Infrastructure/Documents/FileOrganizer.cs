using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using NervOS.Application.Ports;
using NervOS.Core.Agents;

namespace NervOS.Infrastructure.Documents;

public sealed partial class LocalDocuments : IFileOrganizer
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder path, uint size, uint flags);

    private const string Invalid = "Choose regular files from one local folder. Avoid shortcuts, synced placeholders and protected files.";
    private const string Conflict = "A file or folder already uses a destination name. Resolve the conflict or select fewer files.";
    private const string Changed = "A file or folder changed. Choose the files again for a fresh preview.";
    private const string Locked = "Close any open files and check that you can change this folder.";
    private const uint OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000, DeleteAccess = 0x10000;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateDirectoryW(string path, IntPtr security);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int kind, byte[] buffer, uint size);

    private readonly record struct Stamp(uint Volume, ulong Index, long Created, long Modified, ulong Size);
    private sealed record Move(string Source, string Target, Stamp File)
    {
        public override string ToString() => "Selected file";
    }

    // Hold ancestor handles without delete sharing. Inspect the opened object, never follow a link.
    private sealed class Handles : IDisposable
    {
        private readonly Dictionary<string, SafeFileHandle> handles = new(StringComparer.Ordinal);
        public SafeFileHandle this[string path] => handles[path];

        public Stamp Open(string path, bool directory, bool moving = false)
        {
            if (!handles.TryGetValue(path, out var handle))
            {
                handle = CreateFileW(path, 0x80u | (moving ? DeleteAccess : 0),
                    directory ? FileShare.ReadWrite : FileShare.Read, IntPtr.Zero, 3,
                    OpenReparsePoint | (directory ? BackupSemantics : 0), IntPtr.Zero);
                handles.Add(path, handle);
            }
            if (handle.IsInvalid || !GetFileInformationByHandle(handle, out var data)) throw new DocumentException(Locked);
            // Reject short aliases that could disguise the selected extension or destination folder.
            var final = new StringBuilder(512);
            var length = GetFinalPathNameByHandleW(handle, final, (uint)final.Capacity, 0);
            if (length == 0 || length >= final.Capacity ||
                !final.ToString().Equals(@"\\?\" + path, StringComparison.OrdinalIgnoreCase))
                throw new DocumentException(Invalid);
            var flags = (FileAttributes)data.Attributes;
            if (data.Identity.Item2 == 0 || flags.HasFlag(FileAttributes.Directory) != directory ||
                (flags & (FileAttributes.Offline | FileAttributes.ReparsePoint)) != 0 ||
                (!directory && (data.Links != 1 || (flags & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly)) != 0)))
                throw new DocumentException(Invalid);
            static long Time(System.Runtime.InteropServices.ComTypes.FILETIME value) =>
                ((long)value.dwHighDateTime << 32) | (uint)value.dwLowDateTime;
            return new(data.Volume, data.Identity.Item2, Time(data.Creation),
                directory ? 0 : Time(data.Write), directory ? 0 : ((ulong)data.SizeHigh << 32) | data.SizeLow);
        }

        public Stamp PinFolder(string folder)
        {
            var current = folder[..3];
            Stamp stamp = default;
            foreach (var part in folder[3..].Split('\\'))
            {
                current = Path.Combine(current, part);
                stamp = Open(current, true);
            }
            return stamp;
        }

        public void Dispose()
        {
            foreach (var handle in handles.Values) handle.Dispose();
        }
    }

    private static bool Exists(string path)
    {
        try { File.GetAttributes(path); return true; }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    private static bool FileError(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    public IFilePlan Prepare(string[] paths)
    {
        try
        {
            if (paths.Length is < 1 or > OrganizerPolicy.Limit || paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length)
                throw new DocumentException("Choose 1 to 25 different files.");
            using var handles = new Handles();
            var moves = new List<Move>();
            var folders = new Dictionary<string, Stamp?>();
            string? root = null;
            foreach (var path in paths)
            {
                if (string.IsNullOrWhiteSpace(path) || path.Any(c => char.IsControl(c) ||
                    char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) ||
                    path.Split('\\').Any(part => part.EndsWith('.') || part.EndsWith(' ')))
                    throw new DocumentException(Invalid);
                var extension = ValidatePath(path);
                var category = OrganizerPolicy.Category(extension) ??
                    throw new DocumentException("Choose documents, spreadsheets, presentations, pictures, audio, videos or archives.");
                var parent = Path.GetDirectoryName(path)!;
                if (parent.Length <= 3 || root != null && parent != root) throw new DocumentException(Invalid);
                root = parent;
                folders[root] = handles.PinFolder(root);
                var folder = Path.Combine(root, category);
                if (Path.GetFileName(root).Equals(category, StringComparison.OrdinalIgnoreCase))
                    throw new DocumentException($"A selected file is already in {category}. Leave it out and try again.");
                var target = Path.Combine(folder, Path.GetFileName(path));
                if (target.Length >= 260) throw new DocumentException("Choose files in a shorter folder path.");
                if (!folders.ContainsKey(folder)) folders[folder] = Exists(folder) ? handles.Open(folder, true) : null;
                if (Exists(target)) throw new DocumentException($"“{Path.GetFileName(path)}” already exists in {category}. Leave it out or rename it before trying again.");
                moves.Add(new(path, target, handles.Open(path, false)));
            }
            return new Plan(root!, moves, folders, false);
        }
        catch (Exception ex) when (FileError(ex)) { throw new DocumentException(Invalid); }
    }

    private static void Rename(SafeFileHandle handle, string target)
    {
        // FILE_RENAME_INFO with ReplaceIfExists false and a null RootDirectory.
        var name = new UnicodeEncoding(false, false, true).GetBytes(target);
        var lengthOffset = 2 * IntPtr.Size;
        var buffer = new byte[lengthOffset + sizeof(int) + name.Length + 2];
        BitConverter.TryWriteBytes(buffer.AsSpan(lengthOffset), name.Length);
        name.CopyTo(buffer, lengthOffset + sizeof(int));
        if (!SetFileInformationByHandle(handle, 3, buffer, (uint)buffer.Length))
            throw new DocumentException(Marshal.GetLastWin32Error() is 80 or 183 ? Conflict : Locked);
    }

    private sealed class Plan(string root, List<Move> moves, Dictionary<string, Stamp?> folders, bool restoring) : IFilePlan
    {
        public bool Restoring => restoring;
        public string Scope => $"{(restoring ? "Return" : "Move")} {moves.Count} {(moves.Count == 1 ? "file" : "files")} in {root}";
        private string Relative(string path) => Path.GetRelativePath(root, path);
        public string Preview => string.Join(Environment.NewLine,
            folders.Where(f => f.Value == null).Select(f => $"Create folder   {Relative(f.Key)}")
                .Concat(moves.Select(m => $"{Relative(m.Source)}   →   {Relative(m.Target)}")));

        public MoveReport Apply(Func<bool> authorized)
        {
            using var handles = new Handles();
            var done = new List<Move>();
            var created = new List<string>();
            var pinned = new Dictionary<string, Stamp?>(folders);
            string? problem = null;
            void Check()
            {
                if (!authorized()) throw new DocumentException("Permission ended. Review the remaining files again.");
            }
            try
            {
                Check();
                if (handles.PinFolder(root) != folders[root]) throw new DocumentException(Changed);
                foreach (var (folder, stamp) in folders)
                {
                    if (folder == root) continue;
                    if (stamp == null ? Exists(folder) : handles.Open(folder, true) != stamp)
                        throw new DocumentException(Changed);
                }
                foreach (var move in moves)
                {
                    if (handles.Open(move.Source, false, true) != move.File) throw new DocumentException(Changed);
                    if (Exists(move.Target)) throw new DocumentException(Conflict);
                }
                foreach (var folder in folders.Where(f => f.Value == null).Select(f => f.Key))
                {
                    Check();
                    if (!CreateDirectoryW(folder, IntPtr.Zero)) throw new DocumentException(Locked);
                    created.Add(Relative(folder));
                    pinned[folder] = handles.Open(folder, true);
                }
                foreach (var move in moves)
                {
                    Check();
                    Rename(handles[move.Source], move.Target);
                    done.Add(move);
                }
            }
            catch (DocumentException ex) { problem = ex.Message; }
            catch (Exception ex) when (FileError(ex)) { problem = Locked; }

            var report = new StringBuilder($"Moved {done.Count} of {moves.Count} in {root}");
            if (problem != null) report.AppendLine().Append(problem);
            if (created.Count > 0) report.AppendLine().Append("Created folders · ").AppendJoin(", ", created);
            foreach (var item in done) report.AppendLine().Append("Moved   ").Append(Relative(item.Target));
            foreach (var item in moves.Skip(done.Count)) report.AppendLine().Append("Not moved   ").Append(Relative(item.Source));
            var reverse = restoring ? moves.Skip(done.Count).ToList() :
                done.Select(m => new Move(m.Target, m.Source, m.File)).ToList();
            var needed = reverse.Select(m => Path.GetDirectoryName(restoring ? m.Source : m.Target)).ToHashSet();
            return new(report.ToString(), done.Count, moves.Count, reverse.Count == 0 ? null :
                new Plan(root, reverse, pinned.Where(f => f.Key == root || needed.Contains(f.Key)).ToDictionary(), true));
        }
    }
}
