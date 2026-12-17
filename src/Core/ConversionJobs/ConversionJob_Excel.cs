// <copyright file="ConversionJob_Excel.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using FileConverter.Diagnostics;

    using Excel = NetOffice.ExcelApi;

    public class ConversionJob_Excel : ConversionJob_Office
    {
        private Excel.Workbook document;
        private Excel.Application application;


        public ConversionJob_Excel() : base()
        {
        }

        public ConversionJob_Excel(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        protected override ApplicationName Application => ApplicationName.Excel;

        protected override bool IsCancelable() => false;

        protected override void ExportPdf(string destination)
        {
            this.UserState = Properties.Resources.ConversionStateReadDocument;

            if (!this.TryLoadDocumentIfNecessary())
            {
                throw new System.InvalidOperationException(Properties.Resources.ErrorUnableToUseMicrosoftOffice);
            }

            // Make this document the active document.
            this.document.Activate();

            this.UserState = Properties.Resources.ConversionStateConversion;

            Debug.Log("Convert excel document to pdf.");
            this.document.ExportAsFixedFormat(Excel.Enums.XlFixedFormatType.xlTypePDF, destination);

            Debug.Log($"Close excel document '{this.InputFilePath}'.");
            this.document.Close(false);
            this.document.Dispose();
            this.document = null;

        }

        protected override void InitializeOfficeApplicationInstanceIfNecessary()
        {
            if (this.application != null)
            {
                return;
            }

            // Initialize excel application.
            Diagnostics.Debug.Log("Instantiate excel application via interop.");
            this.application = new Excel.Application
            {
                Visible = false
            };
        }

        protected override void ReleaseOfficeApplicationInstanceIfNeeded()
        {
            if (this.application == null)
            {
                return;
            }

            Diagnostics.Debug.Log("Quit excel application via interop.");
            try
            {
                if (this.document != null)
                {
                    this.document.Close(false);
                    this.document.Dispose();
                    this.document = null;
                }
                this.application.Quit();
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
                Debug.Log($"Load excel document '{this.InputFilePath}'.");

                this.document = this.application.Workbooks.Open(this.InputFilePath, System.Reflection.Missing.Value, true);
            }

            return this.document != null;
        }
    }
}
