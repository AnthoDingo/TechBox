using TechBox.ViewModels.Pages.Folders;

namespace TechBox.Views.Pages.Folders
{
    public partial class AclPage : INavigableView<AclViewModel>
    {
        public AclViewModel ViewModel { get; }

        public AclPage(AclViewModel viewModel)
        {
            ViewModel = viewModel;
            DataContext = this;

            InitializeComponent();
        }

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            await ViewModel.LoadUsersAsync();
        }
    }
}
