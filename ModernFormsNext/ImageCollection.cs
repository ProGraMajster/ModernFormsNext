using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using SkiaSharp;

namespace ModernFormsNext;

/// <summary>
/// Represents a collection of images used by an <see cref="ImageList"/>.
/// </summary>
/// <remarks>
/// Keys are case-sensitive. Enumeration, copying and integer indexing use insertion order.
/// The collection owns the stored bitmaps. Treat returned references as borrowed until
/// replacement, removal, clearing or disposal of the owning list. Update a list used by
/// controls on the UI thread and keep their keys and indices valid.
/// </remarks>
/// <example>
/// <code>
/// using var list = new ImageList();
/// using var source = new SKBitmap(32, 32);
/// source.Erase(SKColors.Blue);
/// list.Images.Add("save", source);
/// var stored = list.Images["save"];
/// bool removed = list.Images.Remove(new KeyValuePair&lt;string, SKBitmap&gt;("save", stored));
/// </code>
/// </example>
public class ImageCollection : IDictionary<string, SKBitmap>
{
    // We can't use a normal Dictionary because we need to be able to access images by index
    private OrderedDictionary _images = [];

    internal SKSize ImageSize { get; private set; }

    internal ImageCollection (SKSize imageSize)
    {
        ImageSize = imageSize;
    }

    /// <summary>Adds an owned copy, resizing it to <see cref="ImageList.ImageSize"/> if necessary.</summary>
    /// <param name="key">A unique, non-null image key.</param>
    /// <param name="value">A non-null source bitmap. The caller remains responsible for disposing it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    /// <exception cref="ArgumentException">The key already exists.</exception>
    public void Add (string key, SKBitmap value)
    {
        if (_images.Contains (key))
            throw new ArgumentException ($"An element with the same key already exists: {key}");

        // The image is the correct size, simply make a copy of it
        if (value.GetSize ().ToSKSize () == ImageSize) {
            var copy = value.Copy ();
            _images.Add (key, copy);
            return;
        }

        // The image is not the correct size, resize it
        var resized = value.Resize (ImageSize.ToSizeI (), new SKSamplingOptions (SKCubicResampler.Mitchell));
        _images.Add (key, resized);
    }

    /// <summary>Adds a named copy using <see cref="Add(string, SKBitmap)"/>.</summary>
    /// <param name="item">A unique key and a non-null source bitmap owned by the caller.</param>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="ArgumentException">The key already exists.</exception>
    public void Add (KeyValuePair<string, SKBitmap> item)
    {
        Add (item.Key, item.Value);
    }

    /// <summary>Disposes all stored bitmaps and removes their entries.</summary>
    public void Clear ()
    {
        // Do it this way so the images get disposed.
        foreach (var key in _images.Keys.OfType<string> ().ToArray ())
            Remove (key);
    }

    /// <summary>Checks for a key and the exact bitmap instance stored under it.</summary>
    /// <param name="item">The key and borrowed bitmap to find.</param>
    /// <returns>True only for a matching key and reference. The source passed to <see cref="Add(string, SKBitmap)"/> does not match its copy.</returns>
    public bool Contains (KeyValuePair<string, SKBitmap> item)
    {
        return TryGetValue (item.Key, out var stored) && ReferenceEquals (stored, item.Value);
    }

    /// <summary>Checks whether a key is present.</summary>
    /// <param name="key">The case-sensitive key to find.</param>
    /// <returns>True for an existing key, or false for a missing or null key.</returns>
    public bool ContainsKey (string key)
    {
        return key is not null && _images.Contains (key);
    }

    private static SKBitmap ConvertToBitmap (object? image)
    {
        return (image as SKBitmap) ?? throw new InvalidOperationException ("Key not found");
    }

