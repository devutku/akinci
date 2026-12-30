using System.Buffers.Binary;
using Xunit;

namespace Akinci.Application.UnitTests;

public class AppIconTests
{
    /// <summary>
    /// Windows başlık çubuğu, tepsi, görev çubuğu ve masaüstü için ayrı boy ister. Eksik ya da
    /// yanlış etiketli boy, başka bir boydan küçültülüp bulanık çizilir.
    /// </summary>
    [Fact]
    public void App_icon_has_a_correctly_sized_image_for_every_place_windows_shows_it()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Akinci.UI", "Assets", "akinci.ico"));
        ReadOnlySpan<byte> file = File.ReadAllBytes(path);

        var labelled = new List<int>();
        var actual = new List<int>();
        for (var i = 0; i < BinaryPrimitives.ReadUInt16LittleEndian(file[4..]); i++)
        {
            var entry = file.Slice(6 + 16 * i, 16);
            labelled.Add(entry[0] == 0 ? 256 : entry[0]);

            var image = file.Slice(
                BinaryPrimitives.ReadInt32LittleEndian(entry[12..]),
                BinaryPrimitives.ReadInt32LittleEndian(entry[8..]));
            var isPng = image[0] == 0x89;
            actual.Add(isPng
                ? BinaryPrimitives.ReadInt32BigEndian(image[16..])
                : BinaryPrimitives.ReadInt32LittleEndian(image[4..]));
        }

        Assert.Equal([16, 20, 24, 32, 40, 48, 64, 128, 256], labelled);
        Assert.Equal(labelled, actual);
    }
}
