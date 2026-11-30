using Certus.Application.Research.DTOs;
using Certus.Domain.Research.Entities;

namespace Certus.Application.Research.Ports;

public interface IResearchSharedContextProcessor
{
    Task<ResearchSharedContextDto> ProcessFileAsync(
        string fileName,
        Stream content,
        CancellationToken cancellationToken);

    Task<ResearchSharedContextDto> ProcessUrlAsync(
        Uri url,
        CancellationToken cancellationToken);

    Task<ResearchSharedContextDto> LoadAsync(
        SharedContextReference reference,
        CancellationToken cancellationToken);

    Task DeleteAsync(
        ResearchSharedContextDto context,
        CancellationToken cancellationToken);
}
