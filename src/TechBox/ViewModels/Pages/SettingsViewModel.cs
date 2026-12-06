// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Leszek Pomianowski and WPF UI Contributors.
// All Rights Reserved.

using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Text.Json;
using TechBox.Models.ActiveDirectory;
using TechBox.Services.Contracts;
using TechBox.Controls;
using TechBox.Databases;
using TechBox.Models;
using TechBox.PluginContract;
using TechBox.Statics;
using TechBox.Views.Windows;

namespace TechBox.ViewModels.Pages
{
    public partial class SettingsViewModel : ObservableObject, INavigationAware
	{
        private readonly IReadOnlyList<ITechBoxPlugin> _plugins;
        private readonly IActiveDirectory _activeDirectory;

        public SettingsViewModel(IReadOnlyList<ITechBoxPlugin> plugins, IActiveDirectory activeDirectory)
        {
            _plugins = plugins;
            _activeDirectory = activeDirectory;
        }

        private bool _isInitialized = false;
        private SQLiteContext _context = new SQLiteContext();
        private Setting _theme;
        private Setting _backupPathSetting;
        private Setting _ldapPathSetting;
        private Setting _remoteAdminUsernameSetting;
        private Setting _remoteAdminPasswordSetting;

        [ObservableProperty]
        private string _appVersion = String.Empty;

        /// <summary>License TechBox itself is distributed under, as its LICENSE file states.</summary>
        public string License => "GNU General Public License v3.0";

        public string LicenseUrl => "https://www.gnu.org/licenses/gpl-3.0.html";

        /// <summary>
        /// Third parties whose licenses apply to what ships alongside TechBox. Short on purpose: the
        /// full texts live with the packages themselves.
        /// </summary>
        public string ThirdPartyNotice =>
            "Uses WPF-UI and the .NET libraries it depends on, distributed under their own licenses (MIT for WPF-UI).";

        /// <summary>Plugins loaded at startup, empty when the Plugins folder holds none.</summary>
        [ObservableProperty]
        private IEnumerable<LoadedPlugin> _loadedPlugins = new List<LoadedPlugin>();

        [ObservableProperty]
        private bool _hasPlugins;

        [ObservableProperty]
        private Wpf.Ui.Appearance.ApplicationTheme _currentTheme = Wpf.Ui.Appearance.ApplicationTheme.Unknown;

        [ObservableProperty]
        private string _backupPath = string.Empty;

        [ObservableProperty]
        private string _ldapPath = string.Empty;

        [ObservableProperty]
        private string _remoteAdminUsername = string.Empty;

        [ObservableProperty]
        private string _remoteAdminPassword = string.Empty;

        [ObservableProperty]
        private ObservableCollection<ComputerSearchScope> _searchScopes = new ObservableCollection<ComputerSearchScope>();

        public Task OnNavigatedFromAsync() => Task.CompletedTask;

        public async Task OnNavigatedToAsync()
        {
            if (!_isInitialized)
                InitializeViewModel();
        }

        private void InitializeViewModel()
        {
            
            AppVersion = $"TechBox - {GetAssemblyVersion()}";

            LoadedPlugins = _plugins.Select(DescribePlugin).ToList();
            HasPlugins = LoadedPlugins.Any();

			SCCMActions = _context.SCCMActions.Where(s => !string.IsNullOrEmpty(s.Name)).ToList();

            _backupPathSetting = _context.Settings.FirstOrDefault(s => s.Name == "backup_path");
            BackupPath = _backupPathSetting?.Value ?? string.Empty;

            _ldapPathSetting = _context.Settings.FirstOrDefault(s => s.Name == "ldap_path");
            LdapPath = _ldapPathSetting?.Value ?? string.Empty;

            string? scopesJson = _context.Settings.FirstOrDefault(s => s.Name == ComputerSearchScope.SettingName)?.Value;
            if (!string.IsNullOrWhiteSpace(scopesJson))
                SearchScopes = new ObservableCollection<ComputerSearchScope>(JsonSerializer.Deserialize<List<ComputerSearchScope>>(scopesJson) ?? new List<ComputerSearchScope>());

            _remoteAdminUsernameSetting = _context.Settings.FirstOrDefault(s => s.Name == "remote_admin_username");
            RemoteAdminUsername = _remoteAdminUsernameSetting?.Value ?? string.Empty;

            _remoteAdminPasswordSetting = _context.Settings.FirstOrDefault(s => s.Name == "remote_admin_password");
            RemoteAdminPassword = Security.Unprotect(_remoteAdminPasswordSetting?.Value ?? string.Empty);

            //_theme = _context.Settings.First(s => s.Name == "theme");
            //switch (_theme.Value)
            //{
            //    case "Unknown":
            //        CurrentTheme = Wpf.Ui.Appearance.ApplicationTheme.Unknown;
            //        break;
            //    case "Light":
            //        CurrentTheme = Wpf.Ui.Appearance.ApplicationTheme.Light;
            //        break;
            //    case "Dark":
            //        CurrentTheme = Wpf.Ui.Appearance.ApplicationTheme.Dark;
            //        break;
            //}
			//CurrentTheme = Wpf.Ui.Appearance.Theme.GetAppTheme();
			//CurrentTheme = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme();

			_isInitialized = true;
        }

