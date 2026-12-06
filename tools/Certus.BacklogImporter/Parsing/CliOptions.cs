namespace Certus.BacklogImporter.Parsing;

public sealed record CliParseResult(string Backlog, string Repository, string Project, bool IsValid);

public static class CliOptions
{
    public static CliParseResult Parse(string[] args, string command)
    {
        var backlog = "docs/backlog/certus-backlog.yaml";
        var repository = "MehdiDolati/Certus";
        var project = "Certus";

        for (var i = 0; i < args.Length; i++)
        {
            if (i + 1 >= args.Length)
            {
                return new(backlog, repository, project, false);
            }

            switch (args[i])
            {
                case "--backlog": backlog = args[++i]; break;
                case "--repository": repository = args[++i]; break;
                case "--project": project = args[++i]; break;
                default: return new(backlog, repository, project, false);
            }
        }

        return new(backlog, repository, project, true);
    }
}
