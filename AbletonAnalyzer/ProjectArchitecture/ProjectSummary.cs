using System.IO.Compression;
using System.Xml.Linq;

namespace AbletonAnalyzer;

public class ProjectSummary
{
    public string Name { get; init; }
    public AbletonProjectDirectory AbletonProjectDirectory { get; init; }

    public int BPM { get; init; }
    public Track[] Tracks { get; init; }
    public string AbletonVersion { get; init; }

    public override string ToString()
    {
        return $"Project: {Name}, Ableton Version: {AbletonVersion}, BPM: {BPM}, Tracks: {Tracks.Length}";
    }
}