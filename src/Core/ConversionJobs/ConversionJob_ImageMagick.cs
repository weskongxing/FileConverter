// <copyright file="ConversionJob_ImageMagick.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;

    using FileConverter.Diagnostics;
    using ImageMagick;

    public class ConversionJob_ImageMagick : ConversionJob
    {
        private const float BaseDpiForPdfConversion = 200f;
        private const int PdfSuperSamplingRatio = 1;

        private bool isInputFilePdf;
        private int pageCount;

        public ConversionJob_ImageMagick() : base()
        {
        }

        public ConversionJob_ImageMagick(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        protected override void Initialize()
        {
            base.Initialize();

            string applicationDirectory = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            MagickNET.SetGhostscriptDirectory(applicationDirectory);

            this.isInputFilePdf = System.IO.Path.GetExtension(this.InputFilePath).ToLowerInvariant() == ".pdf";

            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }
        }

        internal static int PdfPages(string path, System.Threading.CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using var file = System.IO.File.OpenRead(path);
            using var stream = System.IO.WindowsRuntimeStreamExtensions.AsRandomAccessStream(file);
            var pdf = Windows.Data.Pdf.PdfDocument.LoadFromStreamAsync(stream).AsTask(token).GetAwaiter().GetResult();
            return pdf.PageCount > 0 ? checked((int)pdf.PageCount) : throw new System.IO.InvalidDataException("Empty PDF");
        }

        protected override int GetOutputFilesCount() =>
            System.IO.Path.GetExtension(InputFilePath).Equals(".pdf", StringComparison.OrdinalIgnoreCase)
                ? PdfPages(InputFilePath, Cancellation) : 1;

        protected override void Convert()
        {
            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }

            this.CurrentOutputFilePathIndex = 0;

            if (this.isInputFilePdf)
            {
                this.ConvertPdf();
            }
            else
            {
                this.pageCount = 1;
                MagickReadSettings readSettings = new MagickReadSettings();

                string inputExtension = System.IO.Path.GetExtension(this.InputFilePath).ToLowerInvariant();
                switch (inputExtension)
                {
                    case ".avif":
                        // Explicitly set AVIF format for proper reading
                        readSettings.Format = MagickFormat.Avif;
                        break;

                    case ".cr2":
                        // Requires an explicit image format otherwise the image is interpreted as a TIFF image.
                        readSettings.Format = MagickFormat.Cr2;
                        break;

                    case ".dng":
                        // Requires an explicit image format otherwise the image is interpreted as a TIFF image.
                        readSettings.Format = MagickFormat.Dng;
                        break;

                    case ".gif":
                        // Get the first frame of the gif for conversion.
                        // Maybe in the future make this user selectable.
                        readSettings.FrameIndex = 0;
                        readSettings.FrameCount = 1;
                        break;

                    default:
                        break;
                }

                using (MagickImage image = new MagickImage(this.InputFilePath, readSettings))
                {
                    Debug.Log($"Load image {this.InputFilePath} succeed.");
                    this.ConvertImage(image);
                }
            }
        }

        private void ConvertPdf()
        {
            MagickReadSettings settings = new MagickReadSettings();

            float dpi = BaseDpiForPdfConversion;
            float scaleFactor = this.ConversionPreset.GetSettingsValue<float>(ConversionPreset.ConversionSettingKeys.ImageScale);
            if (Math.Abs(scaleFactor - 1f) >= 0.005f)
            {
                Debug.Log($"Apply scale factor: {scaleFactor * 100}%.");

                dpi *= scaleFactor;
            }

            Debug.Log($"Density: {dpi}dpi.");
            settings.Density = new Density(dpi * PdfSuperSamplingRatio);

            this.UserState = Properties.Resources.ConversionStateReadDocument;

            // Bound peak raster memory and check cancellation between Ghostscript calls.
            pageCount = OutputFilePaths.Length;
            const int batchSize = 4;
            for (int first = 0; first < pageCount; first += batchSize)
            {
                Cancellation.ThrowIfCancellationRequested();
                settings.FrameIndex = (uint)first;
                settings.FrameCount = (uint)Math.Min(batchSize, pageCount - first);
                using var images = new MagickImageCollection();
                images.Read(InputFilePath, settings);
                if (images.Count != settings.FrameCount)
                    throw new System.IO.InvalidDataException("Unexpected PDF page count.");
                UserState = Properties.Resources.ConversionStateConversion;
                foreach (MagickImage image in images)
                {
                    Cancellation.ThrowIfCancellationRequested();
                    ConvertImage(image, true);
                    CurrentOutputFilePathIndex++;
                }
            }
        }

        private void ConvertImage(MagickImage image, bool ignoreScale = false)
        {
            image.Progress += this.Image_Progress;

            if (!ignoreScale && this.ConversionPreset.IsRelevantSetting(ConversionPreset.ConversionSettingKeys.ImageScale))
            {
                float scaleFactor = this.ConversionPreset.GetSettingsValue<float>(ConversionPreset.ConversionSettingKeys.ImageScale);
                if (Math.Abs(scaleFactor - 1f) >= 0.005f)
                {
                    Debug.Log($"Apply scale factor: {scaleFactor * 100}%.");

                    image.Scale(new Percentage(scaleFactor * 100f));
                }
            }

            if (this.ConversionPreset.IsRelevantSetting(ConversionPreset.ConversionSettingKeys.ImageRotation))
            {
                float rotateAngleInDegrees = this.ConversionPreset.GetSettingsValue<float>(ConversionPreset.ConversionSettingKeys.ImageRotation);
                if (Math.Abs(rotateAngleInDegrees - 0f) >= 0.05f)
                {
                    Debug.Log($"Apply rotation: {rotateAngleInDegrees}°.");

                    // ImageMagick rotates clockwise for positive angles, the app expects
                    // counter-clockwise (video path uses ffmpeg transpose=2 for 90°).
                    image.Rotate(-rotateAngleInDegrees);
                }
            }

            if (this.ConversionPreset.IsRelevantSetting(ConversionPreset.ConversionSettingKeys.ImageClampSizePowerOf2))
            {
                bool clampSizeToPowerOf2 = this.ConversionPreset.GetSettingsValue<bool>(ConversionPreset.ConversionSettingKeys.ImageClampSizePowerOf2);
                if (clampSizeToPowerOf2)
                {
                    uint referenceSize = System.Math.Min(image.Width, image.Height);
                    uint size = 2;
                    while (size * 2 <= referenceSize)
                    {
                        size *= 2;
                    }

                    Debug.Log($"Clamp size to the nearest power of 2 size (from {image.Width}x{image.Height} to {size}x{size}).");

                    image.Scale(size, size);
                }
            }

            if (this.ConversionPreset.IsRelevantSetting(ConversionPreset.ConversionSettingKeys.ImageMaximumSize))
            {
                uint maximumSize = this.ConversionPreset.GetSettingsValue<uint>(ConversionPreset.ConversionSettingKeys.ImageMaximumSize);
                if (maximumSize > 0)
                {
                    uint width = System.Math.Min(image.Width, maximumSize);
                    uint height = System.Math.Min(image.Height, maximumSize);

                    Debug.Log($"Clamp size to maximum size of {width}x{width} (from {image.Width}x{image.Height} to {width}x{height}).");

                    image.Scale(width, height);
                }
            }

            Debug.Log($"Convert image (output: {this.OutputFilePath}).");
            switch (this.ConversionPreset.OutputType)
            {
                case OutputType.Avif:
                    image.Quality = this.ConversionPreset.GetSettingsValue<uint>(ConversionPreset.ConversionSettingKeys.ImageQuality);
                    break;

                case OutputType.Png:
                    // http://stackoverflow.com/questions/27267073/imagemagick-lossless-max-compression-for-png
                    image.Quality = 95;
                    break;

                case OutputType.Jpg:
                    image.Quality = this.ConversionPreset.GetSettingsValue<uint>(ConversionPreset.ConversionSettingKeys.ImageQuality);
                    break;

                case OutputType.Pdf:
                    Debug.Log($"Density: {BaseDpiForPdfConversion}dpi.");
                    image.Density = new Density(BaseDpiForPdfConversion);
                    break;

                case OutputType.Webp:
                    image.Quality = this.ConversionPreset.GetSettingsValue<uint>(ConversionPreset.ConversionSettingKeys.ImageQuality);
                    break;

                default:
                    this.ConversionFailed(string.Format(Properties.Resources.ErrorUnsupportedOutputFormat, this.ConversionPreset.OutputType));
                    image.Progress -= this.Image_Progress;
                    return;
            }

            Cancellation.ThrowIfCancellationRequested();
            image.Write(this.OutputFilePath);
            image.Progress -= this.Image_Progress;
        }

        private void Image_Progress(object sender, ProgressEventArgs eventArgs)
        {
            if (this.CancelIsRequested)
            {
                eventArgs.Cancel = true;
                return;
            }

            float alreadyCompletedPages = this.CurrentOutputFilePathIndex / (float)this.pageCount;
            this.Progress = alreadyCompletedPages + ((float)eventArgs.Progress.ToDouble() / (100f * this.pageCount));
        }
    }
}
