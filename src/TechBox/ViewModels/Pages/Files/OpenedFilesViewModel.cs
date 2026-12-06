using TechBox.Models.Files;
using TechBox.Statics;

namespace TechBox.ViewModels.Pages.Files
{
    public partial class OpenedFilesViewModel : ObservableObject
    {
        private List<OpenedFile> _allFiles = new List<OpenedFile>();

        [ObservableProperty]
        private string _server = string.Empty;

        [ObservableProperty]
        private string _filter = string.Empty;

        [ObservableProperty]
        private List<OpenedFile> _files = new List<OpenedFile>();

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        [ObservableProperty]
        private bool _hasError;

        partial void OnFilterChanged(string value) => ApplyFilter();

        [RelayCommand]
        private async Task LoadAsync()
        {
            HasError = false;
            if (string.IsNullOrWhiteSpace(Server))
            {
                ShowError("Enter a server name.");
                return;
            }

            IsLoading = true;
            try
            {
                string server = Server.Trim();
                _allFiles = await Task.Run(() =>
                {
                    NetworkShare.ConnectWithRemoteAdmin(server);
                    return NetFileApi.GetOpenedFiles(server);
                });
                ApplyFilter();
            }
            catch (Exception ex)
            {
                ShowError($"Cannot list opened files on {Server}: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task CloseAsync(OpenedFile file)
        {
            if (file is null)
                return;

            MessageBoxResult answer = MessageBox.Show(
                $"Close {file.Path} opened by {file.User}?\nUnsaved changes of the user may be lost.",
                "Close opened file", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes)
                return;

            HasError = false;
            try
            {
                string server = Server.Trim();
                await Task.Run(() =>
                {
                    NetworkShare.ConnectWithRemoteAdmin(server);
                    NetFileApi.CloseFile(server, file.Id);
                });
                _allFiles.Remove(file);
                ApplyFilter();
            }
            catch (Exception ex)
            {
                ShowError($"Cannot close {file.Path}: {ex.Message}");
            }
        }

        private void ApplyFilter()
        {
            Files = string.IsNullOrWhiteSpace(Filter)
                ? _allFiles.ToList()
                : _allFiles.Where(f => f.Path.Contains(Filter, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private void ShowError(string message)
        {
            ErrorMessage = message;
            HasError = true;
        }
    }
}
