namespace TechBox.Models.Files
{
    public class OpenedFile
    {
        public int Id { get; set; }
        public string Path { get; set; } = string.Empty;
        public string User { get; set; } = string.Empty;
        public int Locks { get; set; }
        public string Mode { get; set; } = string.Empty;
    }
}
