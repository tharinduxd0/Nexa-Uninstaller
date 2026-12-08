using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace NexaUninstaller.Converters;

public sealed class ApplicationIconConverter : IValueConverter
{
    private const uint ShGetFileInfoIcon = 0x00000100;
    private const uint ShGetFileInfoSmallIcon = 0x000000001;
    private static readonly ConcurrentDictionary<string, Lazy<BitmapSource?>> IconCache =
        new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string location || string.IsNullOrWhiteSpace(location))
        {
            return null;
        }

        return IconCache.GetOrAdd(
            location,
            static key => new Lazy<BitmapSource?>(() => ExtractIcon(key), LazyThreadSafetyMode.ExecutionAndPublication))
            .Value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();

    public static (string Path, int Index) ParseLocation(string registeredLocation)
    {
        var value = registeredLocation.Trim();
        var iconIndex = 0;
        string path;

        if (value.StartsWith('"'))
        {
            var closingQuote = value.IndexOf('"', 1);
            if (closingQuote >= 0)
            {
                path = value[1..closingQuote];
                var suffix = value[(closingQuote + 1)..].Trim();
                if (suffix.StartsWith(','))
                {
                    int.TryParse(suffix[1..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out iconIndex);
                }
            }
            else
            {
                path = value.Trim('"');
            }
        }
        else
        {
            var comma = value.LastIndexOf(',');
            if (comma > 0
                && int.TryParse(value[(comma + 1)..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out iconIndex))
            {
                path = value[..comma].Trim();
            }
            else
            {
                path = value;
            }
        }

        return (Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')), iconIndex);
    }

    private static BitmapSource? ExtractIcon(string registeredLocation)
    {
        var (path, index) = ParseLocation(registeredLocation);
        if (!File.Exists(path))
        {
            return null;
        }

        var largeIcons = new IntPtr[1];
        var smallIcons = new IntPtr[1];
        var shellIcon = IntPtr.Zero;
        try
        {
            var iconHandle = ExtractIconEx(path, index, largeIcons, smallIcons, 1) == 0
                ? IntPtr.Zero
                : smallIcons[0] != IntPtr.Zero ? smallIcons[0] : largeIcons[0];

            if (iconHandle == IntPtr.Zero)
            {
                shellIcon = GetShellIcon(path);
                iconHandle = shellIcon;
                if (iconHandle == IntPtr.Zero)
                {
                    return null;
                }
            }

            var bitmap = Imaging.CreateBitmapSourceFromHIcon(
                iconHandle,
                System.Windows.Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(32, 32));
            bitmap.Freeze();
            return bitmap;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (ExternalException)
        {
            return null;
        }
        finally
        {
            if (largeIcons[0] != IntPtr.Zero)
            {
                DestroyIcon(largeIcons[0]);
            }

            if (smallIcons[0] != IntPtr.Zero)
            {
                DestroyIcon(smallIcons[0]);
            }

            if (shellIcon != IntPtr.Zero)
            {
                DestroyIcon(shellIcon);
            }
        }
    }

    private static IntPtr GetShellIcon(string path)
    {
        var result = SHGetFileInfo(
            path,
            0,
            out var fileInfo,
            (uint)Marshal.SizeOf<ShellFileInfo>(),
            ShGetFileInfoIcon | ShGetFileInfoSmallIcon);
        return result == IntPtr.Zero ? IntPtr.Zero : fileInfo.Icon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string? DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string? TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint ExtractIconEx(string fileName, int iconIndex, IntPtr[] largeIcons, IntPtr[] smallIcons, uint iconCount);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SHGetFileInfo(
        string path,
        uint fileAttributes,
        out ShellFileInfo fileInfo,
        uint fileInfoSize,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr iconHandle);
}
