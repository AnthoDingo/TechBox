using TechBox.ViewModels.Pages.Folders;

namespace TechBox.Views.Pages.Folders
{
    public partial class SizePage : INavigableView<SizeViewModel>
    {
        public SizeViewModel ViewModel { get; }

        public SizePage(SizeViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }
    }
}
