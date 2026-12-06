using TechBox.Statics;
using System.Collections.ObjectModel;
using System.DirectoryServices;
using System.DirectoryServices.AccountManagement;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using TechBox.Models.Folders;
using TechBox.Services.Contracts;

namespace TechBox.ViewModels.Pages.Folders
{
    public partial class AclViewModel : ObservableObject
    {
        private readonly IActiveDirectory _activeDirectory;
        private bool _usersLoaded;

        [ObservableProperty] private string _folderPath = string.Empty;
        [ObservableProperty] private string _owner = string.Empty;
        [ObservableProperty] private ObservableCollection<AclEntry> _entries = new ObservableCollection<AclEntry>();
        [ObservableProperty] private List<string> _users = new List<string>();
        [ObservableProperty] private string _userName = string.Empty;
        [ObservableProperty] private string _groupName = string.Empty;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _resultTitle = string.Empty;
        [ObservableProperty] private string _resultSummary = string.Empty;
        [ObservableProperty] private string _resultDetails = string.Empty;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private bool _hasError;

        public AclViewModel(IActiveDirectory activeDirectory)
        {
            _activeDirectory = activeDirectory;
        }

        public async Task LoadUsersAsync()
        {
            if (_usersLoaded)
                return;
            try
            {
                IEnumerable<string> users = await _activeDirectory.GetAllUsersAsync();
                Users = users.ToList();
                _usersLoaded = true;
            }
            catch (Exception ex)
            {
                ShowError($"Unable to load AD users: {ex.Message}");
            }
        }

        [RelayCommand]
        private void Browse()
        {
            OpenFolderDialog dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() == true)
                FolderPath = dialog.FolderName;
        }

