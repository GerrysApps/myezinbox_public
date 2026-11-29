using System;
using System.Collections.Generic;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HardMail
{
    internal static class IconImages
    {
        private static readonly Dictionary<string, BitmapImage> Images = new(StringComparer.Ordinal);

        internal static BitmapImage Get(string resourcePath)
        {
            lock (Images)
            {
                if (!Images.TryGetValue(resourcePath, out var image))
                {
                    image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.UriSource = new Uri($"pack://application:,,,/{resourcePath}", UriKind.Absolute);
                    image.EndInit();
                    image.Freeze();
                    Images.Add(resourcePath, image);
                }

                return image;
            }
        }
    }

    [MarkupExtensionReturnType(typeof(ImageSource))]
    public sealed class IconSourceExtension : MarkupExtension
    {
        public IconSourceExtension(string resourcePath)
        {
            ResourcePath = resourcePath;
        }

        public string ResourcePath { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider) => IconImages.Get(ResourcePath);
    }
}
