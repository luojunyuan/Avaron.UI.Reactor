using System.IO;
using System.Windows.Media.Imaging;

namespace Avaron.UI.Reactor.Input;

/// <summary>A file or directory carried by a WPF file drop. Reading a path does not open it.</summary>
public interface IStorageItem
{
    string Path { get; }
    string Name => System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Path));
}

public sealed record StorageItem(string Path) : IStorageItem
{
    public string Name => System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(Path));
    public Stream OpenRead() => File.OpenRead(Path);
}

/// <summary>A snapshot of encoded image data. Each reader has its own seek position.</summary>
public sealed class RandomAccessStreamReference
{
    private readonly byte[] _data;

    private RandomAccessStreamReference(byte[] data) => _data = data;

    public static RandomAccessStreamReference CreateFromStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        var position = stream.CanSeek ? stream.Position : (long?)null;
        try
        {
            if (position.HasValue) stream.Position = 0;
            stream.CopyTo(buffer);
            return new(buffer.ToArray());
        }
        finally
        {
            if (position.HasValue) stream.Position = position.Value;
        }
    }

    public static RandomAccessStreamReference CreateFromBitmap(BitmapSource bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        using var buffer = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(buffer);
        return new(buffer.ToArray());
    }

    public Task<Stream> OpenReadAsync(CancellationToken cancellationToken = default) =>
        cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<Stream>(cancellationToken)
            : Task.FromResult<Stream>(new MemoryStream(_data, writable: false));

    public BitmapSource ToBitmapSource()
    {
        using var input = new MemoryStream(_data, writable: false);
        var frame = BitmapFrame.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