        [RelayCommand]
        private async Task AnalyseAsync()
        {
            HasError = false;
            ClearResult();
            string path = FolderPath.Trim();
            IsBusy = true;
            try
            {
                (string owner, List<AclEntry> entries) = await Task.Run(() =>
                {
                    string? server = NetworkShare.GetServer(path);
                    if (server is not null)
                        NetworkShare.ConnectWithRemoteAdmin(server);
                    return ReadAcl(path);
                });
                Owner = owner;
                Entries = new ObservableCollection<AclEntry>(entries);
            }
            catch (Exception ex)
            {
                Owner = string.Empty;
                Entries = new ObservableCollection<AclEntry>();
                ShowError(ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task TestUserAsync() => await TestAsync(UserName, true);

        [RelayCommand]
        private async Task TestGroupAsync() => await TestAsync(GroupName, false);

        private async Task TestAsync(string name, bool isUser)
        {
            HasError = false;
            ClearResult();
            name = name.Trim();
            if (name.Length == 0)
            {
                ShowError(isUser ? "Enter a user." : "Enter a group.");
                return;
            }
            if (Entries.Count == 0)
            {
                ShowError("Analyse a folder first.");
                return;
            }

            IsBusy = true;
            try
            {
                HashSet<string> sids = await Task.Run(() => CollectSids(name, isUser));
                FileSystemRights allow = 0;
                FileSystemRights deny = 0;
                List<string> lines = new List<string>();
                foreach (AclEntry entry in Entries)
                {
                    // Only entries that apply to the folder itself count (InheritOnly ones target children).
                    bool matches = sids.Contains(entry.Sid) && (entry.Propagation & PropagationFlags.InheritOnly) == 0;
                    entry.Match = matches ? entry.Type.ToString() : string.Empty;
                    if (!matches)
                        continue;
                    if (entry.Type == AccessControlType.Allow)
                        allow |= entry.Rights;
                    else
                        deny |= entry.Rights;
                    lines.Add($"{entry.Type}: {entry.Identity} -> {entry.RightsText}");
                }

                FileSystemRights effective = allow & ~deny;
                bool hasAccess = (effective & FileSystemRights.ReadData) != 0 || (effective & FileSystemRights.WriteData) != 0;
                ResultTitle = $"{name}: {(hasAccess ? "has access" : "no access")}";
                ResultSummary = Summarize(effective);
                ResultDetails = $"Flags: {(effective == 0 ? "none" : effective.ToString())}\n\nMatching entries:\n"
                    + (lines.Count == 0 ? "(none)" : string.Join("\n", lines));
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private static (string, List<AclEntry>) ReadAcl(string path)
        {
            DirectoryInfo dir = new DirectoryInfo(path);
            if (!dir.Exists)
                throw new DirectoryNotFoundException($"Folder not found: {path}");

            DirectorySecurity security = dir.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
            IdentityReference? ownerSid = security.GetOwner(typeof(SecurityIdentifier));
            string owner = ownerSid is null ? "(unknown)" : Translate((SecurityIdentifier)ownerSid);

            List<AclEntry> entries = new List<AclEntry>();
            // Read by SID, then translate ourselves so unresolvable SIDs show the raw SID string.
            foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
            {
                SecurityIdentifier sid = (SecurityIdentifier)rule.IdentityReference;
                entries.Add(new AclEntry
                {
                    Identity = Translate(sid),
                    Sid = sid.Value,
                    Type = rule.AccessControlType,
                    Rights = rule.FileSystemRights,
                    RightsText = Summarize(rule.FileSystemRights),
                    IsInherited = rule.IsInherited,
                    Inheritance = rule.InheritanceFlags,
                    Propagation = rule.PropagationFlags
                });
            }
            return (owner, entries);
        }

        private static string Translate(SecurityIdentifier sid)
        {
            try
            {
                return sid.Translate(typeof(NTAccount)).Value;
            }
            catch (IdentityNotMappedException)
            {
                return sid.Value;
            }
        }

        // ponytail: domain token only; local groups of the file server and share permissions are not evaluated.
        private static HashSet<string> CollectSids(string name, bool isUser)
        {
            HashSet<string> sids = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                new SecurityIdentifier(WellKnownSidType.WorldSid, null).Value
            };

            using PrincipalContext context = new PrincipalContext(ContextType.Domain);
            using Principal? principal = isUser
                ? UserPrincipal.FindByIdentity(context, IdentityType.SamAccountName, name)
                : GroupPrincipal.FindByIdentity(context, IdentityType.SamAccountName, name);
            if (principal is null)
                throw new InvalidOperationException($"{(isUser ? "User" : "Group")} not found in AD: {name}");

            sids.Add(principal.Sid.Value);
            if (isUser)
                sids.Add(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null).Value);

            // tokenGroups = transitive security groups (includes primary group, e.g. Domain Users).
            DirectoryEntry entry = (DirectoryEntry)principal.GetUnderlyingObject();
            entry.RefreshCache(new string[] { "tokenGroups" });
            foreach (object value in entry.Properties["tokenGroups"])
                sids.Add(new SecurityIdentifier((byte[])value, 0).Value);

            if (isUser)
                sids.Add(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null).Value); // Domain Users is in BUILTIN\Users on member servers by default
            return sids;
        }

        private static string Summarize(FileSystemRights rights)
        {
            if ((rights & FileSystemRights.FullControl) == FileSystemRights.FullControl) return "Full control";
            if ((rights & FileSystemRights.Modify) == FileSystemRights.Modify) return "Modify";
            bool read = (rights & FileSystemRights.ReadAndExecute) == FileSystemRights.ReadAndExecute
                        || (rights & FileSystemRights.Read) == FileSystemRights.Read;
            bool write = (rights & FileSystemRights.Write) == FileSystemRights.Write;
            if (read && write) return "Read + Write";
            if (read) return (rights & FileSystemRights.ExecuteFile) != 0 ? "Read & execute" : "Read";
            if (write) return "Write";
            if (rights == 0) return "None";
            return $"Special ({rights})";
        }

        private void ClearResult()
        {
            ResultTitle = ResultSummary = ResultDetails = string.Empty;
            foreach (AclEntry entry in Entries)
                entry.Match = string.Empty;
        }

        private void ShowError(string message)
        {
            ErrorMessage = message;
            HasError = true;
        }
    }
}
