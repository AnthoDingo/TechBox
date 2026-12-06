namespace TechBox.Models.ActiveDirectory
{
    /// <summary>An OU searched for computers, restricted to objects whose cn matches <see cref="Filter"/> (LDAP wildcards, e.g. "PC-*").</summary>
    public class ComputerSearchScope
    {
        /// <summary>Settings row holding the extra scopes as JSON (the initial OU is "ldap_path" with filter "*").</summary>
        public const string SettingName = "computer_search_scopes";

        public string Path { get; set; } = string.Empty;
        public string Filter { get; set; } = "*";
    }
}
