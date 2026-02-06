using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace AbletonAnalyzer;

public class AbletonAlsParser: IAbletonParser
{
    private readonly string _tmpPath;

    public AbletonAlsParser(string tmpPath)
    {
        _tmpPath = tmpPath;
    }

    public ProjectSummary Parse(AbletonProjectDirectory projectDirectory)
    {
        var fileToParse = GetLatestProjectFile(projectDirectory);
        if (string.IsNullOrWhiteSpace(fileToParse))
        {
            return new ProjectSummary
            {
                Name = projectDirectory.name,
                AbletonProjectDirectory = projectDirectory,
                BPM = 0,
                Tracks = [],
                AbletonVersion = "Unknown"
            };
        }

        Stream input = null;
        try
        {
            var ext = Path.GetExtension(fileToParse);
            if (ext.Equals(".als", StringComparison.OrdinalIgnoreCase))
            {
                // open compressed file directly (no temp file)
                var fs = File.Open(fileToParse, FileMode.Open, FileAccess.Read, FileShare.Read);
                input = new GZipStream(fs, CompressionMode.Decompress, leaveOpen: false);
            }
            else
            {
                input = File.Open(fileToParse, FileMode.Open, FileAccess.Read, FileShare.Read);
            }

            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                IgnoreComments = true,
                IgnoreWhitespace = true,
                CloseInput = true
            };

            using var reader = XmlReader.Create(input, settings);
            input = null; // ownership passed to reader

            var tracks = new List<Track>();
            string abletonVersion = null;
            int? bpmNullable = null;

            bool insideTempo = false;
            int bestManualDepth = -1;

            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                    continue;

                var name = reader.LocalName;

                if (name == "Ableton" && abletonVersion == null)
                {
                    var creator = reader.GetAttribute("Creator");
                    if (!string.IsNullOrEmpty(creator))
                        abletonVersion = creator;
                }

                if (name == "AudioTrack" || name == "MidiTrack")
                {
                    var idAttr = reader.GetAttribute("Id");
                    if (int.TryParse(idAttr, out var id))
                        tracks.Add(new Track(id));
                    else
                        tracks.Add(new Track(0));
                }

                if (name == "Tempo")
                {
                    insideTempo = true;
                }

                if (insideTempo && name == "Manual")
                {
                    var val = reader.GetAttribute("Value");
                    // reader.Depth is the depth of this element; prefer the deepest Manual under Tempo
                    if (!string.IsNullOrEmpty(val) && reader.Depth >= bestManualDepth)
                    {
                        if (int.TryParse(val, out var parsedBpm))
                        {
                            bpmNullable = parsedBpm;
                            bestManualDepth = reader.Depth;
                        }
                    }
                }
                // handle closing of Tempo element
                if (reader.IsEmptyElement && name == "Tempo")
                {
                    insideTempo = false;
                }
                else if (name == "Tempo" && !reader.IsEmptyElement)
                {
                    // we need to detect the end element later; use a simple check: when reader moves to end elements below it will hit the EndElement node
                    // nothing else required here
                }
                // detect Tempo end to unset insideTempo
                if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "Tempo")
                {
                    insideTempo = false;
                }
            }

            var bpm = bpmNullable ?? 0;

            return new ProjectSummary
            {
                Name = projectDirectory.name,
                AbletonProjectDirectory = projectDirectory,
                BPM = bpm,
                Tracks = tracks.ToArray(),
                AbletonVersion = abletonVersion
            };
        }
        catch (Exception e)
        {
            return new ProjectSummary
            {
                Name = projectDirectory.name,
                AbletonProjectDirectory = projectDirectory,
                BPM = 0,
                Tracks = [],
                AbletonVersion = null
            };
        }
        finally
        {
            input?.Dispose();
        }
    }
    
    private static XElement GetMasterTrackInfo(XDocument xml)
    {
        var liveSet = xml.Root?.Element("LiveSet") ?? xml.Descendants("LiveSet").FirstOrDefault();
        var master = liveSet?.Element("MasterTrack") ?? xml.Descendants("MasterTrack").FirstOrDefault();
        if (master == null)
        {
            Console.WriteLine("MasterTrack not found in the XML.");
            return null;
        }
        return master;
    }

    private static XElement GetMixerFromMasterTrack(XElement masterTrack)
    {
        var deviceChain = masterTrack.Element("DeviceChain") ??
                          masterTrack.Descendants("DeviceChain").FirstOrDefault();
        var mixer = deviceChain?.Element("Mixer") ?? deviceChain?.Descendants("Mixer").FirstOrDefault();
        if (mixer == null)
        {
            Console.WriteLine("Mixer not found in the MasterTrack.");
            return null;
        }
        return mixer;
    }

    private static XElement GetTempoElementFromMixer(XElement mixer)
    {
        // Mixer -> Tempo (may be nested)
        var tempo = mixer.Element("Tempo") ?? mixer.Descendants("Tempo").FirstOrDefault();
        if (tempo == null)
        {
            Console.WriteLine("Tempo element not found in the Mixer.");
        }

        return tempo;
    }

    private static int? GetDeepestManualValue(XElement tempoElement)
    {
        // Find Manual elements with a Value attribute and pick the deepest one
        var manual = tempoElement
            .Descendants("Manual")
            .Where(e => e.Attribute("Value") != null)
            .OrderByDescending(e => e.Ancestors().Count())
            .FirstOrDefault();

        if (manual == null) return null;

        var val = manual.Attribute("Value")?.Value;
        return int.TryParse(val, out var bpm) ? bpm : null;
    }

    private static string GetCreatorVersion(XDocument xml)
    {
        // Prefer the document root if it's the Ableton element
        var root = xml.Root;
        var creatorAttr = root?.Name.LocalName == "Ableton"
            ? root.Attribute("Creator")
            : null;

        // Fallback: find the first Ableton element anywhere and read its Creator attribute
        creatorAttr ??= xml.Descendants("Ableton").Attributes("Creator").FirstOrDefault();

        return creatorAttr?.Value;
    }

    // csharp
    private static Track[] GetTracks(XDocument xml)
    {
        if (xml == null) return Array.Empty<Track>();

        // Prefer LiveSet -> Tracks, otherwise find the first Tracks element anywhere
        var tracksContainer = xml.Root?.Element("LiveSet")?.Element("Tracks")
                              ?? xml.Descendants("Tracks").FirstOrDefault();

        if (tracksContainer == null) return Array.Empty<Track>();

        var audioTrackElements = tracksContainer.Elements("AudioTrack").ToArray();
        var midiTrackElements = tracksContainer.Elements("MidiTrack").ToArray();
        var tracks = new List<Track>(audioTrackElements.Length + midiTrackElements.Length);
        var allTrackElements = audioTrackElements.Concat(midiTrackElements).ToArray();
        
        for (int i = 0; i < allTrackElements.Length; i++)
        {
            var el = allTrackElements[i];
            var idAttr = el.Attribute("Id")?.Value;

            int id;
            if (!int.TryParse(idAttr, out id))
            {
                // fallback to a stable index-based id if the attribute is missing/unparsable
                id = 0;
            }

            tracks.Add(new Track(id));
        }

        return tracks.ToArray();
    }

    private string GetLatestProjectFile(AbletonProjectDirectory projectDirectory)
    {
        var newestFile = "";
        var newestModifiedDateTime = new DateTime();

        foreach (var projectFile in projectDirectory.projectFiles)
        {
            var lastWriteTime = File.GetLastWriteTime(projectFile);
            if (lastWriteTime > newestModifiedDateTime)
            {
                newestFile = projectFile;
                newestModifiedDateTime = lastWriteTime;
            }
        }
        
        return newestFile;
    }
}