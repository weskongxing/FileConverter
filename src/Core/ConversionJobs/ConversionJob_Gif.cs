// <copyright file="ConversionJob_Gif.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.IO;

    public class ConversionJob_Gif : ConversionJob
    {
        private string intermediateFilePath = string.Empty;
        private ConversionJob pngConversionJob = null;
        private ConversionJob gifConversionJob = null;

        public ConversionJob_Gif(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        protected override void Initialize()
        {
            base.Initialize();

            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }

            string extension = System.IO.Path.GetExtension(this.InputFilePath);
            extension = extension.ToLowerInvariant().Substring(1, extension.Length - 1);

            string inputFilePath = string.Empty;

            // If the output is an image start to convert it into png before send it to ffmpeg.
            if (Helpers.GetExtensionCategory(extension) == Helpers.InputCategoryNames.Image && extension != "png")
            {
                // Generate intermediate file path.
                string fileName = Path.GetFileName(this.OutputFilePath);
                string tempPath = Path.GetTempPath();
                this.intermediateFilePath = PathHelpers.GenerateUniquePath(tempPath + fileName + ".png");

                // Convert input in png file to send it to ffmpeg for the gif conversion.
                ConversionPreset intermediatePreset = new ConversionPreset("To compatible image", OutputType.Png, this.ConversionPreset.InputTypes.ToArray());
                this.pngConversionJob = ConversionJobFactory.Create(intermediatePreset, this.InputFilePath);
                this.pngConversionJob.Cancellation = Cancellation;
                this.pngConversionJob.PrepareConversion(this.intermediateFilePath);

                inputFilePath = this.intermediateFilePath;
            }
            else
            {
                inputFilePath = this.InputFilePath;
            }

            // Convert png file into ico.
            this.gifConversionJob = new ConversionJob_FFMPEG(this.ConversionPreset, inputFilePath);
            this.gifConversionJob.Cancellation = Cancellation;
            this.gifConversionJob.PrepareConversion(this.OutputFilePath);
        }

        protected override void Convert()
        {
            try { ConvertStages(); }
            finally
            {
                if (!string.IsNullOrEmpty(intermediateFilePath)) File.Delete(intermediateFilePath);
            }
        }

        private void ConvertStages()
        {
            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }

            if (pngConversionJob != null)
                pngConversionJob.PropertyChanged += (_, _) => Progress = pngConversionJob.Progress;
            gifConversionJob.PropertyChanged += (_, _) => {
                Progress = gifConversionJob.Progress;
                UserState = gifConversionJob.UserState;
            };

            if (this.pngConversionJob != null)
            {
                this.UserState = Properties.Resources.ConversionStateReadIntputImage;

                Diagnostics.Debug.Log(string.Empty);
                Diagnostics.Debug.Log("Convert image to PNG (intermediate format).");
                this.pngConversionJob.StartConversion();

                if (this.pngConversionJob.State != ConversionState.Done)
                {
                    this.ConversionFailed(this.pngConversionJob.ErrorMessage);
                    return;
                }
            }

            Diagnostics.Debug.Log(string.Empty);
            Diagnostics.Debug.Log("Convert png intermediate image to gif.");
            this.gifConversionJob.StartConversion();

            if (this.gifConversionJob.State != ConversionState.Done)
            {
                this.ConversionFailed(this.gifConversionJob.ErrorMessage);
                return;
            }
        }
    }
}
