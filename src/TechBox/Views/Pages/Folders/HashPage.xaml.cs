using TechBox.ViewModels.Pages.Folders;

namespace TechBox.Views.Pages.Folders
{
    public partial class HashPage : INavigableView<HashViewModel>
    {
        public HashViewModel ViewModel { get; }

        public HashPage(HashViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }
    }
}