        /// <summary>
        /// Describes a plugin from the assembly it was loaded from. A plugin loaded from memory has
        /// no location, hence the fallback on the assembly's simple name.
        /// </summary>
        private static LoadedPlugin DescribePlugin(ITechBoxPlugin plugin)
        {
            System.Reflection.AssemblyName assemblyName = plugin.GetType().Assembly.GetName();
            string location = plugin.GetType().Assembly.Location;

            return new LoadedPlugin(
                plugin.Name,
                assemblyName.Version?.ToString() ?? string.Empty,
                string.IsNullOrEmpty(location)
                    ? $"{assemblyName.Name}.dll"
                    : System.IO.Path.GetFileName(location));
        }

        private string GetAssemblyVersion()
        {
            return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                ?? String.Empty;
        }

        [RelayCommand]
        private void OnChangeTheme(string parameter)
        {
            Wpf.Ui.Appearance.ApplicationTheme theme;
            switch (parameter)
            {
                default:
                case "theme_system":
                    theme = Wpf.Ui.Appearance.ApplicationTheme.Unknown;                   
                    break;
                case "theme_light":
                    theme = Wpf.Ui.Appearance.ApplicationTheme.Light;
                    break;

                case "theme_dark":
                    theme = Wpf.Ui.Appearance.ApplicationTheme.Dark;
                    break;
            }

            if (CurrentTheme == theme)
                return;

			Wpf.Ui.Appearance.ApplicationThemeManager.Apply(theme);
			CurrentTheme = theme;
            _theme.Value = theme.ToString();
            _context.SaveChangesAsync();
		}

        [ObservableProperty]
        private IEnumerable<SCCMAction> _sCCMActions;


        [RelayCommand]
        private void SCCMActionToggle(SCCMAction action)
        {
            using (SQLiteContext db = new SQLiteContext())
            {
                db.Attach(action);
                db.Entry(action)
                    .Property(a => a.IsEnabled)
                    .IsModified = true;

                db.SaveChanges();
            }

            CCMCard.InvalidateActionsCache();
        }

        [RelayCommand]
        private void SaveBackupPath()
        {
            if (_backupPathSetting is null)
                return;

            _backupPathSetting.Value = BackupPath;
            _context.SaveChanges();
        }

        [RelayCommand]
        private void BrowseBackupPath()
        {
            OpenFolderDialog dialog = new OpenFolderDialog();
            if (dialog.ShowDialog() == true)
            {
                BackupPath = dialog.FolderName;
                SaveBackupPath();
            }
        }

        [RelayCommand]
        private void SaveLdapPath()
        {
            if (_ldapPathSetting is null)
                return;

            _ldapPathSetting.Value = LdapPath;
            _context.SaveChanges();
            _activeDirectory.SetLdapPath(LdapPath);
        }

        [RelayCommand]
        private void AddSearchScope()
        {
            AdExplorerWindow window = new(LdapPath)
            {
                Owner = Application.Current.MainWindow
            };

            if (window.ShowDialog() == true && window.ViewModel.SelectedNode is not null)
            {
                SearchScopes.Add(new ComputerSearchScope { Path = window.ViewModel.SelectedNode.Path, Filter = "*" });
                SaveSearchScopes();
            }
        }

        [RelayCommand]
        private void RemoveSearchScope(ComputerSearchScope scope)
        {
            SearchScopes.Remove(scope);
            SaveSearchScopes();
        }

        [RelayCommand]
        private void SaveSearchScopes()
        {
            // Created on demand: no migration needed for this key/value row.
            Setting? setting = _context.Settings.FirstOrDefault(s => s.Name == ComputerSearchScope.SettingName);
            if (setting is null)
            {
                setting = new Setting { Name = ComputerSearchScope.SettingName };
                _context.Settings.Add(setting);
            }

            setting.Value = JsonSerializer.Serialize(SearchScopes);
            _context.SaveChanges();
            _activeDirectory.ReloadSearchScopes();
        }

        [RelayCommand]
        private void BrowseLdapPath()
        {
            AdExplorerWindow window = new(LdapPath)
            {
                Owner = Application.Current.MainWindow
            };

            if (window.ShowDialog() == true && window.ViewModel.SelectedNode is not null)
            {
                // ActiveDirectoryService binds a DirectoryEntry directly from this value, so it must be
                // a full ADsPath ("LDAP://...") and not a bare distinguished name.
                LdapPath = window.ViewModel.SelectedNode.Path;
                SaveLdapPath();
            }
        }

        [RelayCommand]
        private void SaveRemoteAdminCredentials()
        {
            if (_remoteAdminUsernameSetting is null || _remoteAdminPasswordSetting is null)
                return;

            _remoteAdminUsernameSetting.Value = RemoteAdminUsername;
            // DPAPI-encrypted (CurrentUser scope) - only readable by this Windows account on this machine.
            _remoteAdminPasswordSetting.Value = Security.Protect(RemoteAdminPassword);
            _context.SaveChanges();
        }
	}
}
