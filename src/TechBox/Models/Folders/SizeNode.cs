namespace TechBox.Models.Folders
{
    public class SizeNode
    {
        public string Name { get; init; } = string.Empty;
        public string FullPath { get; init; } = string.Empty;
        public bool IsDirectory { get; init; }
        public long Size { get; set; }
        public SizeNode? Parent { get; init; }
        public List<SizeNode> Children { get; } = new List<SizeNode>();

        public string SizeText => FormatSize(Size);

        public static string FormatSize(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB", "PB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            return $"{value:0.##} {units[unit]}";
        }
    }
}
