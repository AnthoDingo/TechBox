using System.IO;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace TechBox.ViewModels.Pages.Files
{
    public partial class FileHashViewModel : ObservableObject
    {
        private CancellationTokenSource? _cts;

        public string[] Algorithms { get; } = { "MD5", "SHA1", "SHA256", "SHA384", "SHA512" };

        [ObservableProperty]
        private string _filePath = string.Empty;

        [ObservableProperty]
        private string _selectedAlgorithm = "SHA256";

        [ObservableProperty]
        private bool _isRunning;

        [ObservableProperty]
        private double _progress;

        [ObservableProperty]
        private string _fileHash = string.Empty;

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        [ObservableProperty]
        private bool _hasError;

        [RelayCommand]
        private void Browse()
        {
            OpenFileDialog dialog = new OpenFileDialog();
            if (dialog.ShowDialog() == true)
                FilePath = dialog.FileName;
        }

        [RelayCommand]
        private void Copy()
        {
            if (string.IsNullOrEmpty(FileHash))
                return;
            try
            {
                Clipboard.SetText(FileHash);
            }
            catch (Exception ex)
            {
                ShowError($"Copy failed: {ex.Message}");
            }
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task ComputeAsync()
        {
            if (IsRunning)
            {
                _cts?.Cancel();
                return;
            }

            HasError = false;
            if (!File.Exists(FilePath))
            {
                ShowError($"File not found: {FilePath}");
                return;
            }

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            HashAlgorithmName algorithm = new HashAlgorithmName(SelectedAlgorithm);
            string path = FilePath;
            IProgress<double> progress = new Progress<double>(p => Progress = p);
            IsRunning = true;
            FileHash = string.Empty;
            Progress = 0;

            try
            {
                FileHash = await Task.Run(() => HashFileAsync(path, algorithm, progress, token), token);
            }
            catch (OperationCanceledException)
            {
                ShowError("Hash cancelled.");
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                IsRunning = false;
                _cts.Dispose();
                _cts = null;
            }
        }

        private static async Task<string> HashFileAsync(string path, HashAlgorithmName algorithm, IProgress<double> progress, CancellationToken token)
        {
            using IncrementalHash hash = IncrementalHash.CreateHash(algorithm);
            byte[] buffer = new byte[1024 * 1024];
            await using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, true);
            long length = Math.Max(stream.Length, 1);
            long done = 0;
            int read;
            while ((read = await stream.ReadAsync(buffer, token)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                done += read;
                progress.Report(100.0 * done / length);
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }

        private void ShowError(string message)
        {
            ErrorMessage = message;
            HasError = true;
        }
    }
}
