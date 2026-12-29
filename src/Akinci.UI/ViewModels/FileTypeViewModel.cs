using Akinci.Domain.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akinci.UI.ViewModels;

/// <summary>Listenin üstündeki dosya türü düğmesi.</summary>
public partial class FileTypeViewModel(FileCategory category) : ObservableObject
{
    public FileCategory Category { get; } = category;

    public string Label { get; } = category switch
    {
        FileCategory.All => "Hepsi",
        FileCategory.Video => "Videolar",
        FileCategory.Audio => "Müzik ve ses",
        FileCategory.Document => "Belgeler",
        FileCategory.Program => "Programlar",
        FileCategory.Archive => "Sıkıştırılmış",
        _ => "Diğer"
    };

    [ObservableProperty]
    private int _count;

    /// <summary>Listede bu türden dosya var mı; yoksa düğme görünmez.</summary>
    [ObservableProperty]
    private bool _isPresent = category == FileCategory.All;

    [ObservableProperty]
    private bool _isSelected = category == FileCategory.All;
}
