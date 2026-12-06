using TechBox.Statics;
using System.IO;
using Microsoft.Win32;
using TechBox.Models.Folders;

namespace TechBox.ViewModels.Pages.Folders
{
    public partial class SizeViewModel : ObservableObject
    {
        private CancellationTokenSource? _cts;
        private long _filesCounted;

        [ObservableProperty]
        private string _folderPath = string.Empty;

        [ObservableProperty]
        private bool _isScanning;

        [ObservableProperty]
        private long _filesScanned;

        [ObservableProperty]
        private string _totalSize = string.Empty;

        [ObservableProperty]
        private SizeNode? _root;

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

        [RelayCommand(AllowConcurrentExecutions = true)]
        private async Task StartAsync()
        {
            if (IsScanning)
            {
                _cts?.Cancel();
                return;
            }

            HasError = false;
            string? server = NetworkShare.GetServer(FolderPath);
            if (server is not null)
                await Task.Run(() => NetworkShare.ConnectWithRemoteAdmin(server));

            if (!Directory.Exists(FolderPath))
            {
                ShowError($"Folder not found: {FolderPath}");
                return;
            }

            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _filesCounted = 0;
            IsScanning = true;
            Root = null;
            TotalSize = string.Empty;

            System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            timer.Tick += (s, e) => FilesScanned = Interlocked.Read(ref _filesCounted);
            timer.Start();

            try
            {
                string path = Path.GetFullPath(FolderPath);
                SizeNode root = await Task.Run(() => Scan(new DirectoryInfo(path), null, token), token);
                Root = root;
                TotalSize = root.SizeText;
            }
            catch (OperationCanceledException)
            {
                ShowError("Scan cancelled.");
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                timer.Stop();
                FilesScanned = Interlocked.Read(ref _filesCounted);
                IsScanning = false;
                _cts.Dispose();
                _cts = null;
            }
        }

        private void ShowError(string message)
        {
            ErrorMessage = message;
            HasError = true;
        }

        private SizeNode Scan(DirectoryInfo dir, SizeNode? parent, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            SizeNode node = new SizeNode { Name = dir.Name, FullPath = dir.FullName, IsDirectory = true, Parent = parent };

            EnumerationOptions options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                RecurseSubdirectories = false,
            };

            try
            {
                foreach (FileSystemInfo info in dir.EnumerateFileSystemInfos("*", options))
                {
                    SizeNode child;
                    if (info is DirectoryInfo subDir)
                    {
                        child = Scan(subDir, node, token);
                    }
                    else
                    {
                        child = new SizeNode { Name = info.Name, FullPath = info.FullName, Size = ((FileInfo)info).Length, Parent = node };
                        Interlocked.Increment(ref _filesCounted);
                    }
                    node.Size += child.Size;
                    node.Children.Add(child);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                // Inaccessible directory: keep what was gathered so far.
            }

            node.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
            return node;
        }
    }
}
