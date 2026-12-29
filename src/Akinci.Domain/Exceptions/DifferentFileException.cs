namespace Akinci.Domain.Exceptions;

/// <summary>
/// Yarım kalan indirme için verilen yeni bağlantı başka boyutta bir dosyaya gidiyorsa fırlatılır.
/// Kabul edilseydi inen kısım ile yeni dosya birbirine karışırdı.
/// </summary>
public sealed class DifferentFileException : DomainException
{
    public long ExpectedBytes { get; }
    public long ActualBytes { get; }

    public DifferentFileException(long expectedBytes, long actualBytes)
        : base($"Yeni bağlantı başka bir dosyaya gidiyor. Beklenen boyut: {InsufficientDiskSpaceException.FormatBytes(expectedBytes)}, bağlantıdaki: {InsufficientDiskSpaceException.FormatBytes(actualBytes)}.")
    {
        ExpectedBytes = expectedBytes;
        ActualBytes = actualBytes;
    }
}
