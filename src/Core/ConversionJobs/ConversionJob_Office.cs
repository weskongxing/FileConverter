// <copyright file="ConversionJob_Office.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    public abstract class ConversionJob_Office : ConversionJob
    {
        protected ConversionJob_Office() : base()
        {
        }

        protected ConversionJob_Office(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        public enum ApplicationName
        {
            None,

            Word,
            Excel,
            PowerPoint
        }

        protected abstract ApplicationName Application
        {
            get;
        }

        protected override bool IsCancelable() => false;

        protected override void Initialize()
        {
            base.Initialize();

            if (!Helpers.IsMicrosoftOfficeApplicationAvailable(this.Application))
            {
                switch (this.Application)
                {
                    case ApplicationName.Word:
                        this.ConversionFailed(Properties.Resources.ErrorMicrosoftWordIsNotAvailable);
                        return;

                    case ApplicationName.PowerPoint:
                        this.ConversionFailed(Properties.Resources.ErrorMicrosoftPowerPointIsNotAvailable);
                        return;

                    case ApplicationName.Excel:
                        this.ConversionFailed(Properties.Resources.ErrorMicrosoftExcelIsNotAvailable);
                        return;

                    default:
                        this.ConversionFailed(Properties.Resources.ErrorMicrosoftOfficeIsNotAvailable);
                        return;
                }
            }
        }

        private System.IO.DirectoryInfo workspace;
        private string pdf;
        protected abstract void ExportPdf(string destination);

        protected override int GetOutputFilesCount()
        {
            if (ConversionPreset.OutputType == OutputType.Pdf) return 1;
            workspace = System.IO.Directory.CreateTempSubdirectory("FileConverter-");
            pdf = System.IO.Path.Combine(workspace.FullName, "document.pdf");
            ExportPdf(pdf);
            ReleaseOfficeApplicationInstanceIfNeeded();
            return ConversionJob_ImageMagick.PdfPages(pdf, Cancellation);
        }

        protected override void Convert()
        {
            if (pdf == null)
            {
                ExportPdf(OutputFilePath);
                ReleaseOfficeApplicationInstanceIfNeeded();
                return;
            }
            var preset = new ConversionPreset("Pdf to image", ConversionPreset, "pdf");
            var render = ConversionJobFactory.Create(preset, pdf);
            render.PropertyChanged += (_, _) => { Progress = render.Progress; UserState = render.UserState; };
            render.PrepareConversion(OutputFilePaths);
            if (render.State == ConversionState.Ready) render.StartConversion();
            if (render.State != ConversionState.Done) ConversionFailed(render.ErrorMessage);
        }

        internal void CleanupOffice()
        {
            try { ReleaseOfficeApplicationInstanceIfNeeded(); }
            finally
            {
                if (workspace != null)
                {
                    try { System.IO.File.Delete(pdf); workspace.Delete(); }
                    catch (System.Exception ex) { Diagnostics.Debug.Log(ex.Message); }
                }
            }
        }

        protected override void OnConversionFailed()
        {
            base.OnConversionFailed();

            this.ReleaseOfficeApplicationInstanceIfNeeded();
        }

        protected abstract void InitializeOfficeApplicationInstanceIfNecessary();

        protected abstract void ReleaseOfficeApplicationInstanceIfNeeded();
    }
}