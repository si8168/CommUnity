using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CommUnity.Api.Models;

public class NewsItem : INotifyPropertyChanged
{
    private string _id = string.Empty;
    private string _title = string.Empty;
    private string _summary = string.Empty;
    private string _url = string.Empty;
    private string? _imageUrl;
    private string _iconEmoji = "📰";
    private string _sourceName = string.Empty;
    private DateTimeOffset _publishedAt = DateTimeOffset.UtcNow;
    private string? _authorId;
    private string? _authorName;
    private bool _isFeatured;

    public string Id
    {
        get => _id;
        set => SetProperty(ref _id, value);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Summary
    {
        get => _summary;
        set => SetProperty(ref _summary, value);
    }

    public string Url
    {
        get => _url;
        set => SetProperty(ref _url, value);
    }

    /// <summary>
    /// Extracted article image URL (og:image / twitter:image / img fallback).
    /// </summary>
    public string? ImageUrl
    {
        get => _imageUrl;
        set
        {
            if (SetProperty(ref _imageUrl, value))
            {
                OnPropertyChanged(nameof(HasImage));
                OnPropertyChanged(nameof(ShowFallbackIcon));
            }
        }
    }

    /// <summary>
    /// Preset emoji/icon fallback when no article image is available or shown.
    /// </summary>
    public string IconEmoji
    {
        get => _iconEmoji;
        set => SetProperty(ref _iconEmoji, value);
    }

    public string SourceName
    {
        get => _sourceName;
        set => SetProperty(ref _sourceName, value);
    }

    public DateTimeOffset PublishedAt
    {
        get => _publishedAt;
        set => SetProperty(ref _publishedAt, value);
    }

    public string? AuthorId
    {
        get => _authorId;
        set => SetProperty(ref _authorId, value);
    }

    public string? AuthorName
    {
        get => _authorName;
        set => SetProperty(ref _authorName, value);
    }

    public bool IsFeatured
    {
        get => _isFeatured;
        set => SetProperty(ref _isFeatured, value);
    }

    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);

    public bool ShowFallbackIcon => !HasImage;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}