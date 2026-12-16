// <copyright file="ConversionJob_Ico.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.IO;

    public class ConversionJob_Ico : ConversionJob
    {
        private string intermediateFilePath;
        private ConversionJob pngConversionJob;
        private ConversionJob icoConversionJob;

        public ConversionJob_Ico(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        protected override void Initialize()
        {
            base.Initialize();

            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }

            // Generate intermediate file path.
            string fileName = Path.GetFileName(this.OutputFilePath);
            string tempPath = Path.GetTempPath();
            this.intermediateFilePath = PathHelpers.GenerateUniquePath(tempPath + fileName + ".png");

            // Convert input in png file to send it to ffmpeg for the ico conversion.
            ConversionPreset intermediatePreset = new ConversionPreset("To compatible image", OutputType.Png, this.ConversionPreset.InputTypes.ToArray());
            intermediatePreset.SetSettingsValue(ConversionPreset.ConversionSettingKeys.ImageClampSizePowerOf2, "True");
            intermediatePreset.SetSettingsValue(ConversionPreset.ConversionSettingKeys.ImageMaximumSize, "256");
            this.pngConversionJob = ConversionJobFactory.Create(intermediatePreset, this.InputFilePath);
            this.pngConversionJob.Cancellation = Cancellation;
            this.pngConversionJob.PrepareConversion(this.intermediateFilePath);

            // Convert png file into ico.
            this.icoConversionJob = new ConversionJob_FFMPEG(this.ConversionPreset, this.intermediateFilePath);
            this.icoConversionJob.Cancellation = Cancellation;
            this.icoConversionJob.PrepareConversion(this.OutputFilePath);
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

            Diagnostics.Debug.Log(string.Empty);
            Diagnostics.Debug.Log("Convert image to PNG (intermediate format).");
            this.pngConversionJob.StartConversion();

            if (this.pngConversionJob.State != ConversionState.Done)
            {
                this.ConversionFailed(this.pngConversionJob.ErrorMessage);
                return;
            }

            Diagnostics.Debug.Log(string.Empty);
            Diagnostics.Debug.Log("Convert png intermediate image to ICO.");
            this.icoConversionJob.StartConversion();

            if (this.icoConversionJob.State != ConversionState.Done)
            {
                this.ConversionFailed(this.icoConversionJob.ErrorMessage);
                return;
            }
        }
    }
}
