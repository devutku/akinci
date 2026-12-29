using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Akinci.Infrastructure.Storage;

/// <summary>
/// NTFS, normal bir dosyanın ilerisine yazılırken aradaki boşluğu sıfırla doldurur. Parçalar dosyanın farklı
/// yerlerine yazdığı için bu, büyük dosyalarda gigabaytlarca gereksiz yazım ve iptal edilemeyen beklemeler demektir.
/// Seyrek (sparse) işaretli dosyada boşluk doldurulmaz. Linux ve macOS'ta dosyalar zaten böyle davranır.
/// </summary>
internal static class SparseFile
{
    private const uint FsctlSetSparse = 0x000900C4;
    private const uint InvalidFileSize = 0xFFFFFFFF;

    /// <summary>Dosyayı gerekirse oluşturup işaretler. Desteklemeyen dosya sistemlerinde (FAT32, exFAT) etkisizdir.</summary>
    public static void TryMark(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            SetSparse(path, FileMode.OpenOrCreate, true);
        }
    }

    /// <summary>İnmiş dosyanın işaretini kaldırır: Windows seyrek ISO dosyasını sürücü olarak bağlamaz.</summary>
    public static void TryUnmark(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            SetSparse(path, FileMode.Open, false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Dosya eksiksiz indi; işaret kaldı diye indirme başarısız sayılmaz
        }
    }

    /// <summary>Dosyanın diskte gerçekten kapladığı yer; seyrek dosyada boyutundan küçüktür.</summary>
    public static long? TryGetAllocatedSize(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        uint low = GetCompressedFileSize(path, out uint high);
        return low != InvalidFileSize || Marshal.GetLastPInvokeError() == 0 ? ((long)high << 32) | low : null;
    }

    private static void SetSparse(string path, FileMode mode, bool sparse)
    {
        // Eşzamansız tanıtıcıda DeviceIoControl OVERLAPPED ister; bu yüzden ayrı, kısa ömürlü bir tanıtıcı kullanılır
        using var handle = File.OpenHandle(path, mode, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        _ = DeviceIoControl(handle, FsctlSetSparse, [(byte)(sparse ? 1 : 0)], 1, 0, 0, out _, 0);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device, uint controlCode, byte[] inBuffer, uint inSize, nint outBuffer, uint outSize, out uint returned, nint overlapped);

    [DllImport("kernel32.dll", EntryPoint = "GetCompressedFileSizeW", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint GetCompressedFileSize(string fileName, out uint high);
}
