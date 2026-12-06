namespace TechBox.Models.Folders
{
    public class FileHashEntry
    {
        public string RelativePath { get; init; } = string.Empty;
        public long Size { get; init; }
        public string Hash { get; init; } = string.Empty;
        public string Error { get; init; } = string.Empty;

        public string SizeText => SizeNode.FormatSize(Size);
        public string Display => string.IsNullOrEmpty(Error) ? Hash : $"ERROR (excluded): {Error}";
    }
}
