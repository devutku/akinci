using Akinci.Domain.Enums;
using Akinci.UI.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akinci.UI.ViewModels;

/// <summary>Listenin üstündeki dosya türü düğmesi.</summary>
public partial class FileTypeViewModel(FileCategory category) : ObservableObject
{
    public FileCategory Category { get; } = category;

    public string Label { get; } = category switch
    {
        FileCategory.All => Strings.CategoryAll,
        FileCategory.Video => Strings.CategoryVideo,
        FileCategory.Audio => Strings.CategoryAudio,
        FileCategory.Document => Strings.CategoryDocuments,
        FileCategory.Program => Strings.CategoryPrograms,
        FileCategory.Archive => Strings.CategoryArchives,
        _ => Strings.CategoryOther
    };

    [ObservableProperty]
    private int _count;

    /// <summary>Listede bu türden dosya var mı; yoksa düğme görünmez.</summary>
    [ObservableProperty]
    private bool _isPresent = category == FileCategory.All;

    [ObservableProperty]
    private bool _isSelected = category == FileCategory.All;
}
