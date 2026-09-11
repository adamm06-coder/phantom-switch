using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhantomSwitch.Core;

public interface IDataProtector
{
    byte[] Protect(byte[] plaintext);
    byte[] Unprotect(byte[] ciphertext);
}

// Windows DPAPI with current-user scope; UI is forbidden and no machine-wide flag is used.
public sealed class WindowsDataProtector : IDataProtector
{
    [StructLayout(LayoutKind.Sequential)] private struct Blob { public int Size; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref Blob input, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    public byte[] Protect(byte[] plaintext) => Transform(plaintext, true);
    public byte[] Unprotect(byte[] ciphertext) => Transform(ciphertext, false);
    private static unsafe byte[] Transform(byte[] bytes, bool protect)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows secure storage is required.");
        var input = new Blob { Size = bytes.Length, Data = Marshal.AllocHGlobal(bytes.Length) };
        Blob output = default;
        try
        {
            Marshal.Copy(bytes, 0, input.Data, bytes.Length);
            bool ok = protect ? CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok) throw new CryptographicException("Windows secure storage operation failed.", new Win32Exception(Marshal.GetLastWin32Error()));
            var result = new byte[output.Size]; Marshal.Copy(output.Data, result, 0, result.Length); return result;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(new Span<byte>((void*)input.Data, input.Size)); Marshal.FreeHGlobal(input.Data);
            if (output.Data != IntPtr.Zero) { CryptographicOperations.ZeroMemory(new Span<byte>((void*)output.Data, output.Size)); LocalFree(output.Data); }
        }
    }
}

public sealed record SavedEntry(Guid Id, string Name, bool Readable, bool HasBackup)
{
    public string Display => Readable ? Name : $"Unreadable dictionary ({Id.ToString("N")[..8]})";
}

public sealed class SessionStore
{
    private readonly string directory;
    private readonly IDataProtector protector;
    public bool Available { get; }
    private static readonly byte[] Header = Encoding.ASCII.GetBytes("PHANTOMSWITCH-DPAPI-1\n");
    public SessionStore(string directory, IDataProtector? protector = null)
    {
        this.directory = Path.GetFullPath(directory); this.protector = protector ?? new WindowsDataProtector();
        // Probe in memory only. Opening the app must not create directories or files.
        byte[] probe = RandomNumberGenerator.GetBytes(32); byte[]? plain = null;
        try { plain = this.protector.Unprotect(this.protector.Protect(probe)); Available = CryptographicOperations.FixedTimeEquals(probe, plain); }
        catch { Available = false; }
        finally { CryptographicOperations.ZeroMemory(probe); if (plain != null) CryptographicOperations.ZeroMemory(plain); }
    }
    private string PathFor(Guid id) => Path.Combine(directory, id.ToString("N") + ".psession");
    private static string Fingerprint(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
    public IReadOnlyList<SavedEntry> List()
    {
        if (!Directory.Exists(directory)) return [];
        var entries = new List<SavedEntry>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.psession"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out var id)) continue;
            try { var s = Load(id); entries.Add(new(id, s.Name, true, File.Exists(path + ".bak"))); }
            catch { entries.Add(new(id, "Unreadable dictionary", false, File.Exists(path + ".bak"))); }
        }
        return entries.OrderBy(e => e.Name, StringComparer.CurrentCulture).ToArray();
    }
    public Session Load(Guid id, bool backup = false)
    {
        try
        {
            if (!Available) throw new CryptographicException();
            string path = PathFor(id); byte[] bytes = ReadBounded(backup ? path + ".bak" : path);
            var session = Decode(bytes);
            if (session.Id != id) throw new InvalidDataException();
            if (backup)
            {
                // A recovered backup must be explicitly saved before it replaces the current file.
                session.IsSaved = true;
                session.SavedFingerprint = File.Exists(path) ? Fingerprint(ReadBounded(path)) : null;
                session.Rename(session.Name[..Math.Min(88, session.Name.Length)] + " (recovered)");
            }
            else session.AcceptSaved(Fingerprint(bytes));
            return session;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { throw new IOException("Cannot open this dictionary. It may be corrupt, unavailable, or encrypted for another Windows account. If available, reopen its previous-save backup explicitly.", ex); }
    }
    private static byte[] ReadBounded(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (stream.Length > 16 * 1024 * 1024) throw new InvalidDataException("Dictionary is too large.");
        var bytes = new byte[(int)stream.Length]; stream.ReadExactly(bytes); return bytes;
    }
    private Session Decode(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith(Header)) throw new InvalidDataException();
        byte[] plain = protector.Unprotect(bytes[Header.Length..]);
        try { return Session.FromSnapshot(JsonSerializer.Deserialize<SessionSnapshot>(plain) ?? throw new InvalidDataException()); }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }
    public void Save(Session session)
    {
        if (!Available) throw new IOException("Secure storage is unavailable. Saving is disabled; this session can remain temporary.");
        byte[] plain = JsonSerializer.SerializeToUtf8Bytes(SessionSnapshot.From(session));
        byte[] encrypted;
        try { encrypted = protector.Protect(plain); }
        catch (Exception ex) { throw new IOException("Encryption failed. Nothing was saved; your temporary session is still available.", ex); }
        finally { CryptographicOperations.ZeroMemory(plain); }
        // Verify the newly encrypted dictionary before touching the previous valid file.
        var bytes = Header.Concat(encrypted).ToArray();
        if (bytes.Length > 16 * 1024 * 1024) throw new IOException("The encrypted dictionary exceeds the 16 MB limit. Keep this session temporary or start a smaller session.");
        Decode(bytes);
        Directory.CreateDirectory(directory);
        string path = PathFor(session.Id), temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            if (File.Exists(path))
            {
                if (session.SavedFingerprint != Fingerprint(ReadBounded(path))) throw new IOException("This dictionary changed in another app window. Reopen it before saving; the existing file was preserved.");
            }
            else if (session.SavedFingerprint != null) throw new IOException("The saved dictionary was removed elsewhere. Create a new session instead of silently recreating it.");
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { stream.Write(bytes); stream.Flush(true); }
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
            session.MarkExported(session.Entities.Select(e => e.Token));
            session.AcceptSaved(Fingerprint(bytes));
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public void Delete(Guid id)
    {
        if (!Directory.Exists(directory)) return;
        string path = PathFor(id);
        using var gate = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        foreach (var orphan in Directory.EnumerateFiles(directory, id.ToString("N") + ".psession.*.tmp")) File.Delete(orphan);
        File.Delete(path);
    }
}
