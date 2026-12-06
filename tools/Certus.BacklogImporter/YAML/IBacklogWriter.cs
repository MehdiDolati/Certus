namespace Certus.BacklogImporter.YAML;

public interface IBacklogWriter
{
    void ReplaceIssueNumber(string path, string itemId, int issueNumber);
}