    /// <summary>Copies keys and borrowed bitmap references in insertion order.</summary>
    /// <param name="array">The destination array. No bitmap is cloned.</param>
    /// <param name="arrayIndex">Zero-based start position. The array length is valid for an empty collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="array"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is negative or exceeds the array length.</exception>
    /// <exception cref="ArgumentException">Too few slots remain to copy every entry. No entries are written.</exception>
    public void CopyTo (KeyValuePair<string, SKBitmap>[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull (array);
        ArgumentOutOfRangeException.ThrowIfNegative (arrayIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan (arrayIndex, array.Length);

        if (array.Length - arrayIndex < Count)
            throw new ArgumentException ("The destination has insufficient space for all images.", nameof (array));

        foreach (var pair in this)
            array[arrayIndex++] = pair;
    }

    /// <summary>Gets the number of images.</summary>
    /// <value>The current number of entries, initially zero.</value>
    public int Count => _images.Count;

    internal void Dispose ()
    {
        foreach (var image in _images.Values.OfType<SKBitmap> ())
            image.Dispose ();
    }

    /// <summary>Enumerates keys and borrowed bitmap references in insertion order.</summary>
    /// <returns>An enumerator over the stored pairs, also used by <see cref="IEnumerable"/>.</returns>
    /// <remarks>Changing the collection invalidates the enumerator. Its next move throws <see cref="InvalidOperationException"/>.</remarks>
    public IEnumerator<KeyValuePair<string, SKBitmap>> GetEnumerator ()
    {
        // Capture the backing version now, even if the first MoveNext happens after a mutation.
        return Enumerate (_images.GetEnumerator ());

        static IEnumerator<KeyValuePair<string, SKBitmap>> Enumerate (IDictionaryEnumerator entries)
        {
            while (entries.MoveNext ())
                yield return new ((string)entries.Key, ConvertToBitmap (entries.Value));
        }
    }

    IEnumerator IEnumerable.GetEnumerator ()
    {
        return GetEnumerator ();
    }

    /// <summary>Gets whether this collection is read-only.</summary>
    /// <value>Always false.</value>
    public bool IsReadOnly => false;

    /// <summary>Gets the keys in insertion order.</summary>
    /// <value>A snapshot of the keys. Changing the snapshot does not update the collection.</value>
    public ICollection<string> Keys => _images.Keys.Cast<string> ().ToArray ();

    /// <summary>Removes the entry and disposes its stored bitmap.</summary>
    /// <param name="key">The case-sensitive key to remove.</param>
    /// <returns>True if removed, or false for a missing or null key.</returns>
    public bool Remove (string key)
    {
        if (TryGetValue (key, out var image)) {
            image.Dispose ();
            _images.Remove (key);
            return true;
        }

        return false;
    }

    /// <summary>Removes and disposes the stored bitmap only when both key and reference match.</summary>
    /// <param name="item">The key and stored instance, as returned by enumeration.</param>
    /// <returns>True if removed. A mismatch returns false and leaves both bitmaps untouched.</returns>
    public bool Remove (KeyValuePair<string, SKBitmap> item)
    {
        return Contains (item) && Remove (item.Key);
    }

    internal void SetImageSize (SKSize imageSize)
    {
        if (imageSize == ImageSize)
            return;

        if (_images.Count > 0)
            throw new InvalidOperationException ("Cannot set ImageSize after Images are already added.");

        ImageSize = imageSize;
    }

    /// <summary>Gets or sets the bitmap at the specified key.</summary>
    /// <param name="key">The case-sensitive key to read or assign.</param>
    /// <value>A borrowed bitmap when read. Assigning a new, non-null bitmap transfers ownership
    /// directly without copying or resizing and disposes any previous bitmap.</value>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The requested key is missing on read.</exception>
    public SKBitmap this[string key] {
        get => ConvertToBitmap (_images[key]);
        set {
            // If an existing image is going to be replaced, dispose of the old one
            if (TryGetValue (key, out var image))
                image.Dispose ();

            _images[key] = value;
        }
    }

    /// <summary>Gets or sets the bitmap at the specified index.</summary>
    /// <param name="index">The zero-based position in insertion order.</param>
    /// <value>A borrowed bitmap when read. Assigning a new, non-null bitmap transfers ownership
    /// directly without copying or resizing and disposes any previous bitmap.</value>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative or at least <see cref="Count"/>.</exception>
    public SKBitmap this[int index] {
        get => ConvertToBitmap (_images[index]);
        set {
            // If an existing image is going to be replaced, dispose of the old one
            if (_images.Count >= index) {
                var image = this[index];
                image.Dispose ();
            }

            _images[index] = value;
        }
    }

    /// <summary>Looks up a stored bitmap by key.</summary>
    /// <param name="key">The case-sensitive key to find.</param>
    /// <param name="value">The borrowed bitmap if found, otherwise null.</param>
    /// <returns>True if found, or false for a missing or null key.</returns>
    public bool TryGetValue (string key, [MaybeNullWhen (false)] out SKBitmap value)
    {
        if (!ContainsKey (key)) {
            value = null;
            return false;
        }

        value = ConvertToBitmap (_images[key]);
        return true;
    }

    /// <summary>Gets the borrowed bitmap references in insertion order.</summary>
    /// <value>A snapshot of the borrowed bitmap references. Changing the snapshot does not update the collection.</value>
    public ICollection<SKBitmap> Values => _images.Values.Cast<SKBitmap> ().ToArray ();
}
