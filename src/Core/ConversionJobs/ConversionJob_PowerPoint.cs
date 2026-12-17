// <copyright file="ConversionJob_PowerPoint.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using FileConverter.Diagnostics;

    using PowerPoint = NetOffice.PowerPointApi;

    public class ConversionJob_PowerPoint : ConversionJob_Office
    {
        private PowerPoint.Presentation document;
        private PowerPoint.Application application;


        public ConversionJob_PowerPoint() : base()
        {
        }

        public ConversionJob_PowerPoint(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        protected override ApplicationName Application => ApplicationName.PowerPoint;

        protected override bool IsCancelable() => false;

        protected override void ExportPdf(string destination)
        {
            this.UserState = Properties.Resources.ConversionStateReadDocument;

            if (!this.TryLoadDocumentIfNecessary())
            {
                throw new System.InvalidOperationException(Properties.Resources.ErrorUnableToUseMicrosoftOffice);
            }

            this.UserState = Properties.Resources.ConversionStateConversion;

            Debug.Log("Convert PowerPoint document to pdf.");
            // SaveCopyAs avoids the optional PrintRange parameter that fails with DISP_E_TYPEMISMATCH.
            this.document.SaveCopyAs(destination, PowerPoint.Enums.PpSaveAsFileType.ppSaveAsPDF);

            Debug.Log($"Close PowerPoint document '{this.InputFilePath}'.");
            this.document.Close();
            this.document.Dispose();
            this.document = null;

        }

        protected override void InitializeOfficeApplicationInstanceIfNecessary()
        {
            if (this.application != null)
            {
                return;
            }

            // Initialize PowerPoint application.
            Debug.Log("Instantiate PowerPoint application via interop.");
            this.application = new PowerPoint.Application();
        }

        protected override void ReleaseOfficeApplicationInstanceIfNeeded()
        {
            if (this.application == null)
            {
                return;
            }

            Diagnostics.Debug.Log("Release PowerPoint application via interop.");
            try
            {
                if (this.document != null)
                {
                    this.document.Close();
                    this.document.Dispose();
                    this.document = null;
                }
                // PowerPoint shares its COM server. Release our references without quitting the user session.
            }
            finally
            {
                this.application.Dispose();
                this.application = null;
            }
        }

        private bool TryLoadDocumentIfNecessary()
        {
            try
            {
                this.InitializeOfficeApplicationInstanceIfNecessary();
            }
            catch (Exception exception)
            {
                Debug.Log(exception.ToString());
                Debug.Log("Failed to initialize office application.");
            }

            if (this.application == null)
            {
                return false;
            }

            if (this.document == null)
            {
                Debug.Log($"Load PowerPoint document '{this.InputFilePath}'.");

                this.document = this.application.Presentations.Open(this.InputFilePath, readOnly: NetOffice.OfficeApi.Enums.MsoTriState.msoTrue, untitled: NetOffice.OfficeApi.Enums.MsoTriState.msoFalse, withWindow: NetOffice.OfficeApi.Enums.MsoTriState.msoFalse);
            }

            return this.document != null;
        }
    }
}
