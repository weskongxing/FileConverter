// <copyright file="ConversionJob_Word.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    using FileConverter.Diagnostics;

    using Word = NetOffice.WordApi;

    public class ConversionJob_Word : ConversionJob_Office
    {
        private Word.Document document;
        private Word.Application application;


        public ConversionJob_Word() : base()
        {
        }

        public ConversionJob_Word(ConversionPreset conversionPreset, string inputFilePath) : base(conversionPreset, inputFilePath)
        {
        }

        protected override ApplicationName Application => ApplicationName.Word;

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

            Debug.Log("Convert word document to pdf.");
            // this.document.ExportAsFixedFormat(destination,Word.WdExportFormat.wdExportFormatPDF);
            this.document.ExportAsFixedFormat(destination,
                Word.Enums.WdExportFormat.wdExportFormatPDF, 
                false, 
                Word.Enums.WdExportOptimizeFor.wdExportOptimizeForPrint, 
                Word.Enums.WdExportRange.wdExportAllDocument, 
                1, 1, 
                Word.Enums.WdExportItem.wdExportDocumentContent, 
                true, 
                true, 
                Word.Enums.WdExportCreateBookmarks.wdExportCreateHeadingBookmarks, 
                true);

            Debug.Log($"Close word document '{this.InputFilePath}'.");
            this.document.Close(Word.Enums.WdSaveOptions.wdDoNotSaveChanges);
            this.document.Dispose();
            this.document = null;

        }

        protected override void InitializeOfficeApplicationInstanceIfNecessary()
        {
            if (this.application != null)
            {
                return;
            }

            // Initialize word application.
            Debug.Log("Instantiate word application via interop.");
            this.application = new Word.Application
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

            Diagnostics.Debug.Log("Quit word application via interop.");
            try
            {
                if (this.document != null)
                {
                    this.document.Close(Word.Enums.WdSaveOptions.wdDoNotSaveChanges);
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
                Debug.Log($"Load word document '{this.InputFilePath}'.");

                this.document = this.application.Documents.Open(this.InputFilePath, System.Reflection.Missing.Value, true);
            }

            return this.document != null;
        }
    }
}
