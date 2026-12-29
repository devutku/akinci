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

    /// <summary>Dosyayı gerekirse oluşturup işaretler. Desteklemeyen dosya sistemlerinde (FAT32, exFAT) etkisizdir.</summary>
    public static void TryMark(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // Eşzamansız tanıtıcıda DeviceIoControl OVERLAPPED ister; bu yüzden ayrı, kısa ömürlü bir tanıtıcı kullanılır
        using var handle = File.OpenHandle(
            path,
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete);
        _ = DeviceIoControl(handle, FsctlSetSparse, 0, 0, 0, 0, out _, 0);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device, uint controlCode, nint inBuffer, uint inSize, nint outBuffer, uint outSize, out uint returned, nint overlapped);
}
