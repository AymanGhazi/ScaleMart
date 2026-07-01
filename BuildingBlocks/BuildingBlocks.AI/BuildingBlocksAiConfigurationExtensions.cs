using System.Reflection;
using Microsoft.Extensions.Configuration;

namespace BuildingBlocks.AI
{
    public static class BuildingBlocksAiConfigurationExtensions
    {
        /// <summary>
        /// Loads BuildingBlocks.AI user secrets (merged like other providers). Safe to omit in production where variables or Key Vault supply values.
        /// </summary>
        public static IConfigurationBuilder AddBuildingBlocksAiUserSecrets(
            this IConfigurationBuilder builder,
            bool optional = true)
            => builder.AddUserSecrets(typeof(GitHubModelsOptions).Assembly, optional);
    }
}
