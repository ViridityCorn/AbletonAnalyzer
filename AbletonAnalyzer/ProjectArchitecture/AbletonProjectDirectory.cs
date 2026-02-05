namespace AbletonAnalyzer;

public class AbletonProjectDirectory
{
    public string name { get; }
    public string path { get; private set; }
    public string[] projectFiles { get; }
    public DateTime createdAt { get; }
    public DateTime modifiedAt { get; }
    
    public AbletonProjectDirectory(string path)
    {
        this.path = path;

        if (!Directory.Exists(path))
        {
            projectFiles = [];
            return;
        }

        try
        {
            projectFiles = Directory.GetFiles(path, "*.als", SearchOption.TopDirectoryOnly);
        }
        catch
        {
            projectFiles = [];
        }
        
        name = Path.GetFileName(path);
        createdAt = Directory.GetCreationTime(path);
        modifiedAt = Directory.GetLastWriteTime(path);
    }

    public override string ToString()
    {
        return $"'{name}' - Created: {createdAt}, Modified: {modifiedAt}, Files: {projectFiles.Length}";
    }
    
    
}