using System.Security.AccessControl;

namespace TechBox.Models.Folders
{
    public partial class AclEntry : ObservableObject
    {
        public string Identity { get; init; } = string.Empty;
        public string Sid { get; init; } = string.Empty;
        public AccessControlType Type { get; init; }
        public FileSystemRights Rights { get; init; }
        public string RightsText { get; init; } = string.Empty;
        public bool IsInherited { get; init; }
        public InheritanceFlags Inheritance { get; init; }
        public PropagationFlags Propagation { get; init; }

        // "Allow" / "Deny" when this entry matched the tested identity, empty otherwise.
        [ObservableProperty]
        private string _match = string.Empty;
    }
}
