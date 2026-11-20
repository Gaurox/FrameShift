using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using FrameShift.Core.Actions;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;

namespace FrameShift.Core.Helpers;

public sealed class ImageToPdfPdfExporter
{
    public void Export(ImageToPdfSettings settings, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var page = ImageToPdfGeometry.GetPageDefinition(
            settings.PageFormat,
            settings.CustomPageWidthCm,
            settings.CustomPageHeightCm);

        using var document = new PdfDocument();
        var pdfPage = document.AddPage();
        pdfPage.Width = XUnit.FromPoint(page.WidthPoints);
        pdfPage.Height = XUnit.FromPoint(page.HeightPoints);

        using var graphics = XGraphics.FromPdfPage(pdfPage);
        foreach (var item in settings.Items)
        {
            if (string.IsNullOrWhiteSpace(item.SourcePath) || !File.Exists(item.SourcePath))
            {
                throw new FileNotFoundException(L.Get("ImageToPdfPdfExporter_Source_image_not_found_982de648"), item.SourcePath);
            }

            XImage image;
            MemoryStream? cropStream = null;
            try
            {
                var crop = item.GetCrop();
                var hasCrop = !ImageToPdfGeometry.IsDefaultCrop(crop);
                var info = SafeImageReader.Identify(item.SourcePath);
                var exif = info.Metadata.ExifProfile;
                if (!hasCrop && info.Metadata.DecodedImageFormat?.Name == "JPEG" &&
                    (exif is null || !exif.TryGetValue(SixLabors.ImageSharp.Metadata.Profiles.Exif.ExifTag.Orientation,
                        out var orientation) || orientation.Value == 1))
                {
                    image = XImage.FromFile(item.SourcePath);
                }
                else
                {
                    using var decoded = SafeImageReader.LoadFirstFrame<SixLabors.ImageSharp.PixelFormats.Rgba32>(item.SourcePath);
                    decoded.Mutate(image => image.AutoOrient());
                    if (hasCrop)
                    {
                        var rect = ImageToPdfGeometry.GetBitmapSourceRectFromCrop(new Size(decoded.Width, decoded.Height), crop);
                        decoded.Mutate(image => image.Crop(new SixLabors.ImageSharp.Rectangle(rect.X, rect.Y, rect.Width, rect.Height)));
                    }
                    cropStream = new MemoryStream();
                    decoded.Save(cropStream, new PngEncoder { BitDepth = PngBitDepth.Bit8, ColorType = PngColorType.RgbWithAlpha });
                    cropStream.Position = 0;
                    image = XImage.FromStream(cropStream);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new InvalidOperationException(MediaActionMessages.ImageFileInaccessible(item.SourcePath), ex);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException(MediaActionMessages.ImageFileInaccessible(item.SourcePath), ex);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidOperationException(MediaActionMessages.ImageInvalid(item.SourcePath), ex);
            }
            catch (ExternalException ex)
            {
                throw new InvalidOperationException(MediaActionMessages.ImageInvalid(item.SourcePath), ex);
            }
            catch (OutOfMemoryException ex)
            {
                throw new InvalidOperationException(MediaActionMessages.ImageInvalid(item.SourcePath), ex);
            }

            try
            {
                using (image)
                {
                    var rect = ImageToPdfGeometry.ToAbsoluteRect(item.ToRectangleF(), page);
                    var angle = ImageToPdfGeometry.NormalizeRotationAngle(item.GetRotationAngleDegrees());
                    var centerX = rect.X + (rect.Width / 2.0);
                    var centerY = rect.Y + (rect.Height / 2.0);
                    var state = graphics.Save();

                    try
                    {
                        graphics.TranslateTransform(centerX, centerY);
                        if (Math.Abs(angle) > 0.001)
                        {
                            graphics.RotateTransform(angle);
                        }

                        graphics.DrawImage(
                            image,
                            -rect.Width / 2.0,
                            -rect.Height / 2.0,
                            rect.Width,
                            rect.Height);
                    }
                    finally
                    {
                        graphics.Restore(state);
                    }
                }
            }
            finally
            {
                cropStream?.Dispose();
            }
        }

        document.Save(outputPath);
    }
}
