using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>Every query points along the first axis. The model name is unique, so tests do not see each other's documents.</summary>
internal sealed class FakeEmbedder : ITextEmbedder
{
    public string Model { get; } = "model-" + Guid.NewGuid().ToString("N");

    public bool Fails { get; set; }

    /// <summary>A vector with the given cosine similarity to every query.</summary>
    public static float[] Vector(float cosine)
    {
        var vector = new float[1536];
        vector[0] = cosine;
        vector[1] = MathF.Sqrt(1 - (cosine * cosine));
        return vector;
    }

    public Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken) =>
        Fails
            ? throw new HttpRequestException("secret-engine is down")
            : Task.FromResult<IReadOnlyList<ReadOnlyMemory<float>>>([.. texts.Select(_ => new ReadOnlyMemory<float>(Vector(1)))]);
}
