using Akinci.Application.DTOs;
using Akinci.UI.ViewModels;

namespace Akinci.UI.UnitTests;

public class ConnectionMapTests
{
    [Fact]
    public void Update_SplitsTotalSpeedByWhatEachConnectionReceived()
    {
        var map = new ConnectionMap();
        map.Load([Chunk(0, 0, 999, 0), Chunk(1, 1000, 1999, 1000)]);

        map.Update([Chunk(0, 0, 999, 300), Chunk(1, 1000, 1999, 1100)], totalBytesPerSecond: 400);

        Assert.Equal([300, 100], map.Lanes.Select(l => l.BytesPerSecond));
        Assert.Equal([0.3, 0.1], map.Segments.Select(s => s.Filled));
    }

    [Fact]
    public void Update_GivesStolenChunkToTheConnectionThatFinished()
    {
        var map = new ConnectionMap();
        map.Load([Chunk(0, 0, 999, 100), Chunk(1, 1000, 1999, 1900)]);

        // 2. bağlantı bitti; motor 1. bağlantının kalanını böldü
        map.Update([Chunk(0, 0, 599, 200), Chunk(1, 1000, 1999, 2000, true), Chunk(2, 600, 999, 650)], 1000);

        Assert.Equal((2, 1), map.LastTakeover);
        Assert.Equal(2, map.Lanes.Count);
        Assert.Equal(2000, map.Segments.Sum(s => s.Length));
        Assert.Equal([600, 400, 1000], map.Segments.Select(s => s.Length)); // dosyadaki sırasıyla
        Assert.NotNull(map.Segments[1].TakenAt);
    }

    [Fact]
    public void Segments_MergesNeighbouringFinishedChunks()
    {
        var map = new ConnectionMap();
        map.Load([Chunk(0, 0, 99, 100, true), Chunk(1, 100, 199, 200, true), Chunk(2, 200, 299, 250)]);

        Assert.Equal([200, 100], map.Segments.Select(s => s.Length));
        Assert.Single(map.Lanes); // yeniden başlarken yalnız bitmemiş parçaya bağlantı açılır
    }

    [Fact]
    public void Stall_ClearsSpeeds()
    {
        var map = new ConnectionMap();
        map.Load([Chunk(0, 0, 999, 0)]);
        map.Update([Chunk(0, 0, 999, 500)], 500);

        map.Stall();

        Assert.Equal(0, map.Lanes[0].BytesPerSecond);
    }

    private static ChunkProgressDto Chunk(int index, long start, long end, long offset, bool completed = false) =>
        new(index, start, end, offset, offset - start, 0, completed);
}
