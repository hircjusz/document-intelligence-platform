namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Language chosen at upload; drives OCR (PRC-3). Auto means Polish and English together.
/// </summary>
public enum DocumentLanguage
{
    Auto = 0,
    Polish = 1,
    English = 2,
}
