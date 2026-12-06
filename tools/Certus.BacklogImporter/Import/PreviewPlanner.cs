using Certus.BacklogImporter.Models;
using Certus.BacklogImporter.Validation;
using Certus.BacklogImporter.Reporting;

namespace Certus.BacklogImporter.Import;

public sealed class PreviewPlanner
{
    public ImportReport Build(BacklogDocument document)
    {
        var report = new ImportReport();
        foreach (var item in document.Items)
        {
            var errors = BacklogValidator.ValidateItem(document, item);
            report.Items.Add(new ImportPlanItem
            {
                Item = item,
                Classification = errors.Count == 0 ? ImportClassification.CREATE : ImportClassification.INVALID,
                FailureCause = errors.Count == 0 ? null : string.Join("; ", errors)
            });
        }
        return report;
    }
}
