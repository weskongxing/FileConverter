// <copyright file="ConversionJob.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.ComponentModel;
    using System.Threading;
    using System.IO;
    using System.Runtime.CompilerServices;
    

    using FileConverter.Diagnostics;

    public class ConversionJob : INotifyPropertyChanged
    {
        private volatile float progress = 0f;
        private DateTime startTime;
        private volatile ConversionState state = ConversionState.Unknown;
        private string errorMessage = string.Empty;
        private string userState = string.Empty;

        private readonly string initialInputPath;
        private int currentOutputFilePathIndex;

        protected ConversionJob() { }

        public ConversionJob(ConversionPreset conversionPreset, string inputFilePath)
        {
            if (conversionPreset == null)
            {
                throw new ArgumentNullException(nameof(conversionPreset));
            }

            if (string.IsNullOrEmpty(inputFilePath))
            {
                throw new ArgumentNullException(nameof(inputFilePath));
            }

            this.State = ConversionState.Unknown;
            this.initialInputPath = inputFilePath;
            this.InputFilePath = inputFilePath;
            this.ConversionPreset = conversionPreset;
            this.UserState = Properties.Resources.ConversionStatePrepareConversion;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        
        public ConversionPreset ConversionPreset
        {
            get;
            private set;
        }

        public string InputFilePath
        {
            get;
            set;
        }

        public string OutputFilePath
        {
            get
            {
                if (this.OutputFilePaths == null || this.OutputFilePaths.Length == 0)
                {
                    return string.Empty;
                }

                if (this.CurrentOutputFilePathIndex < 0)
                {
                    return this.OutputFilePaths[0];
                }

                if (this.CurrentOutputFilePathIndex >= this.OutputFilePaths.Length)
                {
                    return this.OutputFilePaths[this.OutputFilePaths.Length - 1];
                }

                return this.OutputFilePaths[this.CurrentOutputFilePathIndex];
            }
        }

        public ConversionState State
        {
            get => this.state;

            private set
            {
                this.state = value;
                this.NotifyPropertyChanged();
            }
        }

        public string UserState
        {
            get => this.userState;

            protected set
            {
                this.userState = value;
                this.NotifyPropertyChanged();
            }
        }

        public float Progress
        {
            get => this.progress;

            protected set
            {
                this.progress = value;
                this.NotifyPropertyChanged();
            }
        }

        public DateTime StartTime
        {
            get => this.startTime;

            protected set
            {
                this.startTime = value;
                this.NotifyPropertyChanged();
            }
        }

        public string ErrorMessage
        {
            get => this.errorMessage;

            private set
            {
                this.errorMessage = value;
                this.NotifyPropertyChanged();
            }
        }

        public ConversionFlags StateFlags
        {
            get;
            protected set;
        }

        public bool CanCancel => this.IsCancelable();
        public string[] Outputs => this.OutputFilePaths ?? Array.Empty<string>();

        internal CancellationToken Cancellation { get; set; }
        protected bool CancelIsRequested => Cancellation.IsCancellationRequested;
        private volatile bool committing;

        protected int CurrentOutputFilePathIndex
        {
            get => this.currentOutputFilePathIndex;

            set
            {
                this.currentOutputFilePathIndex = value;
                this.NotifyPropertyChanged(nameof(this.OutputFilePath));
            }
        }

        protected virtual InputPostConversionAction InputPostConversionAction
        {
            get
            {
                if (destinations == null || this.ConversionPreset == null)
                {
                    return InputPostConversionAction.None;
                }

                return this.ConversionPreset.InputPostConversionAction;
            }
        }

        protected virtual bool IsCancelable() => !committing && State is ConversionState.Unknown or ConversionState.Ready or ConversionState.InProgress;

        protected string[] OutputFilePaths
        {
            get;
            private set;
        }

        public virtual bool CanStartConversion(ConversionFlags conversionFlags)
        {
            return (conversionFlags & ConversionFlags.CdDriveExtraction) == 0;
        }

        private static readonly object PublishLock = new();
        private string[] destinations;
        public void PrepareConversion(params string[] outputFilePaths)
        {
            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }

            this.InputFilePath = this.initialInputPath;

            string extension = System.IO.Path.GetExtension(this.initialInputPath);
            extension = extension.Substring(1, extension.Length - 1);
            string extensionCategory = Helpers.GetExtensionCategory(extension);
            if (!Helpers.IsOutputTypeCompatibleWithCategory(this.ConversionPreset.OutputType, extensionCategory))
            {
                this.ConversionFailed(Properties.Resources.ErrorInputTypeIncompatibleWithOutputType);
                return;
            }

            this.OutputFilePaths = outputFilePaths;
            if (this.OutputFilePaths.Length == 0)
            {
                int outputFilesCount = this.GetOutputFilesCount();
                this.OutputFilePaths = new string[outputFilesCount];
                destinations = new string[outputFilesCount];
            }

            for (int index = 0; index < this.OutputFilePaths.Length; index++)
            {
                Cancellation.ThrowIfCancellationRequested();
                if (!string.IsNullOrEmpty(this.OutputFilePaths[index]))
                {
                    // Don't generate a path if it has already been set.
                    continue;
                }

                string path = this.ConversionPreset.GenerateOutputFilePath(this.initialInputPath, index + 1, this.OutputFilePaths.Length);

                if (!PathHelpers.IsPathValid(path))
                {
                    this.ConversionFailed(Properties.Resources.ErrorInvalidOutputPath);
                    Debug.Log($"Invalid output path generated: {path} from input: {this.InputFilePath}.");
                    return;
                }

                // Create output folders that doesn't exist.
                if (!PathHelpers.CreateFolders(path))
                {
                    this.ConversionFailed(Properties.Resources.ErrorFailToCreateOutputPathFolders);
                    return;
                }

                // Make the output path valid.
                try
                {
                    path = PathHelpers.GenerateUniquePath(path, this.OutputFilePaths);
                }
                catch (Exception exception)
                {
                    this.ConversionFailed(Properties.Resources.ErrorFailToGenerateUniqueOutputPath);
                    Debug.Log(exception.Message);
                    return;
                }

                destinations[index] = path;
                this.OutputFilePaths[index] = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),
                    ".fc-" + Guid.NewGuid().ToString("N") + Path.GetExtension(path));
            }

            this.CurrentOutputFilePathIndex = 0;

            // Check if the input file is located on a cd drive.
            if (PathHelpers.IsOnCDDrive(this.InputFilePath))
            {
                this.StateFlags = ConversionFlags.CdDriveExtraction;
            }

            try
            {
                this.Initialize();
            }
            catch (Exception exception)
            {
                this.ConversionFailed(Properties.Resources.ErrorDuringJobInitialization);
                Debug.Log(exception.ToString());
                return;
            }

            if (this.State == ConversionState.Unknown)
            {
                this.State = ConversionState.Ready;
            }

            Debug.Log($"Job initialized: Preset: '{this.ConversionPreset.FullName}' Input: {this.InputFilePath} Output: {this.OutputFilePath}");

            if (this.State != ConversionState.Failed)
            {
                this.UserState = Properties.Resources.ConversionStateInQueue;
            }
        }

        public void StartConversion()
        {
            if (this.ConversionPreset == null)
            {
                throw new Exception("The conversion preset must be valid.");
            }

            if (this.State != ConversionState.Ready)
            {
                throw new Exception("Invalid conversion state.");
            }

            Debug.Log($"Convert file {this.InputFilePath} to {this.OutputFilePath}.");

            this.StartTime = DateTime.Now;
            this.State = ConversionState.InProgress;
            if (this.State==ConversionState.Failed) return;

            try
            {
                Cancellation.ThrowIfCancellationRequested();
                this.Convert();
            }
            catch (Exception exception)
            {
                Debug.Log(exception.ToString());
                this.ConversionFailed(exception.GetBaseException().Message);
            }

            this.StateFlags = ConversionFlags.None;
            // Once publishing starts, finish the transaction including input post-processing.
            committing = true;
            if (CancelIsRequested) this.ConversionFailed(Properties.Resources.ErrorCanceled);
            if (this.State != ConversionState.Failed && (Outputs.Length==0 || !Array.TrueForAll(Outputs,
                path => System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length > 0)))
                this.ConversionFailed(Properties.Resources.ErrorCantFindOutputFiles);

            if (this.State == ConversionState.Failed)
            {
                this.OnConversionFailed();
            }
            else
            {
                int published = 0;
                try
                {
                    if (destinations != null)
                    {
                        lock (PublishLock)
                        {
                            // Keep handles to the exact files we own until the last rename succeeds.
                            using var transaction = new OutputTransaction();
                            for (; published < destinations.Length; published++)
                            {
                                var target = PathHelpers.GenerateUniquePath(destinations[published]);
                                transaction.Move(OutputFilePaths[published], target);
                                OutputFilePaths[published] = target;
                            }
                            transaction.Commit();
                        }
                    }
                    this.OnConversionSucceed();
                }
                catch (Exception ex)
                {
                    bool complete = destinations != null && published == destinations.Length;
                    ConversionFailed((complete ? "Outputs saved; post-processing failed: " : "") + ex.Message);
                    if (destinations != null)
                        for (int i = published; i < destinations.Length; i++)
                            try { File.Delete(OutputFilePaths[i]); }
                            catch (Exception cleanup) { Debug.Log(cleanup.Message); }
                }
            }

            if (this.State == ConversionState.Done && !this.AllOutputFilesExists())
            {
                Debug.LogError(Properties.Resources.ErrorCantFindOutputFiles);
            }
            else if (this.State == ConversionState.Failed && this.AtLeastOneOutputFilesExists())
            {
                Debug.Log(Properties.Resources.ErrorConversionFailedWithOutput);
            }
        }

        protected virtual int GetOutputFilesCount()
        {
            return 1;
        }

        protected virtual void Convert()
        {
        }

        protected virtual void Initialize()
        {
        }

        protected virtual void OnConversionFailed()
        {
            Debug.Log("Conversion Failed.");

            for (int index = 0; index < this.OutputFilePaths.Length; index++)
            {
                string outputFilePath = this.OutputFilePaths[index];
                try
                {
                    if (System.IO.File.Exists(outputFilePath))
                    {
                        System.IO.File.Delete(outputFilePath);
                    }
                }
                catch (Exception exception)
                {
                    Debug.Log($"Can't delete file '{outputFilePath}' after conversion job failure.");
                    Debug.Log($"An exception as been thrown: {exception}.");
                }
            }
        }

        protected virtual void OnConversionSucceed()
        {
            Debug.Log("Conversion Succeed!");

            this.ChangeOutputFileTimestampToMatchOriginal();

            // Apply the input post conversion action.
            switch (this.InputPostConversionAction)
            {
                case InputPostConversionAction.None:
                    break;

                case InputPostConversionAction.MoveInArchiveFolder:
                    string basePath = System.IO.Path.GetDirectoryName(this.initialInputPath);
                    string inputFilename = System.IO.Path.GetFileName(this.initialInputPath);
                    string archivePath = basePath + "\\" + this.ConversionPreset.ConversionArchiveFolderName;
                    if (!System.IO.Directory.Exists(archivePath))
                    {
                        System.IO.Directory.CreateDirectory(archivePath);
                    }

                    string newPath = PathHelpers.GenerateUniquePath(archivePath + "\\" + inputFilename);
                    System.IO.File.Move(this.InputFilePath, newPath);
                    Debug.Log($"Input file moved in archive folder: '{newPath}'");
                    break;

                case InputPostConversionAction.Delete:
                    System.IO.File.Delete(this.InputFilePath);
                    Debug.Log($"Input file deleted: '{this.initialInputPath}'");
                    break;
            }

            Debug.Log(string.Empty);

            this.Progress = 1f;
            this.State = ConversionState.Done;
            this.UserState = Properties.Resources.ConversionStateDone;
            Debug.Log("Conversion Done!");
        }

        protected void ConversionFailed(string exitingMessage)
        {
            Debug.Log($"Fail: {exitingMessage}");

            if (this.State == ConversionState.Failed)
            {
                // Already failed, don't override informations.
                return;
            }

            this.State = ConversionState.Failed;
            this.UserState = Properties.Resources.ConversionStateFailed;
            this.ErrorMessage = exitingMessage;
        }

        protected void NotifyPropertyChanged([CallerMemberName] string propertyName = "")
        {
            if (this.PropertyChanged != null)
            {
                this.PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        private void ChangeOutputFileTimestampToMatchOriginal()
        {
            Debug.Log("Changing output files timestamp to match original timestamp ...");

            var originalFileCreationTime = System.IO.File.GetCreationTimeUtc(this.InputFilePath);
            var originalFileLastAccesTime = System.IO.File.GetLastAccessTimeUtc(this.InputFilePath);
            var originalFileLastWriteTime = System.IO.File.GetLastWriteTimeUtc(this.InputFilePath);
            Debug.Log($"  original timestamp: {originalFileCreationTime}, {originalFileLastAccesTime}, {originalFileLastWriteTime}");

            for (int index = 0; index < this.OutputFilePaths.Length; index++)
            {
                string outputFilePath = this.OutputFilePaths[index];
                try
                {
                    System.IO.File.SetCreationTimeUtc(outputFilePath, originalFileCreationTime);
                    System.IO.File.SetLastAccessTimeUtc(outputFilePath, originalFileLastAccesTime);
                    System.IO.File.SetLastWriteTimeUtc(outputFilePath, originalFileLastWriteTime);
                    Debug.Log($"  output file '{outputFilePath}' timestamp changed");
                }
                catch (Exception exception)
                {
                    Debug.Log($"Can't change timestamp from file '{outputFilePath}'");
                    Debug.Log($"An exception as been thrown: {exception}.");
                }
            }

            Debug.Log("... timestamp matching finished.");
        }

        private bool AllOutputFilesExists()
        {
            for (int index = 0; index < this.OutputFilePaths.Length; index++)
            {
                string outputFilePath = this.OutputFilePaths[index];
                if (!System.IO.File.Exists(outputFilePath))
                {
                    return false;
                }
            }

            return true;
        }

        private bool AtLeastOneOutputFilesExists()
        {
            for (int index = 0; index < this.OutputFilePaths.Length; index++)
            {
                string outputFilePath = this.OutputFilePaths[index];
                if (System.IO.File.Exists(outputFilePath))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
