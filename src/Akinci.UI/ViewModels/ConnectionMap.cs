using Akinci.Application.DTOs;

namespace Akinci.UI.ViewModels;

/// <summary>Şeritte yan yana duran bir parça.</summary>
/// <param name="Length">Parçanın bayt uzunluğu.</param>
/// <param name="Filled">Parçanın inen kısmı (0-1).</param>
/// <param name="TakenAt">Başka bir bağlantıdan devralındıysa Environment.TickCount64 değeri.</param>
public readonly record struct ChunkSegment(double Length, double Filled, long? TakenAt);

/// <summary>Aynı anda çalışan bağlantılardan biri ve şu an indirdiği parça.</summary>
public readonly record struct ConnectionLane(int Number, double Filled, double BytesPerSecond, long? TakenAt);

/// <summary>
/// Motorun bildirdiği parça listesinden "hangi bağlantı neyi indiriyor" bilgisini çıkarır.
/// Motor yalnızca parçaları bildirir: parçası biten bağlantı en çok işi kalan parçayı böler, listeye yeni parça eklenir.
/// </summary>
public sealed class ConnectionMap
{
    /// <summary>Hızın son ölçüme ne kadar çabuk uyduğu; sayılar yarım saniyede bir zıplamasın.</summary>
    private const double Smoothing = 0.35;

    private sealed class Lane
    {
        public required int Number { get; init; }
        public required int ChunkIndex { get; set; }
        public double? Speed { get; set; }
        public long? TakenAt { get; set; }
    }

    private readonly List<Lane> _lanes = [];
    private readonly Dictionary<int, Lane> _owners = [];
    private Dictionary<int, ChunkProgressDto> _chunks = [];

    /// <summary>Dosyadaki sıralarıyla parçalar. Bitişik ve bitmiş olanlar tek parça sayılır.</summary>
    public IReadOnlyList<ChunkSegment> Segments { get; private set; } = [];

    public IReadOnlyList<ConnectionLane> Lanes { get; private set; } = [];

    /// <summary>Son devralma: hangi bağlantı, hangi bağlantının işini aldı.</summary>
    public (int By, int From)? LastTakeover { get; private set; }

    /// <summary>Parçaları baştan yükler. Motor her başlangıçta bitmemiş parça başına bir bağlantı açar.</summary>
    public void Load(IEnumerable<ChunkProgressDto> chunks)
    {
        _chunks = chunks.ToDictionary(c => c.Index);
        _lanes.Clear();
        _owners.Clear();
        LastTakeover = null;

        foreach (var chunk in _chunks.Values.Where(c => !c.IsCompleted).OrderBy(c => c.Index))
        {
            AddLane(chunk.Index);
        }

        Publish();
    }

    public void Update(IReadOnlyList<ChunkProgressDto> chunks, double totalBytesPerSecond)
    {
        long now = Environment.TickCount64;
        var before = _chunks;
        _chunks = chunks.ToDictionary(c => c.Index);

        foreach (var chunk in chunks.Where(c => !before.ContainsKey(c.Index)).OrderBy(c => c.Index))
        {
            var from = before.Values.FirstOrDefault(c => c.Start <= chunk.Start && chunk.Start <= c.End);
            var by = _lanes.FirstOrDefault(l => !_chunks.TryGetValue(l.ChunkIndex, out var own) || own.IsCompleted);

            if (by == null)
            {
                AddLane(chunk.Index);
                continue;
            }

            by.ChunkIndex = chunk.Index;
            by.TakenAt = now;
            _owners[chunk.Index] = by;

            if (from != null && _owners.TryGetValue(from.Index, out var giver) && giver != by)
            {
                LastTakeover = (by.Number, giver.Number);
            }
        }

        MeasureSpeeds(before, totalBytesPerSecond);
        Publish();
    }

    /// <summary>Veri akmıyorsa sütunların altındaki hızlar eski değerinde kalmasın.</summary>
    public void Stall()
    {
        foreach (var lane in _lanes) lane.Speed = 0;
        Publish();
    }

    private void AddLane(int chunkIndex)
    {
        var lane = new Lane { Number = _lanes.Count + 1, ChunkIndex = chunkIndex };
        _lanes.Add(lane);
        _owners[chunkIndex] = lane;
    }

    /// <summary>Toplam hızı, bu aralıkta kim ne kadar indirdiyse o oranda bağlantılara dağıtır.</summary>
    private void MeasureSpeeds(Dictionary<int, ChunkProgressDto> before, double totalBytesPerSecond)
    {
        var received = _lanes.ToDictionary(l => l, _ => 0L);
        foreach (var chunk in _chunks.Values)
        {
            if (!_owners.TryGetValue(chunk.Index, out var owner)) continue;

            long previous = before.TryGetValue(chunk.Index, out var old) ? old.CurrentOffset : chunk.Start;
            received[owner] += Math.Max(0, chunk.CurrentOffset - previous);
        }

        double total = received.Values.Sum();
        foreach (var (lane, bytes) in received)
        {
            double speed = total > 0 ? totalBytesPerSecond * bytes / total : 0;
            lane.Speed = lane.Speed is { } old ? old + (speed - old) * Smoothing : speed;
        }
    }

    private void Publish()
    {
        Lanes = _lanes
            .Where(l => _chunks.ContainsKey(l.ChunkIndex))
            .Select(l => new ConnectionLane(l.Number, Filled(_chunks[l.ChunkIndex]), l.Speed ?? 0, l.TakenAt))
            .ToList();

        var segments = new List<ChunkSegment>();
        bool lastIsFull = false;
        foreach (var chunk in _chunks.Values.OrderBy(c => c.Start))
        {
            double length = (double)chunk.End - chunk.Start + 1;
            if (chunk.IsCompleted && lastIsFull)
            {
                segments[^1] = new ChunkSegment(segments[^1].Length + length, 1, null);
                continue;
            }

            long? takenAt = !chunk.IsCompleted && _owners.TryGetValue(chunk.Index, out var owner) ? owner.TakenAt : null;
            segments.Add(new ChunkSegment(length, Filled(chunk), takenAt));
            lastIsFull = chunk.IsCompleted;
        }

        Segments = segments;
    }

    private static double Filled(ChunkProgressDto chunk) =>
        chunk.IsCompleted ? 1 : Math.Clamp((chunk.CurrentOffset - chunk.Start) / ((double)chunk.End - chunk.Start + 1), 0, 1);
}
