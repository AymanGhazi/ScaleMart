namespace BuildingBlocks.AI
{
    public sealed class GitHubModelsOptions
    {
        public const string SectionName = "GitHubModels";

        public string? Token { get; init; }

        public string? Endpoint { get; init; }

        public string? Model { get; init; }
        public string? EmbeddingModel { get; init; }

    }
}
