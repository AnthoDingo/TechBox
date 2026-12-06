using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using TechBox.Models.Folders;

namespace TechBox.ViewModels.Pages.Folders
{
    public partial class HashViewModel : ObservableObject
    {
        private CancellationTokenSource? _cts;

        public string[] Algorithms { get; } = { "MD5", "SHA1", "SHA256", "SHA384", "SHA512" };

        [ObservableProperty]
        private string _folderPath = string.Empty;

        [ObservableProperty]
        private string _selectedAlgorithm = "SHA256";

        [ObservableProperty]
        private bool _isRunning;

        [ObservableProperty]
        private int _filesProcessed;

        [ObservableProperty]
        private int _filesTotal;

        [ObservableProperty]
        private string _folderHash = string.Empty;

        [ObservableProperty]
        private string _summary = string.Empty;

        [ObservableProperty]
        private List<FileHashEntry> _files = new List<FileHashEntry>();

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        [ObservableProperty]
        private bool _hasError;

        [RelayCommand]
        private void Browse()
        {
            OpenFolderDialog dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() == true)
                FolderPath = dialog.FolderName;
        }

        [RelayCommand]
        private void Copy()
        {
            if (string.IsNullOrEmpty(FolderHash))
                return;
            try
            {
                Clipboard.SetText(FolderHash);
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
            if (!Directory.Exists(FolderPath))
            {
                ShowError($"Folder not found: {FolderPath}");
                return;
            }

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            HashAlgorithmName algorithm = new HashAlgorithmName(SelectedAlgorithm);
            string root = Path.GetFullPath(FolderPath);
            IProgress<int> progress = new Progress<int>(n => FilesProcessed = n);
            IsRunning = true;
            FolderHash = string.Empty;
            Summary = string.Empty;
            Files = new List<FileHashEntry>();
            FilesProcessed = 0;
            FilesTotal = 0;

            try
            {
                List<FileHashEntry> entries = await Task.Run(() => HashFolderAsync(root, algorithm, progress, token), token);
                Files = entries;
                int errors = entries.Count(e => !string.IsNullOrEmpty(e.Error));
                long total = entries.Where(e => string.IsNullOrEmpty(e.Error)).Sum(e => e.Size);
                Summary = $"{entries.Count - errors:N0} files hashed, {SizeNode.FormatSize(total)}"
                    + (errors > 0 ? $" - {errors:N0} unreadable file(s) excluded from folder hash" : string.Empty);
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

        private async Task<List<FileHashEntry>> HashFolderAsync(string root, HashAlgorithmName algorithm, IProgress<int> progress, CancellationToken token)
        {
            EnumerationOptions options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            List<string> relativePaths = Directory.EnumerateFiles(root, "*", options)
                .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
            Application.Current.Dispatcher.Invoke(() => FilesTotal = relativePaths.Count);

            List<FileHashEntry> entries = new List<FileHashEntry>(relativePaths.Count);
            using IncrementalHash folderHash = IncrementalHash.CreateHash(algorithm);
            byte[] buffer = new byte[1024 * 1024];
            for (int i = 0; i < relativePaths.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                string rel = relativePaths[i];
                try
                {
                    using IncrementalHash fileHash = IncrementalHash.CreateHash(algorithm);
                    long size = 0;
                    await using (FileStream stream = new FileStream(Path.Combine(root, rel), FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, true))
                    {
                        int read;
                        while ((read = await stream.ReadAsync(buffer, token)) > 0)
                        {
                            fileHash.AppendData(buffer, 0, read);
                            size += read;
                        }
                    }
                    byte[] digest = fileHash.GetHashAndReset();
                    folderHash.AppendData(Encoding.UTF8.GetBytes(rel));
                    folderHash.AppendData(new byte[] { 0 });
                    folderHash.AppendData(digest);
                    entries.Add(new FileHashEntry { RelativePath = rel, Size = size, Hash = Convert.ToHexString(digest) });
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    entries.Add(new FileHashEntry { RelativePath = rel, Error = ex.Message });
                }
                progress.Report(i + 1);
            }

            string hex = Convert.ToHexString(folderHash.GetHashAndReset());
            Application.Current.Dispatcher.Invoke(() => FolderHash = hex);
            return entries;
        }

        private void ShowError(string message)
        {
            ErrorMessage = message;
            HasError = true;
        }
    }
}
