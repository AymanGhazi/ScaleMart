
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;
using System.ClientModel;

namespace BuildingBlocks.AI
{
    public static class dependencyInjection
    {
   

        public static IServiceCollection AddAIServices(this IServiceCollection services, IConfiguration configuration)
        {
            var opts = configuration.GetSection(GitHubModelsOptions.SectionName).Get<GitHubModelsOptions>()
                ?? throw new InvalidOperationException(
                    $"Configuration section '{GitHubModelsOptions.SectionName}' is missing. Set user secrets (e.g. dotnet user-secrets set \"{GitHubModelsOptions.SectionName}:Token\" \"<token>\") or call {nameof(BuildingBlocksAiConfigurationExtensions.AddBuildingBlocksAiUserSecrets)} on the configuration builder.");

            if (string.IsNullOrWhiteSpace(opts.Token))
                throw new InvalidOperationException($"GitHubModels token is required. Set '{GitHubModelsOptions.SectionName}:Token' in user secrets, environment variables, or another configuration provider.");

            if (string.IsNullOrWhiteSpace(opts.Endpoint))
                throw new InvalidOperationException($"GitHubModels endpoint is required. Set '{GitHubModelsOptions.SectionName}:Endpoint'.");

            if (string.IsNullOrWhiteSpace(opts.Model))
                throw new InvalidOperationException($"GitHubModels model is required. Set '{GitHubModelsOptions.SectionName}:Model'.");

            if (string.IsNullOrWhiteSpace(opts.EmbeddingModel))
                throw new InvalidOperationException($"GitHubModels embedding model is required. Set '{GitHubModelsOptions.SectionName}:EmbeddingModel'.");


            var credentials = new ApiKeyCredential(opts.Token);
            var endpoint = opts.Endpoint;
            var model = opts.Model;
            var embeddingModel = opts.EmbeddingModel;


            var opt = new OpenAIClientOptions()
            {
                Endpoint = new Uri(endpoint)
            };

            var openAiClient =  new OpenAIClient(credentials, opt);

            IChatClient chatClient = openAiClient.GetChatClient(model).AsIChatClient();

            var embeddingGenerator = openAiClient.GetEmbeddingClient(embeddingModel).AsIEmbeddingGenerator();

            services.AddChatClient(chatClient);
            services.AddEmbeddingGenerator(embeddingGenerator);

            return services;
        }

        private static bool TryGetConfiguredGitHubModels(IConfiguration configuration, out GitHubModelsOptions? options)
        {
            options = configuration.GetSection(GitHubModelsOptions.SectionName).Get<GitHubModelsOptions>();
            return options is not null
                && !string.IsNullOrWhiteSpace(options.Token)
                && !string.IsNullOrWhiteSpace(options.Endpoint)
                && !string.IsNullOrWhiteSpace(options.Model);
        }

    }
}
