using TechBox.ViewModels.Pages.Files;

namespace TechBox.Views.Pages.Files
{
    public partial class OpenedFilesPage : INavigableView<OpenedFilesViewModel>
    {
        public OpenedFilesViewModel ViewModel { get; }

        public OpenedFilesPage(OpenedFilesViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;
            InitializeComponent();
        }
    }
}
