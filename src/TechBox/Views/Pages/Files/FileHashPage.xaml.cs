using TechBox.ViewModels.Pages.Files;

namespace TechBox.Views.Pages.Files
{
    public partial class FileHashPage : INavigableView<FileHashViewModel>
    {
        public FileHashViewModel ViewModel { get; }

        public FileHashPage(FileHashViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;
            InitializeComponent();
        }
    }
}
