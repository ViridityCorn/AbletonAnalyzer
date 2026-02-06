using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Compression;

namespace AbletonAnalyzer;

public class Analyzer
{
    private const string tmpPath = @"F:\gh\AbletonAnalyzer\AbletonAnalyzer\tmp";
    private const string workspacePath = @"H:\Musikproduktion\Projekter\Egne Projekter";
    private readonly int maxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1);

    public Analyzer()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        var projects = GetProjects(workspacePath);
        if (projects.Count == 0)
        {
            Console.WriteLine("No projects found.");
            return;
        }

        IAbletonParser abletonParser = new AbletonAlsParser(tmpPath);
        var summaries = new ConcurrentBag<ProjectSummary>();

        var options = new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism };

        Parallel.ForEach(projects, options, project =>
        {
            try
            {
                var summary = abletonParser.Parse(project);
                summaries.Add(summary);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Error parsing project `{project.name}`: {e.Message}");
            }
        });

        var orderedEnumerable = summaries.OrderByDescending(s => s.AbletonProjectDirectory.modifiedAt);

        foreach (var summary in orderedEnumerable)
            Console.WriteLine(summary.ToString());
        stopwatch.Stop();
        Console.WriteLine($"Analysis completed in {stopwatch.ElapsedMilliseconds} ms.");
    }

    

    private List<AbletonProjectDirectory> GetProjects(string searchPath)
    {
        var actualProjects = new List<AbletonProjectDirectory>();
        
        if (!Directory.Exists(searchPath))
            return actualProjects;

        string[] potentialProjects;
        try
        {
            potentialProjects = Directory.GetDirectories(searchPath);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error accessing directory '{searchPath}': {e.Message}");
            return actualProjects;
        }
        

        foreach (var potentialProject in potentialProjects)
        {

            try
            {
                if (!Directory.Exists(potentialProject))
                    continue;

                var projectFiles = Directory.GetFiles(potentialProject, "*.als", SearchOption.TopDirectoryOnly);
                if (projectFiles.Length > 0)
                    actualProjects.Add(new AbletonProjectDirectory(potentialProject));
            }
            catch (DirectoryNotFoundException e)
            {
                Console.WriteLine("Directory not found: " + e);
            }catch(UnauthorizedAccessException e)
            {
                Console.WriteLine("Unauthorized access: " + e);
            } catch (Exception e)
            {
                Console.WriteLine("Exception" + e);
            }
        }

        return actualProjects;
    }
}