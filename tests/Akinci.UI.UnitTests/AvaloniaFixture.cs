using Avalonia;
using Avalonia.Headless;

namespace Akinci.UI.UnitTests;

/// <summary>
/// Arayüzü ekransız çalıştırır; testler gerçek fare olaylarıyla düğmelere basabilir. Komutu koddan çalıştırmak,
/// düğmenin o komutu gerçekten çalıştırdığını göstermez.
/// </summary>
public sealed class AvaloniaFixture : IDisposable
{
    private readonly HeadlessUnitTestSession _session = HeadlessUnitTestSession.StartNew(typeof(TestApp));

    public Task Run(Func<Task> test) => _session.Dispatch(async () => { await test(); return true; }, CancellationToken.None);

    public void Dispose() => _session.Dispose();

    /// <summary>Akıncı'nın stilleri yüklenir ama servisleri başlamaz: ayar dosyasına ve veritabanına dokunmaz.</summary>
    private sealed class TestApp : App
    {
        public override void OnFrameworkInitializationCompleted() { }

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}

[CollectionDefinition(Name)]
public sealed class AvaloniaCollection : ICollectionFixture<AvaloniaFixture>
{
    public const string Name = "Avalonia";
}
