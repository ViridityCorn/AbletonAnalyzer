namespace AbletonAnalyzer;

public interface IAbletonParser
{
    ProjectSummary Parse(AbletonProjectDirectory projectDirectory);
}